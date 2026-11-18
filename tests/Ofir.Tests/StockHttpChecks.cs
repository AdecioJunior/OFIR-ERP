using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class StockHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid otherBranch,Guid readerId)
    {
        var url=$"/estoque?empresaId={company}&estabelecimentoId={branch}";
        var movementUrl=url+"&nova=true";
        using(var denied=await admin.GetAsync(url)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var unit=Guid.NewGuid(); var product=Guid.NewGuid(); var depot=Guid.NewGuid(); var foreignDepot=Guid.NewGuid();
        await owner.ExecuteAsync("""
            UPDATE infra.acessos SET permissoes=permissoes||ARRAY['estoque.consultar','estoque.movimentar']
                WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch;
            UPDATE infra.acessos SET permissoes=ARRAY['estoque.consultar'] WHERE usuario_id=@Reader AND estabelecimento_id=@Branch;
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'HTTP.UN','Unidade HTTP');
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'HTTP.P','Produto HTTP',@Unit);
            INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(gen_random_uuid(),@Company,@Product,'SEM-LOTE','Padrão',true);
            INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome) VALUES
                (@Depot,@Company,@Branch,'HTTP.D','Depósito HTTP'),(@ForeignDepot,@Company,@OtherBranch,'HTTP.F','Outra filial HTTP');
            INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome,padrao) VALUES
                (gen_random_uuid(),@Company,@Depot,'PADRAO','Padrão',true),(gen_random_uuid(),@Company,@ForeignDepot,'PADRAO','Padrão',true);
            """,new { Company=company,Branch=branch,OtherBranch=otherBranch,Reader=readerId,Unit=unit,Product=product,Depot=depot,ForeignDepot=foreignDepot });
        using(var home=await reader.GetAsync($"/?empresaId={company}&estabelecimentoId={branch}"))
        {
            var html=WebUtility.HtmlDecode(await home.Content.ReadAsStringAsync());
            Assert.Contains("href=\"/estoque?",html);
            Assert.DoesNotContain("href=\"/cadastros",html);
        }
        var consultation=await GetPageAsync(admin,url);
        Assert.DoesNotContain("id=\"stock-movement\"",consultation);
        Assert.DoesNotContain("name=\"Input.OperationId\"",consultation);
        Assert.Contains("Nova entrada",WebUtility.HtmlDecode(consultation));
        Assert.Contains("Posições de estoque",WebUtility.HtmlDecode(consultation));
        var page=await GetPageAsync(admin,movementUrl);
        Assert.Contains("id=\"stock-movement\"",page);
        Assert.DoesNotContain("Posições de estoque",WebUtility.HtmlDecode(page));
        Assert.Contains("Cancelar e voltar",WebUtility.HtmlDecode(page));
        Assert.Contains(depot.ToString(),page);
        Assert.DoesNotContain(foreignDepot.ToString(),page);
        using(var view=await reader.GetAsync(url))
        {
            Assert.Equal(HttpStatusCode.OK,view.StatusCode);
            Assert.DoesNotContain("id=\"stock-movement\"",await view.Content.ReadAsStringAsync());
        }
        using(var denied=await reader.GetAsync(movementUrl)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        Dictionary<string,string> Command(string html,string quantity="9.5",string type="Entrada",string reason="Teste HTTP estoque") => new() {
            ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),
            ["Input.Type"]=type,["Input.Quantity"]=quantity,["Input.DepositoId"]=depot.ToString(),
            ["Input.ProdutoId"]=product.ToString(),["Input.Reason"]=reason
        };
        var command=Command(page);
        using(var csrf=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command.Where(k=>k.Key!="__RequestVerificationToken"))))
            Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        using(var added=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command))) Assert.Equal(HttpStatusCode.Redirect,added.StatusCode);
        using(var repeated=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command))) Assert.Equal(HttpStatusCode.Redirect,repeated.StatusCode);
        var key=Guid.Parse(command["Input.OperationId"]);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.movimentos WHERE operacao_id=@Key",new {Key=key}));
        Assert.Equal(9.5m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE deposito_id=@Depot",new {Depot=depot}));
        command["Input.Quantity"]="10";
        using(var conflict=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command)))
        {
            Assert.Equal(HttpStatusCode.OK,conflict.StatusCode);
            var html=WebUtility.HtmlDecode(await conflict.Content.ReadAsStringAsync());
            Assert.Contains("já foi confirmada com outros dados",html);
            Assert.Equal(key.ToString(),Field(html,"Input.OperationId"));
        }
        var readPage=await GetPageAsync(reader,url);
        var readCommand=Command(page);
        readCommand["__RequestVerificationToken"]=Field(readPage,"__RequestVerificationToken"); // Token do formulário Sair desta sessão.
        using(var denied=await reader.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(readCommand))) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        command=Command(await GetPageAsync(admin,movementUrl),"1000","Saida");
        using(var insufficient=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command)))
        {
            Assert.Equal(HttpStatusCode.OK,insufficient.StatusCode);
            Assert.Contains("Saldo disponível insuficiente",WebUtility.HtmlDecode(await insufficient.Content.ReadAsStringAsync()));
        }
        command=Command(await GetPageAsync(admin,movementUrl),"0.0000001");
        using(var invalid=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command)))
        {
            Assert.Equal(HttpStatusCode.OK,invalid.StatusCode);
            Assert.Equal(command["Input.OperationId"],Field(await invalid.Content.ReadAsStringAsync(),"Input.OperationId"));
        }
        command=Command(await GetPageAsync(admin,movementUrl),"1,234");
        using(var ambiguous=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command)))
        {
            Assert.Equal(HttpStatusCode.OK,ambiguous.StatusCode);
            Assert.Contains("sem separador de milhares",WebUtility.HtmlDecode(await ambiguous.Content.ReadAsStringAsync()));
        }
        command=Command(await GetPageAsync(admin,movementUrl),"2","Saida");
        using(var debit=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command))) Assert.Equal(HttpStatusCode.Redirect,debit.StatusCode);
        Assert.Equal(7.5m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE deposito_id=@Depot",new {Depot=depot}));
        // Falha de banco conserva a chave e os dados para reenvio, sem oferecer novo formulário de operação.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_fail_http() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='HTTP.FAIL' THEN RAISE EXCEPTION 'Induced HTTP failure' USING ERRCODE='23514'; END IF; RETURN NEW; END; $$;
            CREATE TRIGGER test_fail_http BEFORE INSERT ON est.movimentos FOR EACH ROW EXECUTE FUNCTION est.test_fail_http();
            """);
        command=Command(await GetPageAsync(admin,movementUrl),"1","Entrada","HTTP.FAIL");
        using(var pending=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command)))
        {
            Assert.Equal(HttpStatusCode.OK,pending.StatusCode);
            var html=WebUtility.HtmlDecode(await pending.Content.ReadAsStringAsync());
            Assert.Contains("Confirmação pendente",html);
            Assert.DoesNotContain("Limpar para uma nova",html);
            Assert.Equal(command["Input.OperationId"],Field(html,"Input.OperationId"));
            Assert.Equal(command["Input.Quantity"],Field(html,"Input.Quantity"));
            Assert.Equal(command["Input.Reason"],Field(html,"Input.Reason"));
        }
        await owner.ExecuteAsync("DROP TRIGGER test_fail_http ON est.movimentos; DROP FUNCTION est.test_fail_http()");
        using(var recovered=await admin.PostAsync(url+"&handler=Move",new FormUrlEncodedContent(command))) Assert.Equal(HttpStatusCode.Redirect,recovered.StatusCode);
        Assert.Equal(8.5m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE deposito_id=@Depot",new {Depot=depot}));
        using(var other=await reader.GetAsync($"/estoque?empresaId={company}&estabelecimentoId={otherBranch}")) Assert.Equal(HttpStatusCode.Forbidden,other.StatusCode);
        var filtered=url+$"&deposito={depot}&produto={product}&saldoPagina=1&extratoPagina=1";
        var filteredForm=await GetPageAsync(admin,filtered+"&nova=true");
        Assert.Contains($"deposito={depot}",WebUtility.HtmlDecode(filteredForm));
        Assert.Contains($"produto={product}",WebUtility.HtmlDecode(filteredForm));
        var filteredCommand=Command(filteredForm,"0.5");
        using(var saved=await admin.PostAsync(filtered+"&handler=Move",new FormUrlEncodedContent(filteredCommand)))
        {
            Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
            var destination=saved.Headers.Location!.OriginalString;
            Assert.Contains($"Deposito={depot}",destination,StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"Produto={product}",destination,StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("nova=",destination,StringComparison.OrdinalIgnoreCase);
            var result=await GetPageAsync(admin,destination);
            Assert.DoesNotContain("id=\"stock-movement\"",result);
        }
        await StockActionsHttpChecks.VerifyAsync(owner,admin,reader,company,branch,otherBranch,readerId,product,depot);
        await StockTransferHttpChecks.VerifyAsync(owner,admin,reader,company,branch,otherBranch,readerId,product,depot,foreignDepot);
        await StockLotHttpChecks.VerifyAsync(owner,admin,reader,company,branch);
        await PartnerHttpChecks.VerifyAsync(owner,admin,reader,company,branch,readerId,depot);
        await ProductTypeHttpChecks.VerifyAsync(owner,admin,reader,company,branch);
        await CatalogUiChecks.VerifyAsync(owner,admin,reader,company,branch);
        await StockReceiptHttpChecks.VerifyAsync(owner,admin,reader,company,branch,otherBranch,product,depot);
    }

    private static async Task<string> GetPageAsync(HttpClient client,string url)
    {
        using var response=await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
    private static string Field(string html,string name)
    {
        var match=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");
        Assert.True(match.Success,$"Campo ausente: {name}");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}

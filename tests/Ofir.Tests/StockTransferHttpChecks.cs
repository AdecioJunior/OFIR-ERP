using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class StockTransferHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient sender,HttpClient receiver,Guid company,Guid origin,Guid dest,Guid receiverId,Guid product,Guid depot,Guid target)
    {
        var list=$"/transferencias?empresaId={company}&estabelecimentoId={origin}";var create=list+"&acao=Expedir";
        using(var denied=await receiver.GetAsync(list)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("""
            UPDATE infra.acessos SET permissoes=permissoes||ARRAY['estoque.expedir','estoque.receber','estoque.destinar']
            WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Origin;
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
             VALUES(@Receiver,@Company,@Dest,ARRAY['estoque.consultar','estoque.receber','estoque.destinar'])
             ON CONFLICT(usuario_id,empresa_id,estabelecimento_id) DO UPDATE SET permissoes=excluded.permissoes;
            """,new {Origin=origin,Company=company,Dest=dest,Receiver=receiverId});
        var consulta=await Get(sender,list);Assert.DoesNotContain("Input.OperationId",consulta);Assert.Contains("Nova expedição",WebUtility.HtmlDecode(consulta));
        var emptyBranch=Guid.NewGuid();
        await owner.ExecuteAsync("INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Id,@Company,'HTTP-SEMDEP','Filial sem depósito HTTP','F',@Origin)",new {Id=emptyBranch,Company=company,Origin=origin});
        var dispatchPage=WebUtility.HtmlDecode(await Get(sender,create));
        await VerifyReauthenticationAsync(owner,sender.BaseAddress!,create,dispatchPage,company);
        Assert.Contains($"value=\"{emptyBranch}\" data-has-depot=\"false\"",dispatchPage);
        Assert.Contains("Filial sem depósito HTTP · sem depósito ativo",dispatchPage);
        Assert.Contains("Cadastrar a filial não cria depósitos automaticamente",dispatchPage);
        var data=Command(dispatchPage,"2.5","Expedição HTTP");
        data["Input.Reference"]="HTTP-ERP035";data["Input.ProdutoId"]=product.ToString();data["Input.DepositoId"]=depot.ToString();
        data["Input.DestinationBranch"]=dest.ToString();data["Input.DestinationDepot"]=target.ToString();
        using(var csrf=await sender.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(data.Where(k=>k.Key!="__RequestVerificationToken")))) Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        using(var result=await sender.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(data))) Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);
        using(var repeat=await sender.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(data))) Assert.Equal(HttpStatusCode.Redirect,repeat.StatusCode);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.transferencias WHERE empresa_id=@Company AND referencia='HTTP-ERP035'",new {Company=company});
        var details=list+$"&id={id}";var incoming=$"/transferencias?empresaId={company}&estabelecimentoId={dest}&id={id}";
        var original=await Get(sender,details);Assert.DoesNotContain("acao=Receber",original);
        using(var wrong=await sender.GetAsync(details+"&acao=Receber")) Assert.Equal(HttpStatusCode.Forbidden,wrong.StatusCode);
        using(var denied=await receiver.GetAsync(incoming+"&acao=Expedir")) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var receive=incoming+"&acao=Receber";var receipt=Command(await Get(receiver,receive),"1","Recebimento parcial HTTP");
        using(var result=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);
        using(var repeat=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Redirect,repeat.StatusCode);
        Assert.Equal(1.5m,await owner.QuerySingleAsync<decimal>("SELECT quantidade-recebida FROM est.transferencias WHERE id=@Id",new {Id=id}));
        var excess=Command(await Get(receiver,receive),"2","Excesso rejeitado");
        using(var response=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(excess))) {
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("maior que a pendente",html);Assert.Equal(excess["Input.OperationId"],Field(html,"Input.OperationId"));
        }
        var refuse=incoming+"&acao=Recusar";var refusal=Command(await Get(receiver,refuse),"0.5","Recusa parcial HTTP");
        refusal["Input.Location"]="Doca sintética";refusal["Input.Custody"]="TRANSPORTADOR";
        using(var response=await receiver.PostAsync(refuse+"&handler=Confirm",new FormUrlEncodedContent(refusal))) Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_http_transfer() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='HTTP.LOG.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_http_transfer BEFORE INSERT ON est.transferencia_eventos FOR EACH ROW EXECUTE FUNCTION est.test_http_transfer();
            """);
        var damaged=incoming+"&acao=Avariar";var failure=Command(await Get(receiver,damaged),"1","HTTP.LOG.FAIL");
        using(var response=await receiver.PostAsync(damaged+"&handler=Confirm",new FormUrlEncodedContent(failure))) {
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("Confirmação pendente",html);Assert.DoesNotContain("Cancelar e voltar",html);
            foreach(var key in new[]{"Input.OperationId","Input.Quantity","Input.Reason"}) Assert.Equal(failure[key],Field(html,key));
        }
        await owner.ExecuteAsync("DROP TRIGGER test_http_transfer ON est.transferencia_eventos;DROP FUNCTION est.test_http_transfer()");
        using(var response=await receiver.PostAsync(damaged+"&handler=Confirm",new FormUrlEncodedContent(failure))) Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        var final=await Get(receiver,incoming);Assert.Contains("Doca sintética",WebUtility.HtmlDecode(final));Assert.Contains("Liberar avaria",WebUtility.HtmlDecode(final));
        await VerifyControlledAddressesAsync(owner,sender,receiver,company,origin,dest,product,create);
        var path=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(!string.IsNullOrEmpty(path)) {
            if(!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("Prévia deve ter caminho absoluto.");
            Directory.CreateDirectory(path);
            foreach(var (name,html) in new[]{("transferencias",await Get(sender,list)),("transferencia-detalhes",final),("transferencia-expedir",await Get(sender,create))}) {
                var sanitized=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
                await File.WriteAllTextAsync(Path.Combine(path,name+".html"),sanitized.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"),new UTF8Encoding(false));
            }
        }
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.receber') WHERE usuario_id=@Receiver AND estabelecimento_id=@Dest",new {Receiver=receiverId,Dest=dest});
        using(var revoked=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Forbidden,revoked.StatusCode);
    }
    private static async Task VerifyControlledAddressesAsync(NpgsqlConnection owner,HttpClient sender,HttpClient receiver,Guid company,Guid origin,Guid dest,Guid product,string create)
    {
        var fromDepot=Guid.NewGuid();var toDepot=Guid.NewGuid();var from=Guid.NewGuid();var to=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome,controla_endereco) VALUES
            (@FromDepot,@Company,@Origin,'HTTP.END.O','Origem endereçada HTTP',true),(@ToDepot,@Company,@Dest,'HTTP.END.D','Destino endereçado HTTP',true);
            INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome) VALUES
            (@From,@Company,@FromDepot,'A1','Endereço origem HTTP'),(@To,@Company,@ToDepot,'B1','Endereço destino HTTP');
            """,new {Company=company,Origin=origin,Dest=dest,FromDepot=fromDepot,ToDepot=toDepot,From=from,To=to});
        var stock=$"/estoque?empresaId={company}&estabelecimentoId={origin}";
        var html=await Get(sender,stock+"&nova=true");
        var entry=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Type"]="Entrada",["Input.Quantity"]="3",["Input.ProdutoId"]=product.ToString(),["Input.DepositoId"]=fromDepot.ToString(),["Input.EnderecoId"]=from.ToString(),["Input.Reason"]="Entrada endereçada HTTP"};
        using(var saved=await sender.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(entry)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        html=await Get(sender,create);Assert.Contains($"value=\"{fromDepot}\" data-controlled=\"true\"",html);
        Assert.Contains($"value=\"{toDepot}\" data-parent-id=\"{dest}\" data-controlled=\"true\"",html);
        var command=Command(html,"1","Expedição endereçada HTTP");command["Input.Reference"]="HTTP-END";command["Input.ProdutoId"]=product.ToString();command["Input.DepositoId"]=fromDepot.ToString();command["Input.DestinationBranch"]=dest.ToString();command["Input.DestinationDepot"]=toDepot.ToString();
        using(var missing=await sender.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(command))){Assert.Equal(HttpStatusCode.OK,missing.StatusCode);html=WebUtility.HtmlDecode(await missing.Content.ReadAsStringAsync());Assert.Contains("Origem da transferência: selecione o endereço",html);Assert.Equal(command["Input.OperationId"],Field(html,"Input.OperationId"));}
        command["Input.EnderecoId"]=from.ToString();
        using(var sent=await sender.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(command)))Assert.Equal(HttpStatusCode.Redirect,sent.StatusCode);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.transferencias WHERE empresa_id=@Company AND referencia='HTTP-END'",new {Company=company});
        var receive=$"/transferencias?empresaId={company}&estabelecimentoId={dest}&id={id}&acao=Receber";
        html=await Get(receiver,receive);
        var preview=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(preview is not null)await File.WriteAllTextAsync(Path.Combine(preview,"transferencia-recebimento.html"),Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1").Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));
        var arrival=Command(html,"1","Recebimento endereçado HTTP");arrival["Input.ReceivingDepot"]=toDepot.ToString();
        using(var missing=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(arrival))){Assert.Equal(HttpStatusCode.OK,missing.StatusCode);Assert.Contains("Recebimento efetivo: selecione o endereço",WebUtility.HtmlDecode(await missing.Content.ReadAsStringAsync()));}
        arrival["Input.ReceivingAddress"]=to.ToString();
        using(var arrived=await receiver.PostAsync(receive+"&handler=Confirm",new FormUrlEncodedContent(arrival)))Assert.Equal(HttpStatusCode.Redirect,arrived.StatusCode);
        Assert.Equal(1m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND endereco_id=@Address",new {Company=company,Depot=toDepot,Address=to}));
        Assert.Equal(2m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND endereco_id=@Address",new {Company=company,Depot=fromDepot,Address=from}));
    }
    private static Dictionary<string,string> Command(string html,string quantity,string reason)=>new() { ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Quantity"]=quantity,["Input.Reason"]=reason };
    private static async Task VerifyReauthenticationAsync(NpgsqlConnection owner,Uri address,string create,string form,Guid company)
    {
        using var client=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,CookieContainer=new CookieContainer()}) {BaseAddress=address};
        var before=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.transferencias WHERE empresa_id=@Company",new {Company=company});
        using var expired=await client.PostAsync(create+"&handler=Confirm",new FormUrlEncodedContent(Command(form,"1","Sessão ausente sintética")));
        Assert.Equal(HttpStatusCode.Redirect,expired.StatusCode);
        var login=expired.Headers.Location!.OriginalString;
        var url=new Uri(address,login);
        var returnUrl=Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query)["ReturnUrl"].ToString();
        Assert.Equal(create+"&handler=Confirm",returnUrl);
        var html=await Get(client,login);Assert.Equal(returnUrl,Field(html,"ReturnUrl"));
        async Task Login(string destination)
        {
            var entry=await Get(client,"/conta/entrar?ReturnUrl="+Uri.EscapeDataString(destination));
            using var response=await client.PostAsync("/conta/entrar",new FormUrlEncodedContent(new Dictionary<string,string> {
                ["__RequestVerificationToken"]=Field(entry,"__RequestVerificationToken"),["Login"]="ADMIN.TEST",["Password"]="Synthetic-initial-123!",["ReturnUrl"]=destination
            }));
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
            Assert.Equal(destination.StartsWith("/transferencias",StringComparison.Ordinal)?destination:"/",response.Headers.Location!.OriginalString);
        }
        await Login(returnUrl);
        Assert.Contains("Input.OperationId",await Get(client,returnUrl));
        await Login("https://outside.invalid/steal");
        await Login("//outside.invalid/steal");
        Assert.Equal(before,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.transferencias WHERE empresa_id=@Company",new {Company=company}));
    }
    private static string Field(string html,string name) {
        var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,$"Campo ausente: {name}");return WebUtility.HtmlDecode(m.Groups[1].Value);
    }
    private static async Task<string> Get(HttpClient client,string url) {
        using var r=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await r.Content.ReadAsStringAsync();
    }
}

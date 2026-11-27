using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;
internal static class StockReceiptHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid otherBranch,Guid product,Guid depot)
    {
        var root=$"/estoque/recebimentos?empresaId={company}&estabelecimentoId={branch}";
        async Task<string> Get(string url){using var r=await admin.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"Recebimentos GET: {r.StatusCode}");return html;}
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task Preview(string name,string html){var dir=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(dir is null)return;html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(dir,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        var consultation=await Get(root);Assert.DoesNotContain("id=\"stock-receipt\"",consultation);Assert.Contains("Nova entrada",consultation);
        var page=await Get(root+$"&novo=true&produto={product}&deposito={depot}");
        Assert.Contains("name=\"Input.Items[0].ProdutoId\"",page);Assert.Contains("stock-receipt.js",page);Assert.DoesNotContain("name=\"Input.Items[1].ProdutoId\"",page);
        await Preview("recebimento-novo",page);
        Assert.Contains("receipt-workspace",page);Assert.Contains("Resumo da entrada",page);Assert.Contains("Conferir entrada",page);Assert.DoesNotContain(">Confirmar recebimento<",page);Assert.Contains("Documento de origem (opcional)",page);
        using(var denied=await reader.GetAsync(root+"&novo=true"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var bad=await admin.GetAsync(root+"&novo=true&ReturnUrl=https://example.com"))Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
        var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.DepositoId"]=depot.ToString(),["Input.Documento"]="NF HTTP recebimento",["Input.Reason"]="Entrada com vários itens HTTP",["Input.Items[0].ProdutoId"]=product.ToString(),["Input.Items[0].Quantity"]="1.25",["Input.Items[1].ProdutoId"]=product.ToString(),["Input.Items[1].Quantity"]="2"};
        var before=await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND produto_id=@Product",new {Company=company,Depot=depot,Product=product});
        using(var csrf=await admin.PostAsync(root+"&handler=Confirm",new FormUrlEncodedContent(fields.Where(p=>p.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        using(var denied=await reader.PostAsync(root+"&handler=Review",new FormUrlEncodedContent(fields))){Assert.True(denied.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.BadRequest);}
        var invalid=new Dictionary<string,string>(fields){["Input.Items[1].Quantity"]="0"};
        using(var failed=await admin.PostAsync(root+"&handler=Confirm",new FormUrlEncodedContent(invalid))){Assert.Equal(HttpStatusCode.OK,failed.StatusCode);var html=await failed.Content.ReadAsStringAsync();Assert.Contains("Item 2",html);Assert.Equal(fields["Input.OperationId"],Field(html,"Input.OperationId"));Assert.Contains("name=\"Input.Items[1].Quantity\"",html);await Preview("recebimento-validacao",html);}
        Assert.Equal(before,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND produto_id=@Product",new {Company=company,Depot=depot,Product=product}));
        string reviewed;
        using(var review=await admin.PostAsync(root+"&handler=Review",new FormUrlEncodedContent(fields))){Assert.Equal(HttpStatusCode.OK,review.StatusCode);reviewed=await review.Content.ReadAsStringAsync();Assert.Contains("Confirmar recebimento",reviewed);Assert.Contains("Voltar aos itens",reviewed);Assert.Equal(fields["Input.OperationId"],Field(reviewed,"Input.OperationId"));Assert.Equal("2",Field(reviewed,"Input.Items[1].Quantity"));await Preview("recebimento-conferencia",reviewed);}
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.recebimentos WHERE empresa_id=@Company",new {Company=company}));
        Assert.Contains("data-receipt-unit-totals",reviewed);Assert.Contains("Quantidades conferidas",reviewed);Assert.Contains("3,25",WebUtility.HtmlDecode(reviewed));
        var secondUnit=Guid.NewGuid();var secondProduct=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'HTTP.KG','Quilograma sintético');
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'RECEIPT.HTTP.KG','Material sintético em kg',@Unit);
            INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(gen_random_uuid(),@Company,@Product,'SEM-LOTE','Padrão',true);
            """,new{Company=company,Unit=secondUnit,Product=secondProduct});
        var mixed=new Dictionary<string,string>(fields){["Input.Items[1].ProdutoId"]=secondProduct.ToString(),["Input.Items[1].Quantity"]="2.5"};
        using(var review=await admin.PostAsync(root+"&handler=Review",new FormUrlEncodedContent(mixed))){
            Assert.Equal(HttpStatusCode.OK,review.StatusCode);var html=await review.Content.ReadAsStringAsync();
            var groups=Regex.Match(html,"<dl data-receipt-unit-totals>([\\s\\S]*?)</dl>").Groups[1].Value;
            Assert.Equal(2,Regex.Matches(groups,"<dt>").Count);Assert.Contains("HTTP.KG",groups);Assert.Contains("1,25",WebUtility.HtmlDecode(groups));Assert.Contains("2,5",WebUtility.HtmlDecode(groups));Assert.DoesNotContain("3,75",WebUtility.HtmlDecode(groups));
            Assert.Equal(fields["Input.OperationId"],Field(html,"Input.OperationId"));await Preview("recebimento-unidades-distintas",html);
        }
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.recebimentos WHERE empresa_id=@Company",new{Company=company}));
        var editFields=new Dictionary<string,string>(fields){["__RequestVerificationToken"]=Field(reviewed,"__RequestVerificationToken")};
        using(var edit=await admin.PostAsync(root+"&handler=Edit",new FormUrlEncodedContent(editFields))){Assert.Equal(HttpStatusCode.OK,edit.StatusCode);var html=await edit.Content.ReadAsStringAsync();Assert.Contains("data-receipt-items",html);Assert.Equal("2",Field(html,"Input.Items[1].Quantity"));}
        var addFields=new Dictionary<string,string>(fields);addFields.Remove("Input.Items[1].ProdutoId");addFields.Remove("Input.Items[1].Quantity");
        using(var add=await admin.PostAsync(root+"&handler=Add",new FormUrlEncodedContent(addFields))){Assert.Equal(HttpStatusCode.OK,add.StatusCode);var html=await add.Content.ReadAsStringAsync();Assert.Contains("name=\"Input.Items[1].ProdutoId\"",html);Assert.Equal("1.25",Field(html,"Input.Items[0].Quantity"));await Preview("recebimento-dois-itens",html);}
        string destination;
        using(var confirm=await admin.PostAsync(root+"&handler=Confirm",new FormUrlEncodedContent(fields))){var html=await confirm.Content.ReadAsStringAsync();Assert.True(confirm.StatusCode==HttpStatusCode.Redirect,$"Confirmar recebimento: {confirm.StatusCode}; "+string.Join(";",Regex.Matches(html,"<li>([^<]*)</li>").Select(m=>WebUtility.HtmlDecode(m.Groups[1].Value))));destination=confirm.Headers.Location!.OriginalString;}
        using(var replay=await admin.PostAsync(root+"&handler=Confirm",new FormUrlEncodedContent(fields)))Assert.Equal(HttpStatusCode.Redirect,replay.StatusCode);
        Assert.Equal(before+3.25m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND produto_id=@Product",new {Company=company,Depot=depot,Product=product}));
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.recebimentos WHERE empresa_id=@Company",new {Company=company}));
        var result=await Get(destination);Assert.Contains("Todos os itens",result);Assert.Contains("Estornar item",result);await Preview("recebimento-confirmado",result);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.recebimentos WHERE empresa_id=@Company",new {Company=company});
        Assert.Contains("Resumo da movimentação",WebUtility.HtmlDecode(result));Assert.Contains("Histórico do recebimento",WebUtility.HtmlDecode(result));Assert.Contains("Líquido",WebUtility.HtmlDecode(result));
        Assert.DoesNotContain("CNPJ",result);Assert.DoesNotContain("SEFAZ",result);
        var movements=(await owner.QueryAsync<Guid>("SELECT movimento_id FROM est.recebimento_itens WHERE empresa_id=@Company AND recebimento_id=@Id ORDER BY sequencia",new{Company=company,Id=id})).ToArray();
        async Task Reverse(Guid movement,string quantity){
            var url=$"/movimento?empresaId={company}&estabelecimentoId={branch}&id={movement}&estornar=true";var html=await Get(url);
            using var response=await admin.PostAsync(url+"&handler=Reverse",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Quantity"]=quantity,["Input.Reason"]="Estorno sintético para revisão do recebimento"}));Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        }
        await Reverse(movements[0],"0.25");
        var partial=await Get(destination);Assert.Contains("Parcialmente estornado",partial);Assert.Contains("Estorno do item 1",partial);Assert.Contains("Consultar estorno e motivo",partial);await Preview("recebimento-parcialmente-estornado",partial);
        var readerPermissions=await owner.QuerySingleAsync<string[]>("SELECT a.permissoes FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id WHERE u.login='HTTP.PERSON' AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch",new{Company=company,Branch=branch});
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'estoque.consultar') WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND empresa_id=@Company AND estabelecimento_id=@Branch",new{Company=company,Branch=branch});
        try{using var read=await reader.GetAsync(destination);Assert.Equal(HttpStatusCode.OK,read.StatusCode);Assert.DoesNotContain("Estornar item",await read.Content.ReadAsStringAsync());}
        finally{await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=@Permissions WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND empresa_id=@Company AND estabelecimento_id=@Branch",new{Permissions=readerPermissions,Company=company,Branch=branch});}
        await Reverse(movements[0],"1");await Reverse(movements[1],"2");
        var reversed=await Get(destination);Assert.Contains("Todas as quantidades deste recebimento foram estornadas",reversed);Assert.DoesNotContain("Estornar item",reversed);Assert.Contains("Estorno do item 2",reversed);await Preview("recebimento-estornado",reversed);
        using(var wrong=await admin.GetAsync($"/estoque/recebimentos?empresaId={company}&estabelecimentoId={otherBranch}&id={id}"))Assert.True(wrong.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden);
        await Preview("recebimento-consulta",await Get(root));
    }
}

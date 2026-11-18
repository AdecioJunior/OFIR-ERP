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
        using(var wrong=await admin.GetAsync($"/estoque/recebimentos?empresaId={company}&estabelecimentoId={otherBranch}&id={id}"))Assert.True(wrong.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden);
        await Preview("recebimento-consulta",await Get(root));
    }
}

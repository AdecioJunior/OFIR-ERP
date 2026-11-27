using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
namespace Ofir.Tests;
internal static class PurchaseHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid other,Guid product,Guid depot)
    {
        var context=$"empresaId={company}&estabelecimentoId={branch}";var root="/compras?"+context;
        using(var denied=await admin.GetAsync(root))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['compras.consultar','compras.gerir','compras.receber','compras.aprovar'])) WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch",new{Branch=branch});
        var supplier=Guid.NewGuid();await owner.ExecuteAsync("INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor) VALUES(@Id,@Company,'BUY.HTTP','Fornecedor sintético HTTP',true)",new{Id=supplier,Company=company});
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Get(string url){using var r=await admin.GetAsync(url);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await r.Content.ReadAsStringAsync();}
        async Task<string> Post(string url,Dictionary<string,string> fields){using var r=await admin.PostAsync(url,new FormUrlEncodedContent(fields));var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.Redirect,WebUtility.HtmlDecode(html));return r.Headers.Location!.OriginalString;}
        async Task Preview(string name,string html){var target=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(target is null)return;html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(target,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        Assert.DoesNotContain("Input.Reference",await Get(root));using(var denied=await reader.GetAsync(root+"&acao=Nova"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var page=await Get(root+"&acao=Nova");await Preview("compras-novo",page);
        var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Salvar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]="0",["Input.Reference"]="BUY.HTTP.ORDER",["Input.FornecedorId"]=supplier.ToString(),["Input.Prevista"]="2026-12-01",["Input.Items[0].ProdutoId"]=product.ToString(),["Input.Items[0].Quantidade"]="10",["Input.Items[0].PrecoUnitario"]="2.5"};
        using(var csrf=await admin.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(fields.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        var orderUrl=await Post(root+"&acao=Nova",fields);Assert.Equal(orderUrl,await Post(root+"&acao=Nova",fields));page=await Get(orderUrl);Assert.Contains("Rascunho",page);await Preview("compras-rascunho",page);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.pedidos WHERE empresa_id=@Company AND referencia='BUY.HTTP.ORDER'",new{Company=company});var item=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.pedido_itens WHERE pedido_id=@Id",new{Id=id});
        foreach(var action in new[]{"Enviar","Aprovar"}){var actionUrl=root+"&id="+id+"&acao="+action;page=await Get(actionUrl);await Post(actionUrl,new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]=action,["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version")});}page=await Get(orderUrl);Assert.Contains("Receber materiais deste pedido",page);await Preview("compras-aberto",page);
        var receiptUrl="/estoque/recebimentos?"+context+"&novo=true&pedidoCompraId="+id;page=await Get(receiptUrl);Assert.Contains("Input.Items[0].PedidoItemId",page);Assert.Contains("receipt-workspace",page);Assert.Contains("Saldo pendente no pedido",page);Assert.Contains("Dividir item entre lotes/endere",page);Assert.DoesNotContain("Adicionar material avulso",page);await Preview("compras-receber",page);
        var receiptFields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["PedidoCompraId"]=id.ToString(),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.DepositoId"]=depot.ToString(),["Input.FornecedorId"]=supplier.ToString(),["Input.Documento"]="DOC.HTTP",["Input.Reason"]="Recebimento HTTP",["Input.Items[0].PedidoItemId"]=item.ToString(),["Input.Items[0].ProdutoId"]=product.ToString(),["Input.Items[0].Quantity"]="11"};
        using(var excess=await admin.PostAsync(receiptUrl+"&handler=Confirm",new FormUrlEncodedContent(receiptFields))){Assert.Equal(HttpStatusCode.OK,excess.StatusCode);var html=await excess.Content.ReadAsStringAsync();Assert.Contains("Excesso",html);Assert.Equal(receiptFields["Input.OperationId"],Field(html,"Input.OperationId"));}
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.pedido_recebimentos WHERE pedido_id=@Id",new{Id=id}));
        receiptFields["Input.Items[0].Quantity"]="6";
        using(var reviewed=await admin.PostAsync(receiptUrl+"&handler=Review",new FormUrlEncodedContent(receiptFields))){Assert.Equal(HttpStatusCode.OK,reviewed.StatusCode);var html=await reviewed.Content.ReadAsStringAsync();Assert.Contains("Input.Items[0].PedidoItemId",html);Assert.Equal(id.ToString(),Field(html,"PedidoCompraId"));await Preview("compras-conferir",html);}
        var received=await Post(receiptUrl+"&handler=Confirm",receiptFields);Assert.Equal(received,await Post(receiptUrl+"&handler=Confirm",receiptFields));var receiptDetails=await Get(received);Assert.Contains(id.ToString(),receiptDetails);Assert.Contains("Saldo atual do pedido",receiptDetails);Assert.Contains("<dd>4</dd>",receiptDetails);await Preview("compras-recebimento-detalhes",receiptDetails);page=await Get(orderUrl);Assert.Contains("Parcialmente recebido",page);await Preview("compras-parcial",page);
        using(var wrong=await admin.GetAsync($"/compras?empresaId={company}&estabelecimentoId={other}&id={id}"))Assert.Equal(HttpStatusCode.Forbidden,wrong.StatusCode);
        var cancel=orderUrl+"&acao=Cancelar";page=await Get(cancel);await Post(cancel,new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Cancelar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version"),["Input.Reason"]="Cancelamento da sobra HTTP"});Assert.Contains("Cancelado",await Get(orderUrl));
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.pedido_recebimentos WHERE pedido_id=@Id",new{Id=id}));
        var canceledReceipt=await Get(received);Assert.Contains("Cancelado",canceledReceipt);Assert.Contains("<dd>0</dd>",canceledReceipt);await Preview("compras-recebimento-pedido-cancelado",canceledReceipt);
        await PurchaseRequisitionHttpChecks.VerifyAsync(owner,admin,reader,company,branch,other,product,supplier);
    }
}

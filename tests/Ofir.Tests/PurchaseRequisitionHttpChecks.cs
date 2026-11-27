using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class PurchaseRequisitionHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid other,Guid product,Guid supplier)
    {
        var context=$"empresaId={company}&estabelecimentoId={branch}";var root="/compras/requisicoes?"+context;
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"{url}: {r.StatusCode} {WebUtility.HtmlDecode(html)}");return html;}
        async Task<string> Post(HttpClient client,string url,Dictionary<string,string> fields){using var r=await client.PostAsync(url,new FormUrlEncodedContent(fields));var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.Redirect,WebUtility.HtmlDecode(html));return r.Headers.Location!.OriginalString;}
        async Task Preview(string name,string html){var dir=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(dir is null)return;html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(dir,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        using(var denied=await admin.GetAsync(root))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=permissoes||ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch",new{Branch=branch});
        var previous=await owner.QuerySingleAsync<string[]>("SELECT a.permissoes FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id WHERE u.login='HTTP.PERSON' AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch",new{Company=company,Branch=branch});
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND estabelecimento_id=@Branch",new{Branch=branch});
        try{
            var list=await Get(reader,root);Assert.DoesNotContain("Input.Reference",list);Assert.Contains("Nova requisi",WebUtility.HtmlDecode(list));await Preview("requisicoes-consulta",list);
            var page=await Get(reader,root+"&acao=Nova");Assert.DoesNotContain("PrecoUnitario",page);Assert.DoesNotContain("Input.FornecedorId",page);Assert.Contains("purchase-workspace",page);await Preview("requisicao-nova",page);
            var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Salvar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]="0",["Input.Reference"]="REQ.HTTP",["Input.Necessaria"]="2026-12-01",["Input.Reason"]="Necessidade sintética HTTP",["Input.Items[0].ProdutoId"]=product.ToString(),["Input.Items[0].Quantidade"]="2.123456"};
            using(var csrf=await reader.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(fields.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
            var added=new Dictionary<string,string>(fields){["command"]="Adicionar"};using(var response=await reader.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(added))){var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("Input.Items[1].Quantidade",html);Assert.Equal(fields["Input.OperationId"],Field(html,"Input.OperationId"));}
            var invalid=new Dictionary<string,string>(fields){["Input.Items[0].Quantidade"]="0.0000001"};using(var response=await reader.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(invalid))){var html=await response.Content.ReadAsStringAsync();Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal(fields["Input.OperationId"],Field(html,"Input.OperationId"));Assert.Contains("seis casas",WebUtility.HtmlDecode(html));}
            var url=await Post(reader,root+"&acao=Nova",fields);Assert.Equal(url,await Post(reader,root+"&acao=Nova",fields));
            var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.requisicoes WHERE empresa_id=@Company AND referencia='REQ.HTTP'",new{Company=company});
            var requestItem=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.requisicao_itens WHERE requisicao_id=@Id",new{Id=id});
            page=await Get(admin,url);Assert.Contains("Gerar pedido de compra",page);await Preview("requisicao-aberta",page);
            using(var denied=await reader.GetAsync(url+"&acao=Converter"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await admin.GetAsync($"/compras/requisicoes?empresaId={company}&estabelecimentoId={other}&id={id}"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var lookup=await reader.GetAsync($"/api/v1/selections/product?{context}&scope=requisitions&id={product}")){Assert.Equal(HttpStatusCode.OK,lookup.StatusCode);Assert.DoesNotContain("preco",await lookup.Content.ReadAsStringAsync(),StringComparison.OrdinalIgnoreCase);}
            foreach(var kind in new[]{"supplier","depot"})using(var denied=await reader.GetAsync($"/api/v1/selections/{kind}?{context}&scope=requisitions"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            var convertUrl=url+"&acao=Converter";page=await Get(admin,convertUrl);Assert.Contains("readonly",page);Assert.Contains("data-purchase-unit",page);await Preview("requisicao-gerar-pedido",page);
            var conversion=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Converter",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version"),["Input.FornecedorId"]=supplier.ToString(),["Input.Prevista"]="2026-12-02",["Input.Items[0].Id"]=requestItem.ToString(),["Input.Items[0].ProdutoId"]=Guid.NewGuid().ToString(),["Input.Items[0].Quantidade"]="999",["Input.Items[0].PrecoUnitario"]="1.005"};
            using(var invalidRoute=await admin.PostAsync(root+$"&id={id}&acao=Converter&historicoPagina=0",new FormUrlEncodedContent(conversion)))Assert.Equal(HttpStatusCode.BadRequest,invalidRoute.StatusCode);
            var generatedUrl=await Post(admin,convertUrl,conversion);Assert.Equal(generatedUrl,await Post(admin,convertUrl,conversion));page=await Get(admin,generatedUrl);Assert.Contains("Abrir requisi",WebUtility.HtmlDecode(page));await Preview("requisicao-pedido-gerado",page);
            var order=await owner.QuerySingleAsync<Guid>("SELECT pedido_id FROM compras.requisicao_pedidos WHERE requisicao_id=@Id",new{Id=id});
            Assert.Equal(2.123456m,await owner.QuerySingleAsync<decimal>("SELECT quantidade FROM compras.pedido_itens WHERE pedido_id=@Id",new{Id=order}));
            var status=$"/api/v1/operacoes/status?{context}&kind=compras.requisicao.converter&key={conversion["Input.OperationId"]}&resource={id}";
            using(var response=await admin.GetAsync(status)){Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal("no-store",response.Headers.CacheControl!.ToString());using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());Assert.True(json.RootElement.GetProperty("confirmed").GetBoolean());Assert.Contains("/compras?",json.RootElement.GetProperty("resultUrl").GetString());}
            using(var denied=await reader.GetAsync(status))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            page=await Get(reader,url);Assert.Contains("Pedido gerado",page);Assert.DoesNotContain("Abrir pedido gerado",page);Assert.DoesNotContain("PrecoUnitario",page);Assert.Contains("receipt-history-list",page);Assert.Contains("Por Administrador",WebUtility.HtmlDecode(page));await Preview("requisicao-convertida-solicitante",page);
            using(var closed=await admin.GetAsync(url+"&acao=Editar"))Assert.Equal(HttpStatusCode.Redirect,closed.StatusCode);
            page=await Get(reader,root+"&acao=Nova");fields["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken");fields["Input.OperationId"]=Field(page,"Input.OperationId");fields["Input.Reference"]="REQ.HTTP.CANCEL";
            var cancelRequest=await Post(reader,root+"&acao=Nova",fields);page=await Get(reader,cancelRequest+"&acao=Cancelar");await Preview("requisicao-cancelar",page);
            await Post(reader,cancelRequest+"&acao=Cancelar",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Cancelar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version"),["Input.Reason"]="Necessidade cancelada HTTP"});
            page=await Get(reader,cancelRequest);Assert.Contains("Cancelada",page);Assert.Contains("Necessidade cancelada HTTP",page);await Preview("requisicao-cancelada",page);
            await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['compras.requisicoes.consultar'] WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND estabelecimento_id=@Branch",new{Branch=branch});
            using(var denied=await reader.GetAsync(root+"&acao=Nova"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await reader.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(fields)))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        }finally{await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=@Permissions WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND empresa_id=@Company AND estabelecimento_id=@Branch",new{Permissions=previous,Company=company,Branch=branch});}
    }
}

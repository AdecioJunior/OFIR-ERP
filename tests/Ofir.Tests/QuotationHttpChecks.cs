using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using Ofir.Compras;

namespace Ofir.Tests;

internal static class QuotationHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,string connection,PurchaseOrderService orders,ClaimsPrincipal actor,Guid company,Guid branch,Guid other,Guid product,Guid supplier,Guid supplier2,string password)
    {
        var directory=new DirectoryInfo(AppContext.BaseDirectory);while(directory is not null&&!File.Exists(Path.Combine(directory.FullName,"Ofir.sln")))directory=directory.Parent;Assert.NotNull(directory);
        var web=TestWebArtifact.Resolve(directory.FullName);
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var address=$"http://127.0.0.1:{port}";
        var start=new ProcessStartInfo("dotnet"){WorkingDirectory=web,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add(TestWebArtifact.AssemblyPath(web));start.ArgumentList.Add("--urls");start.ArgumentList.Add(address);
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ConnectionStrings__Ofir"]=connection;
        foreach(var key in new[]{"Integration__Enabled","Outbox__Enabled","Operations__Enabled"})start.Environment[key]="false";
        start.Environment["Logging__EventLog__LogLevel__Default"]="None";start.Environment["DataProtection__KeysPath"]=Path.Combine(directory.FullName,".local","http-test-keys");
        using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        static HttpClient Client(string url)=>new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new CookieContainer()}){BaseAddress=new Uri(url),Timeout=TimeSpan.FromSeconds(10)};
        using var admin=Client(address);using var reader=Client(address);using var requester=Client(address);
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"GET {url}: {r.StatusCode}; {WebUtility.HtmlDecode(html)}");return html;}
        async Task<string> Post(HttpClient client,string url,Dictionary<string,string> fields){using var r=await client.PostAsync(url,new FormUrlEncodedContent(fields));var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.Redirect,$"POST {url}: {r.StatusCode}; {WebUtility.HtmlDecode(html)}");return r.Headers.Location!.OriginalString;}
        async Task Login(HttpClient client,string login){var html=await Get(client,"/conta/entrar");await Post(client,"/conta/entrar",new(){["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Login"]=login,["Password"]=password});}
        async Task Preview(string name,string html){var folder=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(folder is null)return;html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(folder,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        var ct=CancellationToken.None;var context=$"empresaId={company}&estabelecimentoId={branch}";var root="/compras/cotacoes?"+context;
        async Task<Guid> Request(string reference)=>await orders.SaveRequisitionAsync(actor,company,branch,new(Guid.NewGuid(),null,0,reference,new(2100,1,1),"Necessidade sintética HTTP",[new(product,2.123456m)]),ct);
        try{
            var ready=false;for(var i=0;i<80;i++){if(process.HasExited)break;try{using var response=await admin.GetAsync("/health/ready");if(response.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}await Task.Delay(100);}Assert.True(ready,"Host sintético de cotações não ficou pronto.");
            await Login(admin,"QUOTE.ADMIN");await Login(reader,"QUOTE.READ");await Login(requester,"QUOTE.REQUEST");
            using(var denied=await requester.GetAsync(root))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await reader.GetAsync(root+"&acao=Nova"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            var page=await Get(admin,root);Assert.DoesNotContain("Input.Reference",page);await Preview("cotacoes-consulta",page);
            page=await Get(admin,root+"&acao=Nova");Assert.Contains("purchase-requisition",page);await Preview("cotacao-selecionar",page);
            var req=await Request("COT.HTTP");
            using(var lookup=await admin.GetAsync($"/api/v1/selections/purchase-requisition?{context}&scope=purchases&id={req}")){Assert.Equal(HttpStatusCode.OK,lookup.StatusCode);Assert.Contains(req.ToString(),await lookup.Content.ReadAsStringAsync());}
            using(var denied=await requester.GetAsync($"/api/v1/selections/purchase-requisition?{context}&scope=purchases&id={req}"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            var newUrl=root+$"&acao=Nova&requisicaoId={req}";page=await Get(admin,newUrl);await Preview("cotacao-nova",page);
            var creation=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Criar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.RequestVersion"]=Field(page,"Input.RequestVersion"),["Input.Reference"]="COT.HTTP"};
            using(var csrf=await admin.PostAsync(newUrl,new FormUrlEncodedContent(creation.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
            var url=await Post(admin,newUrl,creation);Assert.Equal(url,await Post(admin,newUrl,creation));var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.cotacoes WHERE requisicao_id=@Id",new{Id=req});
            var line=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.cotacao_itens WHERE cotacao_id=@Id",new{Id=id});
            page=await Get(admin,url);await Preview("cotacao-aberta",page);
            using(var cross=await admin.GetAsync($"/compras/cotacoes?empresaId={company}&estabelecimentoId={other}&id={id}"))Assert.Equal(HttpStatusCode.Forbidden,cross.StatusCode);
            async Task SaveOffer(Guid vendor,string price,string terms){
                var edit=url+"&acao=Proposta";var html=await Get(admin,edit);await Preview("cotacao-proposta",html);
                var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["command"]="Salvar",["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Version"]=Field(html,"Input.Version"),["Input.Reference"]="PROPOSTA.HTTP",["Input.FornecedorId"]=vendor.ToString(),["Input.Prevista"]="2100-01-03",["Input.Validade"]="2100-01-02",["Input.Condicoes"]=terms,["Input.Items[0].Id"]=line.ToString(),["Input.Items[0].ProdutoId"]=Guid.NewGuid().ToString(),["Input.Items[0].Quantidade"]="999",["Input.Items[0].PrecoUnitario"]=price};
                var invalid=new Dictionary<string,string>(fields){["Input.Items[0].PrecoUnitario"]="0.0000001"};using(var response=await admin.PostAsync(edit,new FormUrlEncodedContent(invalid))){Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal(fields["Input.OperationId"],Field(await response.Content.ReadAsStringAsync(),"Input.OperationId"));}
                await Post(admin,edit,fields);await Post(admin,edit,fields);
            }
            await SaveOffer(supplier,"2.123456","Fornecedor A: pagamento em 30 dias");await SaveOffer(supplier2,"1.005","Fornecedor B: entrega combinada");
            page=await Get(admin,url);Assert.Equal(2,Regex.Matches(page,"data-quotation-proposal").Count);Assert.Contains("Fornecedor B: entrega combinada",page);await Preview("cotacao-comparar",page);
            var readPage=await Get(reader,url);Assert.DoesNotContain("Escolher proposta</a>",readPage);Assert.DoesNotContain("Registrar proposta</a>",readPage);
            var proposal=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.cotacao_propostas WHERE cotacao_id=@Quote AND fornecedor_id=@Supplier",new{Quote=id,Supplier=supplier2});
            var choiceUrl=url+$"&acao=Escolher&propostaId={proposal}";page=await Get(admin,choiceUrl);await Preview("cotacao-escolher",page);
            var choice=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Escolher",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version"),["Input.Reason"]="Preço e entrega atendem à necessidade",["Input.Items[0].PrecoUnitario"]="999",["Input.FornecedorId"]=supplier.ToString()};
            var noReason=new Dictionary<string,string>(choice){["Input.Reason"]=""};using(var response=await admin.PostAsync(choiceUrl,new FormUrlEncodedContent(noReason))){Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("motivo",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));}
            var orderUrl=await Post(admin,choiceUrl,choice);Assert.Equal(orderUrl,await Post(admin,choiceUrl,choice));page=await Get(admin,orderUrl);Assert.Contains("Abrir cota",WebUtility.HtmlDecode(page));await Preview("cotacao-pedido-gerado",page);
            var order=await owner.QuerySingleAsync<Guid>("SELECT pedido_id FROM compras.cotacoes WHERE id=@Id",new{Id=id});
            Assert.Equal(1.005m,await owner.QuerySingleAsync<decimal>("SELECT preco_unitario FROM compras.pedido_itens WHERE pedido_id=@Id",new{Id=order}));Assert.Equal(2.123456m,await owner.QuerySingleAsync<decimal>("SELECT quantidade FROM compras.pedido_itens WHERE pedido_id=@Id",new{Id=order}));
            var status=$"/api/v1/operacoes/status?{context}&kind=compras.cotacao.escolher&key={choice["Input.OperationId"]}&resource={id}";
            using(var response=await admin.GetAsync(status)){Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal("no-store",response.Headers.CacheControl!.ToString());using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());Assert.True(json.RootElement.GetProperty("confirmed").GetBoolean());Assert.Contains(order.ToString(),json.RootElement.GetProperty("resultUrl").GetString());}
            using(var denied=await requester.GetAsync(status))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            page=await Get(admin,url);Assert.Contains("Proposta escolhida",page);Assert.Contains("Preço e entrega",WebUtility.HtmlDecode(page));Assert.Contains("Conferir proposta desta revis",WebUtility.HtmlDecode(page));await Preview("cotacao-escolhida",page);
            var req2=await Request("COT.HTTP.CANCEL");var quote2=await orders.CreateQuotationAsync(actor,company,branch,new(Guid.NewGuid(),req2,1,"COT.HTTP.CANCEL"),ct);
            var cancelUrl=root+$"&id={quote2}&acao=Cancelar";page=await Get(admin,cancelUrl);await Preview("cotacao-cancelar",page);
            await Post(admin,cancelUrl,new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Cancelar",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]=Field(page,"Input.Version"),["Input.Reason"]="Reabrir negociação futuramente"});
            page=await Get(admin,root+$"&id={quote2}");Assert.Contains("Cancelada",page);await Preview("cotacao-cancelada",page);
        }finally{
            if(!process.HasExited)process.Kill(entireProcessTree:true);await process.WaitForExitAsync();await Task.WhenAll(stdout,stderr);
        }
    }
}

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

internal static class PurchaseApprovalHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,string connection,PurchaseOrderService orders,ClaimsPrincipal actor,Guid company,Guid branch,Guid other,Guid product,Guid supplier,string password)
    {
        var rootDir=new DirectoryInfo(AppContext.BaseDirectory);while(rootDir is not null&&!File.Exists(Path.Combine(rootDir.FullName,"Ofir.sln")))rootDir=rootDir.Parent;Assert.NotNull(rootDir);
        var web=TestWebArtifact.Resolve(rootDir.FullName);using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();var address=$"http://127.0.0.1:{port}";
        var start=new ProcessStartInfo("dotnet"){WorkingDirectory=web,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add(TestWebArtifact.AssemblyPath(web));start.ArgumentList.Add("--urls");start.ArgumentList.Add(address);
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ConnectionStrings__Ofir"]=connection;foreach(var key in new[]{"Integration__Enabled","Outbox__Enabled","Operations__Enabled"})start.Environment[key]="false";start.Environment["Logging__EventLog__LogLevel__Default"]="None";start.Environment["DataProtection__KeysPath"]=Path.Combine(rootDir.FullName,".local","http-test-keys");
        using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        static HttpClient Client(string url)=>new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new CookieContainer()}){BaseAddress=new Uri(url),Timeout=TimeSpan.FromSeconds(10)};
        using var manager=Client(address);using var approver=Client(address);using var reader=Client(address);
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"GET {url}: {r.StatusCode}; {WebUtility.HtmlDecode(html)}");return html;}
        async Task<string> Post(HttpClient client,string url,Dictionary<string,string> fields){using var r=await client.PostAsync(url,new FormUrlEncodedContent(fields));var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.Redirect,$"POST {url}: {r.StatusCode}; {WebUtility.HtmlDecode(html)}");return r.Headers.Location!.OriginalString;}
        async Task Login(HttpClient client,string name){var page=await Get(client,"/conta/entrar");await Post(client,"/conta/entrar",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Login"]=name,["Password"]=password});}
        async Task Preview(string name,string html){var folder=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(folder is null)return;html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(folder,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        var context=$"empresaId={company}&estabelecimentoId={branch}";var root="/compras?"+context;var ct=CancellationToken.None;
        async Task<Guid> Create(string reference)=>await orders.SaveAsync(actor,company,branch,new(Guid.NewGuid(),null,0,reference,supplier,new(2100,1,1),[new(null,product,10,2.123456m)]),ct);
        Dictionary<string,string> Command(string html,string action)=>new(){["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["command"]=action,["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Version"]=Field(html,"Input.Version")};
        try{
            var ready=false;for(var i=0;i<80;i++){if(process.HasExited)break;try{using var r=await manager.GetAsync("/health/ready");if(r.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}await Task.Delay(100);}Assert.True(ready,"Host sintético de aprovação indisponível.");
            await Login(manager,"APPROVAL.MANAGER");await Login(approver,"APPROVAL.APPROVER");await Login(reader,"APPROVAL.READER");
            var id=await Create("APPROVAL.HTTP");var url=root+"&id="+id;var page=await Get(manager,url);Assert.Contains("Rascunho",page);Assert.DoesNotContain("Receber materiais deste pedido",page);await Preview("approval-draft",page);
            using(var denied=await manager.GetAsync(url+"&acao=Aprovar"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await approver.GetAsync(url+"&acao=Copiar"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await approver.GetAsync($"/compras?empresaId={company}&estabelecimentoId={other}&id={id}&acao=Aprovar"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            var submit=url+"&acao=Enviar";page=await Get(manager,submit);await Preview("approval-submit",page);var send=Command(page,"Enviar");
            using(var csrf=await manager.PostAsync(submit,new FormUrlEncodedContent(send.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
            await Post(manager,submit,send);await Post(manager,submit,send);page=await Get(approver,url);Assert.Contains("Aprovar pedido</a>",page);await Preview("approval-pending",page);
            var approve=url+"&acao=Aprovar";page=await Get(approver,approve);await Preview("approval-confirm",page);var yes=Command(page,"Aprovar");yes["Input.Reference"]="ALTERADO";yes["Input.Items[0].PrecoUnitario"]="999";
            await Post(approver,approve,yes);await Post(approver,approve,yes);page=await Get(manager,url);Assert.Contains("Aprovador sint",WebUtility.HtmlDecode(page));Assert.Contains("imut",WebUtility.HtmlDecode(page));Assert.DoesNotContain("Editar pedido</a>",page);await Preview("approval-approved",page);
            using(var edit=await manager.GetAsync(url+"&acao=Editar"))Assert.Equal(HttpStatusCode.Redirect,edit.StatusCode);
            Assert.Equal(2.123456m,await owner.QuerySingleAsync<decimal>("SELECT preco_unitario FROM compras.pedido_itens WHERE pedido_id=@Id",new{Id=id}));
            var status=$"/api/v1/operacoes/status?{context}&kind=compras.pedido.aprovar&key={yes["Input.OperationId"]}&resource={id}";
            using(var denied=await manager.GetAsync(status))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var ok=await approver.GetAsync(status)){Assert.Equal(HttpStatusCode.OK,ok.StatusCode);using var json=JsonDocument.Parse(await ok.Content.ReadAsStringAsync());Assert.True(json.RootElement.GetProperty("confirmed").GetBoolean());}
            var copyUrl=url+"&acao=Copiar";page=await Get(manager,copyUrl);await Preview("approval-copy-confirm",page);var copy=Command(page,"Copiar");copy["Input.Items[0].Quantidade"]="999";
            var editCopy=await Post(manager,copyUrl,copy);Assert.Equal(editCopy,await Post(manager,copyUrl,copy));page=await Get(manager,editCopy);Assert.Contains("Salvar rascunho",page);Assert.Equal("10",Field(page,"Input.Items[0].Quantidade"));await Preview("approval-copy-edit",page);
            var copied=await owner.QuerySingleAsync<Guid>("SELECT pedido_id FROM compras.pedido_copias WHERE origem_id=@Id",new{Id=id});var copiedDetail=await orders.DetailsAsync(actor,company,branch,copied,ct);Assert.Null(copiedDetail.Aprovacao);Assert.Empty(copiedDetail.Recebimentos);
            await PurchaseDocumentHttpChecks.VerifyAsync(owner,manager,reader,approver,orders,actor,company,branch,other,product,supplier,id,copied);
            var copiedPage=await Get(manager,root+"&id="+copied);Assert.Contains("Consultar pedido usado como fonte",copiedPage);await Preview("approval-copy-draft",copiedPage);
            var rejected=await Create("APPROVAL.REJECT.HTTP");var d=await orders.DetailsAsync(actor,company,branch,rejected,ct);await orders.SubmitPurchaseAsync(actor,company,branch,rejected,d.Pedido.Versao,Guid.NewGuid(),ct);
            var rejectUrl=root+"&id="+rejected+"&acao=Reprovar";page=await Get(approver,rejectUrl);await Preview("approval-reject",page);var no=Command(page,"Reprovar");no["Input.Reason"]="Conferir o preço e refazer a proposta";await Post(approver,rejectUrl,no);page=await Get(manager,root+"&id="+rejected);Assert.Contains("Reprovado",page);Assert.Contains("Conferir o pre",WebUtility.HtmlDecode(page));await Preview("approval-rejected",page);
            var cancel=url+"&acao=Cancelar";page=await Get(manager,cancel);var cancelFields=Command(page,"Cancelar");cancelFields["Input.Reason"]="Substituir por pedido corrigido";await Post(manager,cancel,cancelFields);page=await Get(manager,url);Assert.Contains("Cancelado",page);Assert.Contains("Aprovador sint",WebUtility.HtmlDecode(page));await Preview("approval-canceled",page);
        }finally{if(!process.HasExited)process.Kill(entireProcessTree:true);await process.WaitForExitAsync();await Task.WhenAll(stdout,stderr);}
    }
}

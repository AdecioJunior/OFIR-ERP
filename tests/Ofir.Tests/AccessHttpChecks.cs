using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class AccessHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner, string appConnection, Guid company, Guid branch, Guid alternativeBranch, Guid foreignCompany, Guid foreignBranch)
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName,"Ofir.sln"))) root=root.Parent;
        Assert.NotNull(root);
        var web=TestWebArtifact.Resolve(root.FullName);
        var dll=TestWebArtifact.AssemblyPath(web);
        Assert.True(File.Exists(dll),"Compile a solução em Release antes dos testes HTTP.");
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var address=$"http://127.0.0.1:{port}";
        var start=new ProcessStartInfo("dotnet") { WorkingDirectory=web, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true };
        start.ArgumentList.Add(dll); start.ArgumentList.Add("--urls"); start.ArgumentList.Add(address);
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
        start.Environment["Integration__Enabled"]="false";
        start.Environment["Outbox__Enabled"]="false";
        start.Environment["Operations__Enabled"]="false";
        start.Environment["ConnectionStrings__Ofir"]=appConnection;
        // Evita persistir chaves de teste fora do workspace.
        var keys=Path.Combine(root.FullName,".local","http-test-keys");
        start.Environment["DataProtection__KeysPath"]=keys;
        // Host sintético usa stdout/stderr; não depende de gravar no Event Log do Windows.
        start.Environment["Logging__EventLog__LogLevel__Default"]="None";
        using var process=Process.Start(start)!;
        var stdout=process.StandardOutput.ReadToEndAsync();
        var stderr=process.StandardError.ReadToEndAsync();
        using var admin=Client(address);
        using var person=Client(address);
        using var staleSession=Client(address);
        try
        {
            var ready=false;
            for(var attempt=0;attempt<80;attempt++)
            {
                if(process.HasExited) break;
                try { using var response=await admin.GetAsync("/health/ready"); if(response.IsSuccessStatusCode) { ready=true;break; } }
                catch(HttpRequestException) { }
                await Task.Delay(100);
            }
            var diagnostic="Host HTTP de teste não ficou pronto.";
            if(process.HasExited)
            {
                var output=await stdout+await stderr;
                var types=Regex.Matches(output,@"\b(?:[A-Za-z]+\.)*[A-Za-z]+Exception\b").Select(m=>m.Value).Distinct();
                diagnostic+=" Tipos de falha: "+string.Join(", ",types);
            }
            Assert.True(ready,diagnostic);
            var path=$"/usuarios?empresaId={company}&estabelecimentoId={branch}";
            using(var anonymous=await person.GetAsync(path)) Assert.Equal(HttpStatusCode.Redirect,anonymous.StatusCode);
            using(var missing=await admin.PostAsync("/conta/entrar",Form(("Login","ADMIN.TEST"),("Password","Synthetic-initial-123!")) ))
                Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);
            await LoginAsync(admin,"ADMIN.TEST","Synthetic-initial-123!","/");
            using(var choose=await admin.GetAsync("/"))
            {
                Assert.Equal(HttpStatusCode.Redirect,choose.StatusCode);
                Assert.Equal("/acesso",choose.Headers.Location?.OriginalString);
            }
            var home=$"/?empresaId={company}&estabelecimentoId={branch}";
            using(var response=await admin.GetAsync(home))
            {
                Assert.Equal(HttpStatusCode.OK,response.StatusCode);
                var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
                Assert.Contains("Menu principal",html);
                Assert.Contains("Unidade · Matriz",html);
                Assert.DoesNotContain("<span class=\"context-label\">Empresa</span>",html);
                Assert.Contains("Usuários e permissões",html);
                Assert.DoesNotContain("Outra empresa",html);
                AssertScopedLinks(html,company,branch);
            }
            using(var alternate=await admin.GetAsync($"/?empresaId={company}&estabelecimentoId={alternativeBranch}"))
            {
                Assert.Equal(HttpStatusCode.OK,alternate.StatusCode);
                AssertScopedLinks(WebUtility.HtmlDecode(await alternate.Content.ReadAsStringAsync()),company,alternativeBranch);
            }
            using(var denied=await admin.GetAsync($"/?empresaId={foreignCompany}&estabelecimentoId={foreignBranch}"))
                Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var malformed=await admin.GetAsync("/?empresaId=invalid")) Assert.Equal(HttpStatusCode.BadRequest,malformed.StatusCode);
            using(var missingScope=await admin.GetAsync($"/?empresaId={company}")) Assert.Equal(HttpStatusCode.Forbidden,missingScope.StatusCode);
            using(var list=await admin.GetAsync(path)) Assert.Equal(HttpStatusCode.OK,list.StatusCode);
            using(var denied=await admin.GetAsync($"/usuarios?empresaId={foreignCompany}&estabelecimentoId={foreignBranch}"))
                Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var csrf=await admin.PostAsync(path+"&handler=Permissions",Form(("id",Guid.NewGuid().ToString()),("version","1"))))
                Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
            var token=await TokenAsync(admin,path+"&novo=true");
            using(var created=await admin.PostAsync(path+"&handler=Create",Form(("__RequestVerificationToken",token),
                ("login","HTTP.PERSON"),("name","Pessoa HTTP sintética"),("password","Http-initial-123!"),("permissions","cadastros.consultar"))))
                Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);
            var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON'");
            await LoginAsync(person,"HTTP.PERSON","Http-initial-123!","/conta/senha");
            await LoginAsync(staleSession,"HTTP.PERSON","Http-initial-123!","/conta/senha");
            using(var pending=await person.GetAsync(path)) Assert.Equal(HttpStatusCode.Forbidden,pending.StatusCode);
            token=await TokenAsync(person,"/conta/senha");
            using(var invalid=await person.PostAsync("/conta/senha",Form(("__RequestVerificationToken",token),
                ("CurrentPassword","Http-initial-123!"),("NewPassword","Http-changed-456!"),("Confirmation","Mismatch-123456"))))
            {
                Assert.Equal(HttpStatusCode.OK,invalid.StatusCode);
                var html=await invalid.Content.ReadAsStringAsync();
                Assert.DoesNotContain("Http-initial-123!",html); Assert.DoesNotContain("Http-changed-456!",html);
            }
            token=await TokenAsync(person,"/conta/senha");
            using(var changed=await person.PostAsync("/conta/senha",Form(("__RequestVerificationToken",token),
                ("CurrentPassword","Http-initial-123!"),("NewPassword","Http-changed-456!"),("Confirmation","Http-changed-456!"))))
                Assert.Equal(HttpStatusCode.Redirect,changed.StatusCode);
            using(var signedOut=await person.GetAsync(path)) Assert.Equal(HttpStatusCode.Redirect,signedOut.StatusCode);
            using(var invalidated=await staleSession.GetAsync("/conta/senha")) Assert.Equal(HttpStatusCode.Redirect,invalidated.StatusCode);
            await LoginAsync(person,"HTTP.PERSON","Http-changed-456!","/");
            using(var autoSelect=await person.GetAsync("/"))
            {
                Assert.Equal(HttpStatusCode.Redirect,autoSelect.StatusCode);
                Assert.Contains(branch.ToString(),autoSelect.Headers.Location?.OriginalString);
            }
            using(var limited=await person.GetAsync(home))
            {
                Assert.Equal(HttpStatusCode.OK,limited.StatusCode);
                var html=WebUtility.HtmlDecode(await limited.Content.ReadAsStringAsync());
                Assert.Contains("Cadastros",html);
                Assert.DoesNotContain("href=\"/usuarios",html);
                Assert.DoesNotContain("href=\"/organizacao",html);
                AssertScopedLinks(html,company,branch);
            }
            using(var denied=await person.GetAsync(path)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            var api=$"/api/acesso/empresas/{company}/estabelecimentos/{branch}";
            using(var allowed=await person.GetAsync(api)) Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
            await OperationalHttpChecks.VerifyAsync(person,company,branch);
            token=await TokenAsync(admin,path+"&editId="+id);
            using(var revoked=await admin.PostAsync(path+"&handler=Permissions",Form(("__RequestVerificationToken",token),("id",id.ToString()),("version","1"))))
                Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);
            using(var denied=await person.GetAsync(api)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await person.GetAsync(home)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            Assert.Empty(await owner.QueryAsync<string>("SELECT unnest(permissoes) FROM infra.acessos WHERE usuario_id=@Id",new {Id=id}));
            await StockHttpChecks.VerifyAsync(owner,admin,person,company,branch,alternativeBranch,id);
            await ProductionHttpChecks.VerifyAsync(owner,admin,person,company,branch,alternativeBranch);
            await OperationalHttpChecks.VerifyLoginRateLimitAsync(person);
            await PrivacyPolicyHttpChecks.VerifyAsync(owner,admin,person,company,branch);
            await LookupHttpChecks.VerifyAsync(admin,person,company,branch);
        }
        catch(Exception error)
        {
            if(!process.HasExited) process.Kill(entireProcessTree:true);
            await process.WaitForExitAsync();
            var output=await stdout+await stderr;
            var types=Regex.Matches(output,@"\b(?:[A-Za-z]+\.)*[A-Za-z]+Exception\b").Select(m=>m.Value).Distinct();
            throw new InvalidOperationException("Falha HTTP. Tipos de erro do host: "+string.Join(", ",types),error);
        }
        finally
        {
            if(!process.HasExited) process.Kill(entireProcessTree:true);
            await process.WaitForExitAsync();
            await Task.WhenAll(stdout,stderr);
        }
    }

    private static void AssertScopedLinks(string html,Guid company,Guid branch)
    {
        var links=Regex.Matches(html,"href=\"([^\"]+)\"").Select(m=>m.Groups[1].Value)
            .Where(link=>link.StartsWith("/cadastros",StringComparison.OrdinalIgnoreCase)
                || link.StartsWith("/usuarios",StringComparison.OrdinalIgnoreCase)
                || link.StartsWith("/organizacao",StringComparison.OrdinalIgnoreCase)
                || link.StartsWith("/estoque",StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(links);
        foreach(var link in links)
        {
            Assert.Contains($"empresaId={company}",link,StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"estabelecimentoId={branch}",link,StringComparison.OrdinalIgnoreCase);
        }
    }

    private static HttpClient Client(string address) => new(new HttpClientHandler { AllowAutoRedirect=false, CookieContainer=new CookieContainer() })
        { BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(5) };

    private static FormUrlEncodedContent Form(params (string Key,string Value)[] values) =>
        new(values.Select(v=>new KeyValuePair<string,string>(v.Key,v.Value)));

    private static async Task<string> TokenAsync(HttpClient client,string path)
    {
        using var response=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();
        var match=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success,"Token antiforgery ausente.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task LoginAsync(HttpClient client,string login,string password,string destination)
    {
        var token=await TokenAsync(client,"/conta/entrar");
        using var response=await client.PostAsync("/conta/entrar",Form(("__RequestVerificationToken",token),("Login",login),("Password",password)));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Equal(destination,response.Headers.Location?.OriginalString);
    }
}

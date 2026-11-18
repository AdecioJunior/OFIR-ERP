using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;
namespace Ofir.Tests;

internal static class Sprint5HttpChecks
{
    private static string Base64(byte[] bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    private static string Token(RSA rsa,string subject,string issuer="https://ofir.local/issuer",string audience="ofir-production",int lifetime=300)
    {
        var head=Base64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
        var payload=Base64(JsonSerializer.SerializeToUtf8Bytes(new{iss=issuer,aud=audience,sub=subject,exp=DateTimeOffset.UtcNow.ToUnixTimeSeconds()+lifetime}));
        var unsigned=head+"."+payload;return unsigned+"."+Base64(rsa.SignData(Encoding.UTF8.GetBytes(unsigned),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
    }
    private static int Port(){using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();return ((IPEndPoint)listener.LocalEndpoint).Port;}
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ClaimsPrincipal actor,Guid company,Guid branch,string subject,ReportInput prior)
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Ofir.sln")))root=root.Parent;Assert.NotNull(root);
        var web=TestWebArtifact.Resolve(root.FullName);using var rsa=RSA.Create(2048);var address=$"http://127.0.0.1:{Port()}";
        var start=new ProcessStartInfo("dotnet"){WorkingDirectory=web,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add(TestWebArtifact.AssemblyPath(web));start.ArgumentList.Add("--urls");start.ArgumentList.Add(address);
        // NpgsqlDataSource.ConnectionString deliberately omits secrets after use; reuse the protected environment and replace only the test database.
        var testConnection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=owner.Database,Pooling=false};
        start.Environment["ConnectionStrings__Ofir"]=testConnection.ConnectionString;
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["DataProtection__KeysPath"]=Path.Combine(root.FullName,".local","http-test-keys");
        start.Environment["Logging__EventLog__LogLevel__Default"]="None";start.Environment["Outbox__Enabled"]="false";
        start.Environment["Operations__Enabled"]="false";
        start.Environment["Integration__Enabled"]="true";start.Environment["Integration__Issuer"]="https://ofir.local/issuer";start.Environment["Integration__Audience"]="ofir-production";
        start.Environment["Integration__DevelopmentPublicKeyPem"]=rsa.ExportSubjectPublicKeyInfoPem();
        using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(15)};
        var token=Token(rsa,subject);
        try
        {
            var ready=false;for(var i=0;i<100&&!process.HasExited;i++){try{using var health=await client.GetAsync("/health/ready");if(health.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}await Task.Delay(100);}Assert.True(ready,"Host sintético de integração não ficou pronto.");
            var prefix=$"/api/v1/integracao/empresas/{company}/estabelecimentos/{branch}";var url=$"{prefix}/ordens/{prior.OrdemId}/etapas/{prior.EtapaId}/apontamentos";
            Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(prefix+"/ordens")).StatusCode);
            async Task<HttpResponseMessage> Read(string token,string? path=null){using var req=new HttpRequestMessage(HttpMethod.Get,path??prefix+"/ordens");req.Headers.Authorization=new("Bearer",token);return await client.SendAsync(req);}
            using(var ok=await Read(token))Assert.Equal(HttpStatusCode.OK,ok.StatusCode);
            foreach(var invalid in new[]{Token(rsa,subject,issuer:"https://other.invalid"),Token(rsa,subject,audience:"other"),Token(rsa,subject,lifetime:-120),Token(rsa,"unregistered")}){using var denied=await Read(invalid);Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);}
            using var wrongKey=RSA.Create(2048);using(var denied=await Read(Token(wrongKey,subject)))Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
            using(var forbidden=await Read(token,$"/api/v1/integracao/empresas/{company}/estabelecimentos/{Guid.NewGuid()}/ordens"))Assert.Equal(HttpStatusCode.Unauthorized,forbidden.StatusCode);
            using(var internalDenied=await Read(token,$"/api/v1/acesso/empresas/{company}/estabelecimentos/{branch}"))Assert.Equal(HttpStatusCode.Unauthorized,internalDenied.StatusCode);
            var key=Guid.NewGuid();
            // Legacy model 1 calculates the immutable recipe consumption; preserve its factors regardless of ordering.
            var factors=await owner.QueryAsync<(Guid Product,decimal Factor)>("SELECT produto_id,por_unidade FROM prod.ordem_insumos WHERE ordem_id=@Order",new{Order=prior.OrdemId});
            var body=JsonSerializer.Serialize(new{quantidade=0.25m,perdas=0,observacoes="Teste de resposta perdida",motivoPerda="",liberarRestante=false,materiais=prior.Materials.Select(m=>new{m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId,quantidade=factors.Single(f=>f.Product==m.ProdutoId).Factor*0.25m})},new JsonSerializerOptions(JsonSerializerDefaults.Web));
            async Task<HttpResponseMessage> Post(string content,Guid? operation,string? requestPath=null){using var req=new HttpRequestMessage(HttpMethod.Post,requestPath??url){Content=new StringContent(content,Encoding.UTF8,"application/json")};req.Headers.Authorization=new("Bearer",token);if(operation.HasValue)req.Headers.Add("Idempotency-Key",operation.Value.ToString());return await client.SendAsync(req);}
            using(var noKey=await Post(body,null))Assert.Equal(HttpStatusCode.BadRequest,noKey.StatusCode);
            using(var invalidQuantity=await Post(body.Replace("0.25","0"),Guid.NewGuid()))Assert.Equal(HttpStatusCode.UnprocessableEntity,invalidQuantity.StatusCode);
            var wrongStepUrl=url.Replace(prior.EtapaId.ToString(),Guid.NewGuid().ToString());
            using(var wrongStep=await Post(body,Guid.NewGuid(),wrongStepUrl))Assert.Equal(HttpStatusCode.Forbidden,wrongStep.StatusCode);
            using(var unknown=await Read(token,prefix+"/ordens/"+Guid.NewGuid()))Assert.Equal(HttpStatusCode.NotFound,unknown.StatusCode);
            using(var contract=await Read(token,prefix+"/openapi.json")){Assert.Equal(HttpStatusCode.OK,contract.StatusCode);using var json=JsonDocument.Parse(await contract.Content.ReadAsStringAsync());Assert.Equal("3.0.3",json.RootElement.GetProperty("openapi").GetString());}
            var identities=new IntegrationIdentityService(source,new AccessService(source),new ApplicationTransaction(source));
            var readProfile=await identities.CreateAsync(actor,company,branch,"Somente consulta","https://ofir.local/issuer",subject+"-read",["producao.consultar"],DateTime.UtcNow.AddHours(1),CancellationToken.None);
            using(var deniedRequest=new HttpRequestMessage(HttpMethod.Post,url){Content=new StringContent(body,Encoding.UTF8,"application/json")}){
                deniedRequest.Headers.Authorization=new("Bearer",Token(rsa,subject+"-read"));deniedRequest.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString());
                using var deniedResponse=await client.SendAsync(deniedRequest);Assert.Equal(HttpStatusCode.Forbidden,deniedResponse.StatusCode);
            }
            await identities.RevokeAsync(actor,company,branch,readProfile,1,CancellationToken.None);
            var statusUrl=$"{prefix}/ordens/{prior.OrdemId}/etapas/{prior.EtapaId}/operacoes/{key}";
            using(var before=await Read(token,statusUrl)){Assert.Equal(HttpStatusCode.OK,before.StatusCode);Assert.False(JsonDocument.Parse(await before.Content.ReadAsStringAsync()).RootElement.GetProperty("confirmed").GetBoolean());}
            // Real HTTP forwarding proxy consumes a successful upstream response, then drops the caller's socket.
            var proxy=new TcpListener(IPAddress.Loopback,0);proxy.Start();var proxyPort=((IPEndPoint)proxy.LocalEndpoint).Port;
            var dropped=Task.Run(async()=>{using var socket=await proxy.AcceptTcpClientAsync();using var stream=socket.GetStream();var data=new byte[16384];var used=0;while(used<data.Length){var n=await stream.ReadAsync(data.AsMemory(used));if(n==0)break;used+=n;if(Encoding.ASCII.GetString(data,0,used).Contains("\r\n\r\n"))break;}using var committed=await Post(body,key);Assert.Equal(HttpStatusCode.Created,committed.StatusCode);socket.Client.LingerState=new LingerOption(true,0);socket.Close();});
            try{using var caller=new HttpClient(){Timeout=TimeSpan.FromSeconds(15)};await Assert.ThrowsAsync<HttpRequestException>(async()=>{using var response=await caller.PostAsync($"http://127.0.0.1:{proxyPort}/lost-reply",new StringContent(body,Encoding.UTF8,"application/json"));});await dropped;}finally{proxy.Stop();}
            using(var after=await Read(token,statusUrl)){Assert.Equal(HttpStatusCode.OK,after.StatusCode);Assert.True(JsonDocument.Parse(await after.Content.ReadAsStringAsync()).RootElement.GetProperty("confirmed").GetBoolean());}
            using(var replay=await Post(body,key))Assert.Equal(HttpStatusCode.Created,replay.StatusCode);
            using(var conflict=await Post(body.Replace("0.25","0.2"),key))Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode);
            Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.apontamentos WHERE operacao_id=@Key",new{Key=key}));
            Assert.Equal("API",await owner.QuerySingleAsync<string>("SELECT origem FROM infra.auditoria WHERE operacao='producao.apontar' AND dados->'Changes'->>'OperationId'=@Key",new{Key=key.ToString()}));
            await owner.ExecuteAsync("UPDATE infra.integracao_acessos SET ativo=false,versao=versao+1 WHERE sujeito=@Subject",new{Subject=subject});
            using(var revoked=await Read(token))Assert.Equal(HttpStatusCode.Unauthorized,revoked.StatusCode);
            using(var revoked=await Post(body,key))Assert.Equal(HttpStatusCode.Unauthorized,revoked.StatusCode);
            await owner.ExecuteAsync("UPDATE infra.integracao_acessos SET ativo=true,versao=1 WHERE sujeito=@Subject",new{Subject=subject});
            process.Kill(true);await process.WaitForExitAsync();
            // A second host instance must resume the expired claim left by a previous worker.
            await owner.ExecuteAsync("UPDATE prod.outbox_entregas SET reivindicada_ate=clock_timestamp()-interval '1 second' WHERE estado='L'");
            start.Environment["Outbox__Enabled"]="true";start.Environment["Outbox__PollMilliseconds"]="100";
            testConnection.Pooling=true;start.Environment["ConnectionStrings__Ofir"]=testConnection.ConnectionString;
            using var resumed=Process.Start(start)!;var resumedOut=resumed.StandardOutput.ReadToEndAsync();var resumedErr=resumed.StandardError.ReadToEndAsync();
            try{
                var drained=false;for(var i=0;i<300&&!resumed.HasExited;i++){
                    drained=await owner.QuerySingleAsync<bool>("SELECT NOT EXISTS(SELECT 1 FROM prod.outbox o LEFT JOIN prod.outbox_entregas p ON p.evento_id=o.id AND p.destino='simulador-local-v1' WHERE p.estado IS NULL OR p.estado IN ('P','L'))");
                    if(drained)break;await Task.Delay(100);
                }
                var pending=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.outbox o LEFT JOIN prod.outbox_entregas p ON p.evento_id=o.id AND p.destino='simulador-local-v1' WHERE p.estado IS NULL OR p.estado IN ('P','L')");
                Assert.True(drained,$"O worker reiniciado precisa retomar a fila: {pending} eventos pendentes; host encerrado: {resumed.HasExited}.");
                Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.apontamentos WHERE operacao_id=@Key",new{Key=key}));
            }finally{if(!resumed.HasExited)resumed.Kill(true);await resumed.WaitForExitAsync();var workerLogs=await resumedOut+await resumedErr;Assert.False(workerLogs.Contains(token,StringComparison.Ordinal),"Logs não podem conter token bearer.");}
        }
        finally{if(!process.HasExited)process.Kill(true);await process.WaitForExitAsync();var logs=await stdout+await stderr;Assert.False(logs.Contains(token,StringComparison.Ordinal),"Logs não podem conter token bearer.");}
    }
}

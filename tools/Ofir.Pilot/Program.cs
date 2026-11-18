using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;

// Qualification only: unique disposable database on the dedicated OFIR instance. No production deploy.
if(args.Length!=2)throw new InvalidOperationException("Informe candidato verificado e diretório privado do ensaio.");
var candidate=Path.GetFullPath(args[0]);var output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
var adminString=Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")??throw new InvalidOperationException("Configure a instância OFIR local.");
var guard=new NpgsqlConnectionStringBuilder(adminString);
if(guard.Host!="127.0.0.1"||guard.Port!=55432||guard.Database!="postgres"||guard.Username!="ofir_admin")throw new InvalidOperationException("Qualificação restrita à instância OFIR.");
var database="ofir_hml_"+Guid.NewGuid().ToString("N");
await using var admin=new NpgsqlConnection(adminString);await admin.OpenAsync();await admin.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
try{
    var migration=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!){Database=database,Pooling=false};
    var appString=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=database,Pooling=true,MaxPoolSize=10};
    await using var owner=new NpgsqlConnection(migration.ConnectionString);await owner.OpenAsync();
    await owner.ExecuteAsync("SELECT pg_advisory_lock(736402101)");
    try{Ensure(await Migrate()!=0,"Exclusão mútua de migrations não respeitada.");}finally{await owner.ExecuteAsync("SELECT pg_advisory_unlock(736402101)");}
    Ensure(await Migrate()==0&&await Migrate()==0,"Migrations do artefato falharam.");
    using var rsa=RSA.Create(2048);var opsKey=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    await using var source=new NpgsqlDataSourceBuilder(appString.ConnectionString){Name="PilotFixture"}.Build();
    var access=new AccessService(source);var tx=new ApplicationTransaction(source);var stock=new StockMovementService(source,access,tx);
    var master=new StockCatalogService(source,access,tx);var catalog=new ProductionCatalogService(source,access,tx);var production=new ProductionOrderService(source,access,tx,new ProductionStockService());
    var company=Guid.NewGuid();var branch=Guid.NewGuid();var user=Guid.NewGuid();var tokenSubjects=new Dictionary<Guid,string>();
    string[] rights=["cadastros.consultar","cadastros.gerir","producao.consultar","producao.gerir","producao.apontar","estoque.consultar","estoque.movimentar","integracoes.gerir"];
    await owner.ExecuteAsync("""
        INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'HML','Demonstração sintética');
        INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Unidade sintética','M');
        INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'HML.ADMIN','Administrador sintético','not-a-login');
        INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@User,@Company,@Branch,@Rights);
        """,new{Company=company,Branch=branch,User=user,Rights=rights});
    static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"qualification"));
    var actor=Actor(user);var unit=await master.SaveAsync(actor,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),default);
    var raw=await master.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"MP","Matéria-prima sintética",unit,false,0),default);
    var product=await master.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"PA","Produto sintético",unit,false,0),default);
    var depot=await master.SaveAsync(actor,company,branch,CatalogKind.Deposito,new(null,"D","Depósito sintético",null,false,0),default);
    await stock.MoveAsync(actor,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,new(depot,raw,null,null),100000,"Preparação sintética"),default);
    for(var i=0;i<500;i++)await master.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"CAT-"+i.ToString("D4"),"Produto de volume sintético",unit,false,0),default);
    var phase=await catalog.SavePhaseAsync(actor,company,branch,null,"F","Produzir",true,0,default,new(true,true,true,false));
    var station=await catalog.SaveStationAsync(actor,company,branch,null,"P","Posto sintético",true,0,[phase],default);
    var profiles=new IntegrationIdentityService(source,access,tx);var plans=new List<(Guid User,Guid Plan,string Token)>();
    for(var i=0;i<10;i++){
        var operatorId=Guid.NewGuid();var subject="hml-"+Guid.NewGuid().ToString("N");
        await owner.ExecuteAsync("""
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,@Login,'Operador sintético','not-a-login');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@User,@Company,@Branch,ARRAY['producao.consultar','producao.apontar','integracoes.gerir']);
            """,new{User=operatorId,Login="HML.OP."+i,Company=company,Branch=branch});
        await profiles.CreateAsync(Actor(operatorId),company,branch,"Carga sintética","https://ofir.local/issuer",subject,["producao.consultar","producao.apontar"],DateTime.UtcNow.AddHours(1),default);
        var plan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Carga sintética",0,[new(raw,1,10)],[new(10,phase,station,operatorId)]),default,usePhaseSettings:true);
        await catalog.PublishAsync(actor,company,branch,plan,1,default);plans.Add((operatorId,plan,Token(rsa,subject)));
    }
    var migrations=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM public.schemaversions");
    var prefix=$"/api/v1/integracao/empresas/{company}/estabelecimentos/{branch}";
    var samples=new List<object>();var measurements=new System.Collections.Concurrent.ConcurrentBag<(string Kind,double Ms)>();
    var requests=0;var reports=0;var replays=0;var correlation=Guid.NewGuid();
    var address="http://127.0.0.1:"+Port();var host=StartHost(address,"Development",true);
    try{
        using var client=new HttpClient(){BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(30)};await Ready(client);
        using(var denied=await client.GetAsync("/ops/snapshot"))Ensure(denied.StatusCode==HttpStatusCode.NotFound,"Diagnóstico sem chave exposto.");
        using(var stopped=await Ops(client,"/ops/stop",HttpMethod.Post))Ensure(stopped.StatusCode==HttpStatusCode.Conflict,"Encerramento deve exigir drenagem.");
        foreach(var concurrency in new[]{1,5,10}){
            measurements.Clear();var jobs=new List<List<(Guid Order,Guid Step)>>();
            for(var p=0;p<concurrency;p++){
                var batch=new List<(Guid,Guid)>();for(var n=0;n<5;n++){
                    var order=await production.CreateAsync(actor,company,branch,new(Guid.NewGuid(),plans[p].Plan,"HML-"+Guid.NewGuid().ToString("N"),1,depot,null,null),default);
                    var detail=(await production.DetailsAsync(actor,company,branch,order,default))!;batch.Add((order,detail.Steps.Single().Id));
                }jobs.Add(batch);
            }
            var watch=Stopwatch.StartNew();var before=requests;
            await Task.WhenAll(Enumerable.Range(0,concurrency).Select(async p=>{
                foreach(var job in jobs[p]){
                    await Request(client,HttpMethod.Get,prefix+"/ordens/"+job.Order,plans[p].Token,null,null,"consulta",HttpStatusCode.OK);
                    var step=prefix+$"/ordens/{job.Order}/etapas/{job.Step}";
                    await Request(client,HttpMethod.Post,step+"/inicio",plans[p].Token,Guid.NewGuid(),new{observacoes="Carga sintética"},"início",HttpStatusCode.Created);
                    var key=Guid.NewGuid();var body=new{quantidade=1,perdas=0,observacoes="Carga sintética",materiais=new[]{new{produtoId=raw,depositoId=depot,quantidade=1}}};
                    await Request(client,HttpMethod.Post,step+"/apontamentos",plans[p].Token,key,body,"apontamento",HttpStatusCode.Created);Interlocked.Increment(ref reports);
                    if(job==jobs[p][0]){
                        await Request(client,HttpMethod.Post,step+"/apontamentos",plans[p].Token,key,body,"reenvio",HttpStatusCode.Created);Interlocked.Increment(ref replays);
                        await Request(client,HttpMethod.Post,step+"/apontamentos",plans[p].Token,key,new{quantidade=.5m,observacoes="Conflito sintético"},"conflito esperado",HttpStatusCode.Conflict);
                    }
                }
            }));watch.Stop();
            var durations=measurements.GroupBy(m=>m.Kind).Select(g=>new{kind=g.Key,count=g.Count(),p50=Percentile(g.Select(m=>m.Ms),.5),p95=Percentile(g.Select(m=>m.Ms),.95),p99=Percentile(g.Select(m=>m.Ms),.99)}).ToArray();
            samples.Add(new{concurrency,orders=concurrency*5,requests=requests-before,seconds=watch.Elapsed.TotalSeconds,requestsPerSecond=(requests-before)/watch.Elapsed.TotalSeconds,latencyMilliseconds=durations});
        }
        Ensure(await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.apontamentos")==reports,"Reenvio duplicou apontamentos.");
        // Isolate only this disposable database. Liveness remains up while readiness loses its dependency.
        await admin.ExecuteAsync($"ALTER DATABASE {database} ALLOW_CONNECTIONS false");
        try{
            await admin.ExecuteAsync("SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname=@Database AND usename='ofir_app'",new{Database=database});
            using var live=await client.GetAsync("/health/live");using var unavailable=await client.GetAsync("/health/ready");
            Ensure(live.IsSuccessStatusCode&&unavailable.StatusCode==HttpStatusCode.ServiceUnavailable,"Liveness/readiness não distinguiram dependência indisponível.");
            using var failed=await Ops(client,"/ops/snapshot",HttpMethod.Get);using var json=JsonDocument.Parse(await failed.Content.ReadAsStringAsync());Ensure(!json.RootElement.GetProperty("ready").GetBoolean(),"Diagnóstico indisponível incorreto.");
        }finally{await admin.ExecuteAsync($"ALTER DATABASE {database} ALLOW_CONNECTIONS true");}
        source.Clear();await Ready(client);
        var drainOrder=await production.CreateAsync(actor,company,branch,new(Guid.NewGuid(),plans[0].Plan,"HML-DRAIN",1,depot,null,null),default);
        var drainStep=(await production.DetailsAsync(actor,company,branch,drainOrder,default))!.Steps.Single().Id;
        await using(var gate=await owner.BeginTransactionAsync()){
            await owner.ExecuteAsync("SELECT 1 FROM prod.ordens WHERE id=@Id FOR UPDATE",new{Id=drainOrder},gate);
            var inFlight=Request(client,HttpMethod.Post,prefix+$"/ordens/{drainOrder}/etapas/{drainStep}/inicio",plans[0].Token,Guid.NewGuid(),new{observacoes="Drenagem sintética"},"drenagem",HttpStatusCode.Created);
            var blocked=false;for(var n=0;n<100;n++){await owner.ExecuteAsync("SELECT pg_stat_clear_snapshot()",transaction:gate);blocked=await owner.QuerySingleAsync<bool>("SELECT EXISTS(SELECT 1 FROM pg_locks l JOIN pg_stat_activity a ON a.pid=l.pid WHERE a.datname=current_database() AND a.usename='ofir_app' AND NOT l.granted)",transaction:gate);if(blocked)break;await Task.Delay(50);}Ensure(blocked,"Não houve operação em andamento no ensaio de drenagem.");
            using var drained=await Ops(client,"/ops/drain",HttpMethod.Post);Ensure(drained.IsSuccessStatusCode,"Drenagem falhou.");
            using var denied=await client.GetAsync(prefix+"/ordens");Ensure(denied.StatusCode==HttpStatusCode.ServiceUnavailable&&denied.Headers.Contains("X-Request-Id"),"Drenagem deve recusar e preservar diagnóstico/correlação.");
            using var notReady=await client.GetAsync("/health/ready");Ensure(notReady.StatusCode==HttpStatusCode.ServiceUnavailable,"Drenagem permaneceu pronta.");
            await gate.CommitAsync();await inFlight;
        }
        using(var metrics=await Ops(client,"/ops/snapshot",HttpMethod.Get)){
            var text=await metrics.Content.ReadAsStringAsync();using var json=JsonDocument.Parse(text);
            Ensure(json.RootElement.GetProperty("activeOperations").GetInt32()==0,"Operação ficou retida após drenagem.");
            Ensure(!text.Contains(opsKey,StringComparison.Ordinal)&&!text.Contains(appString.Password!,StringComparison.Ordinal),"Diagnóstico contém segredo.");
            await File.WriteAllTextAsync(Path.Combine(output,"operations.json"),text);
        }
        await Stop(client,host.Process);
    }finally{await host.DisposeAsync();}
    // The very same published artifact starts in Production with HTTPS and a pinned local certificate.
    using var tlsRsa=RSA.Create(2048);var certificateRequest=new CertificateRequest("CN=OFIR local qualification",tlsRsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    var san=new SubjectAlternativeNameBuilder();san.AddIpAddress(IPAddress.Loopback);certificateRequest.CertificateExtensions.Add(san.Build());
    using var certificate=certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddDays(1));
    var certificatePath=Path.Combine(output,"tls.pfx");var certificatePassword=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));await File.WriteAllBytesAsync(certificatePath,certificate.Export(X509ContentType.Pfx,certificatePassword));
    try{
        var https="https://127.0.0.1:"+Port();var secureHost=StartHost(https,"Production",false,certificatePath,certificatePassword);
        try{using var handler=new HttpClientHandler{ServerCertificateCustomValidationCallback=(_,cert,_,_)=>cert is not null&&cert.GetCertHashString(HashAlgorithmName.SHA256)==certificate.GetCertHashString(HashAlgorithmName.SHA256)};
            using var client=new HttpClient(handler){BaseAddress=new Uri(https),Timeout=TimeSpan.FromSeconds(15)};await Ready(client);await Stop(client,secureHost.Process);
        }finally{await secureHost.DisposeAsync();}
    }finally{File.Delete(certificatePath);}
    var reconciliation=await RecoveryReconciliation.ReadAsync(owner,null);Ensure(reconciliation.Consistent,"Ensaio terminou com divergências de estoque.");
    var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(candidate,"candidate.json")));
    var result=new{version=1,purpose="demonstracao-e-avaliacao",sourceCommit=manifest.RootElement.GetProperty("sourceCommit").GetString(),workingTree=manifest.RootElement.GetProperty("workingTree").GetBoolean(),
        capturedUtc=DateTimeOffset.UtcNow,os=System.Runtime.InteropServices.RuntimeInformation.OSDescription,runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
        logicalProcessors=Environment.ProcessorCount,totalAvailableMemoryBytes=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
        postgresql=await owner.QuerySingleAsync<string>("SHOW server_version"),migrations,catalogProducts=502,operators=10,apiMode="Development HTTP loopback; Production HTTPS verificado separadamente",samples,
        requests,reports,replays,reconciliation,migrationExclusion=true,dependencyFailure=true,gracefulDrain=true,productionHttps=true,productionAuthorized=false,
        customerCapacityTarget=(string?)null,rpoTarget=(double?)null,rtoTarget=(double?)null,scope="Referência sintética local, não homologação de terminais/rede do cliente."};
    var reportPath=Path.Combine(output,"qualification.json");await File.WriteAllTextAsync(reportPath,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(new{verified=true,reportPath,reports,replays,productionAuthorized=false}));

    async Task<int> Migrate(){var start=new ProcessStartInfo("dotnet"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add(Path.Combine(candidate,"migrations","Ofir.Migrations.dll"));start.Environment["OFIR_MIGRATION_CONNECTION"]=migration.ConnectionString;using var p=Process.Start(start)!;var a=p.StandardOutput.ReadToEndAsync();var b=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync();await Task.WhenAll(a,b);return p.ExitCode;}
    CapturedHost StartHost(string url,string environment,bool integration,string? pfx=null,string? password=null){
        var start=new ProcessStartInfo("dotnet"){WorkingDirectory=Path.Combine(candidate,"web"),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add(Path.Combine(candidate,"web","Ofir.Web.dll"));start.ArgumentList.Add("--urls");start.ArgumentList.Add(url);
        start.Environment["ASPNETCORE_ENVIRONMENT"]=environment;start.Environment["ConnectionStrings__Ofir"]=appString.ConnectionString;
        start.Environment["Integration__Enabled"]=integration.ToString();start.Environment["Integration__Issuer"]="https://ofir.local/issuer";start.Environment["Integration__Audience"]="ofir-production";start.Environment["Integration__DevelopmentPublicKeyPem"]=integration?rsa.ExportSubjectPublicKeyInfoPem():"";
        start.Environment["Operations__Enabled"]="true";start.Environment["Operations__Key"]=opsKey;start.Environment["Outbox__Enabled"]="true";start.Environment["Outbox__PollMilliseconds"]="100";
        start.Environment["DataProtection__KeysPath"]=Path.Combine(output,"data-protection");start.Environment["Logging__EventLog__LogLevel__Default"]="None";
        if(pfx is not null){start.Environment["Kestrel__Certificates__Default__Path"]=pfx;start.Environment["Kestrel__Certificates__Default__Password"]=password;}
        return new(Process.Start(start)!,opsKey,Path.Combine(output,"host-"+environment.ToLowerInvariant()+".log"));
    }
    async Task Request(HttpClient c,HttpMethod method,string path,string token,Guid? key,object? body,string kind,HttpStatusCode expected){
        using var request=new HttpRequestMessage(method,path);request.Headers.Authorization=new("Bearer",token);request.Headers.Add("X-Request-Id",correlation.ToString());
        if(key.HasValue)request.Headers.Add("Idempotency-Key",key.ToString());if(body is not null)request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
        var watch=Stopwatch.StartNew();using var response=await c.SendAsync(request);await response.Content.ReadAsByteArrayAsync();watch.Stop();
        Ensure(response.StatusCode==expected,$"Solicitação {kind} recusada: HTTP {(int)response.StatusCode}.");Ensure(response.Headers.GetValues("X-Request-Id").Single()==correlation.ToString(),"Correlação não preservada.");
        Interlocked.Increment(ref requests);measurements.Add((kind,watch.Elapsed.TotalMilliseconds));
    }
    async Task<HttpResponseMessage> Ops(HttpClient c,string path,HttpMethod method){using var req=new HttpRequestMessage(method,path);req.Headers.Add("X-Ofir-Operations-Key",opsKey);return await c.SendAsync(req);}
    async Task Stop(HttpClient c,Process p){using var drain=await Ops(c,"/ops/drain",HttpMethod.Post);Ensure(drain.IsSuccessStatusCode,"Drenagem recusada.");using var stopped=await Ops(c,"/ops/stop",HttpMethod.Post);Ensure(stopped.StatusCode==HttpStatusCode.Accepted,"Encerramento recusado.");using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));await p.WaitForExitAsync(timeout.Token);Ensure(p.ExitCode==0,"Encerramento não concluiu normalmente.");}
}finally{NpgsqlConnection.ClearAllPools();await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");}

static void Ensure(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
static int Port(){using var l=new TcpListener(IPAddress.Loopback,0);l.Start();return ((IPEndPoint)l.LocalEndpoint).Port;}
static double Percentile(IEnumerable<double> values,double percentile){var v=values.Order().ToArray();return v[Math.Max(0,(int)Math.Ceiling(v.Length*percentile)-1)];}
static async Task Ready(HttpClient client){for(var i=0;i<100;i++){try{using var response=await client.GetAsync("/health/ready");if(response.IsSuccessStatusCode)return;}catch(HttpRequestException){}await Task.Delay(100);}throw new InvalidOperationException("Host de qualificação não ficou pronto.");}
static string Token(RSA rsa,string subject){static string B(byte[] data)=>Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');var head=B(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));var payload=B(JsonSerializer.SerializeToUtf8Bytes(new{iss="https://ofir.local/issuer",aud="ofir-production",sub=subject,exp=DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds()}));var unsigned=head+"."+payload;return unsigned+"."+B(rsa.SignData(Encoding.UTF8.GetBytes(unsigned),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));}
sealed class CapturedHost(Process process,string secret,string logPath):IAsyncDisposable
{
    public Process Process{get;}=process;private readonly Task<string> stdout=process.StandardOutput.ReadToEndAsync(),stderr=process.StandardError.ReadToEndAsync();
    public async ValueTask DisposeAsync(){if(!Process.HasExited)Process.Kill(true);await Process.WaitForExitAsync();var logs=await stdout+await stderr;Process.Dispose();if(logs.Contains(secret,StringComparison.Ordinal))throw new InvalidOperationException("Log expôs chave operacional.");await File.WriteAllTextAsync(logPath,logs);}
}

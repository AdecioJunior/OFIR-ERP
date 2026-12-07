using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Migrations;
using Ofir.Producao;
using Ofir.Web.Assistant;

namespace Ofir.Tests;

[Collection("PostgreSQL local")]
public sealed class MaterialAssistantIntegrationTests
{
    [Fact]
    public async Task AssistantQueriesScopedDomainBalancesAndProtectsItsHttpHandler()
    {
        var adminText=Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")!;
        var guard=new NpgsqlConnectionStringBuilder(adminText);
        Assert.True(guard.Host=="127.0.0.1" && guard.Port==55432 && guard.Database=="postgres" && guard.Username=="ofir_admin");
        var database="ofir_test_"+Guid.NewGuid().ToString("N");
        await using var adminDb=new NpgsqlConnection(adminText);await adminDb.OpenAsync();
        await adminDb.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
        try
        {
            var migration=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!){Database=database,Pooling=false,Timeout=20};
            Assert.Equal(0,MigrationRunner.Upgrade(migration.ConnectionString));
            await using var owner=new NpgsqlConnection(migration.ConnectionString);await owner.OpenAsync();
            var app=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=database,Pooling=false,Timeout=20};
            var company=Guid.NewGuid();var branch=Guid.NewGuid();var other=Guid.NewGuid();var user=Guid.NewGuid();var readerId=Guid.NewGuid();
            var unit=Guid.NewGuid();var product=Guid.NewGuid();var raw=Guid.NewGuid();var depot=Guid.NewGuid();var address=Guid.NewGuid();var lot=Guid.NewGuid();
            var plan=Guid.NewGuid();var phase=Guid.NewGuid();var station=Guid.NewGuid();
            const string password="Assistant-synthetic-123!";
            var hash=new PasswordHasher<string>().HashPassword("ASSISTANT.ADMIN",password);
            await owner.ExecuteAsync("""
                INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'ASSIST.TEST','Empresa sintética');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz sintética','M');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Other,@Company,'F','Outra filial','F',@Branch);
                INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'ASSISTANT.ADMIN','Gestor sintético',@Hash),(@Reader,'ASSISTANT.READER','Leitor sintético',@Hash);
                INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
                    (@User,@Company,@Branch,ARRAY['estoque.consultar','producao.consultar','producao.gerir']),
                    (@Reader,@Company,@Branch,ARRAY['estoque.consultar','producao.consultar']);
                INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'UN','Unidade');
                INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'ABC','Produto sintético',@Unit),(@Raw,@Company,'MP','Material sintético',@Unit);
                INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome) VALUES(@Depot,@Company,@Branch,'D','Depósito sintético');
                INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome,padrao) VALUES(@Address,@Company,@Depot,'PADRAO','Padrão',true);
                INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(@Lot,@Company,@Raw,'SEM-LOTE','Padrão',true);
                INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual,saldo_reservado,saldo_bloqueado)
                    VALUES(@Company,@Branch,@Depot,@Raw,@Lot,@Address,25,4,1);
                INSERT INTO prod.fases(id,empresa_id,codigo,nome) VALUES(@Phase,@Company,'F1','Fase sintética');
                INSERT INTO prod.postos(id,empresa_id,estabelecimento_id,codigo,nome) VALUES(@Station,@Company,@Branch,'P1','Posto sintético');
                INSERT INTO prod.posto_fases(empresa_id,posto_id,fase_id) VALUES(@Company,@Station,@Phase);
                INSERT INTO prod.roteiros(id,empresa_id,estabelecimento_id,produto_id,unidade_produto_id,numero,descricao,situacao)
                    VALUES(@Plan,@Company,@Branch,@Product,@Unit,1,'Ficha sintética','L');
                INSERT INTO prod.roteiro_etapas(id,empresa_id,estabelecimento_id,roteiro_id,sequencia,fase_id,posto_id,responsavel_id)
                    VALUES(gen_random_uuid(),@Company,@Branch,@Plan,10,@Phase,@Station,@User);
                INSERT INTO prod.roteiro_insumos(empresa_id,roteiro_id,sequencia,produto_id,unidade_id,por_unidade) VALUES(@Company,@Plan,10,@Raw,@Unit,2.5);
                """,new {Company=company,Branch=branch,Other=other,User=user,Reader=readerId,Hash=hash,Unit=unit,Product=product,Raw=raw,Depot=depot,Address=address,Lot=lot,Plan=plan,Phase=phase,Station=station});
            await using var source=NpgsqlDataSource.Create(app.ConnectionString);
            var access=new AccessService(source);var transaction=new ApplicationTransaction(source);
            var data=new AssistantMaterials(access,new ProductionCatalogService(source,access,transaction),new ProductionOrderService(source,access,transaction,new ProductionStockService()));
            var actor=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,user.ToString()),new("ofir.session_version","1")],"test"));
            var context=new AssistantContext(actor,company,branch);
            Assert.Single(await data.FindAsync(context,"ABC",default));
            var review=await data.ReviewAsync(context,plan,10,default);
            Assert.Equal(25,review.Conferencia.Materials[0].Necessario);
            Assert.Equal(20,review.Conferencia.Materials[0].Saldo.Disponivel);
            Assert.Equal(5,review.Conferencia.Materials[0].Falta);
            await Assert.ThrowsAsync<AccessDeniedException>(()=>data.ReviewAsync(new(actor,company,other),plan,10,default));
            Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.ordens"));
            Assert.Equal(25,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque"));
            await CheckHttpAsync(owner,app.ConnectionString,company,branch,other,plan,raw,password);
        }
        finally { await adminDb.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)"); }
    }

    private static async Task CheckHttpAsync(NpgsqlConnection owner,string connection,Guid company,Guid branch,Guid other,Guid plan,Guid material,string password)
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !File.Exists(Path.Combine(root.FullName,"Ofir.sln")))root=root.Parent;
        Assert.NotNull(root);
        var web=TestWebArtifact.Resolve(root.FullName);
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var address=$"http://127.0.0.1:{port}";
        var start=new ProcessStartInfo("dotnet"){WorkingDirectory=web,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add(TestWebArtifact.AssemblyPath(web));start.ArgumentList.Add("--urls");start.ArgumentList.Add(address);
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ConnectionStrings__Ofir"]=connection;
        foreach(var name in new[]{"Integration","Outbox","Operations","Assistant"})start.Environment[name+"__Enabled"]="false";
        start.Environment["DataProtection__KeysPath"]=Path.Combine(root.FullName,".local","assistant-test-keys");
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        using var admin=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(20)};
        using var reader=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(20)};
        try
        {
            var ready=false;
            for(var i=0;i<100 && !process.HasExited;i++)
            { try{using var health=await admin.GetAsync("/health/ready");if(health.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){} await Task.Delay(200); }
            Assert.True(ready,"Host isolado do assistente não ficou pronto.");
            async Task Login(HttpClient client,string login)
            {
                var html=await client.GetStringAsync("/conta/entrar");
                var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
                using var response=await client.PostAsync("/conta/entrar",new FormUrlEncodedContent(new Dictionary<string,string>{["Login"]=login,["Password"]=password,["__RequestVerificationToken"]=token}));
                Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
            }
            await Login(admin,"ASSISTANT.ADMIN");await Login(reader,"ASSISTANT.READER");
            await MaterialAssistantHttpChecks.VerifyAsync(admin,reader,company,branch,other);
            var stockUrl=$"/estoque?empresaId={company}&estabelecimentoId={branch}";
            var prepareUrl=$"/compras/requisicoes?empresaId={company}&estabelecimentoId={branch}&acao=Nova&handler=FromAssistant";
            static string Field(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
            async Task<Dictionary<string,string>> Preparation(HttpClient client,string amount="10")=>new(){
                ["__RequestVerificationToken"]=Field(await client.GetStringAsync(stockUrl),"__RequestVerificationToken"),
                ["roteiroId"]=plan.ToString(),["quantidade"]=amount};
            using(var denied=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(await Preparation(admin))))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            using(var denied=await reader.PostAsync(prepareUrl,new FormUrlEncodedContent(await Preparation(reader))))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
            await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=permissoes||ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND usuario_id=(SELECT id FROM infra.usuarios WHERE login='ASSISTANT.ADMIN')",new{Company=company,Branch=branch});
            Assert.Contains("data-assistant-requisition",await admin.GetStringAsync(stockUrl));
            var fields=await Preparation(admin);
            using(var csrf=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(fields.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
            fields["Input.Items[0].ProdutoId"]=Guid.NewGuid().ToString();fields["Input.Items[0].Quantidade"]="99999";
            using(var prepared=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(fields)))
            {
                Assert.Equal(HttpStatusCode.OK,prepared.StatusCode);
                var html=await prepared.Content.ReadAsStringAsync();
                Assert.Equal("5",Field(html,"Input.Items[0].Quantidade"));
                Assert.Contains(material.ToString(),html);
                Assert.Contains("somente ao salvar",WebUtility.HtmlDecode(html));
                Assert.Contains("Salvar requisição",WebUtility.HtmlDecode(html));
            }
            using(var fractional=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(await Preparation(admin,"10.5"))))
            {
                Assert.Equal(HttpStatusCode.OK,fractional.StatusCode);
                Assert.Equal("6.25",Field(await fractional.Content.ReadAsStringAsync(),"Input.Items[0].Quantidade"));
            }
            using(var invalid=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(await Preparation(admin,"10,5"))))Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
            fields=await Preparation(admin);fields["roteiroId"]=Guid.NewGuid().ToString();
            using(var forged=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(fields)))Assert.Equal(HttpStatusCode.Forbidden,forged.StatusCode);
            using(var foreign=await admin.PostAsync(prepareUrl.Replace(branch.ToString(),other.ToString()),new FormUrlEncodedContent(await Preparation(admin))))Assert.Equal(HttpStatusCode.Forbidden,foreign.StatusCode);
            using(var sufficient=await admin.PostAsync(prepareUrl,new FormUrlEncodedContent(await Preparation(admin,"1"))))Assert.Equal(HttpStatusCode.Redirect,sufficient.StatusCode);
            Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.requisicoes"));
            Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.ordens"));
            Assert.Equal(25,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque"));
            var preview=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
            if(preview is not null)
            {
                Directory.CreateDirectory(preview);
                var html=await admin.GetStringAsync($"/estoque?empresaId={company}&estabelecimentoId={branch}");
                html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
                await File.WriteAllTextAsync(Path.Combine(preview,"assistant-stock.html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));
            }
        }
        finally
        {
            if(!process.HasExited){process.Kill(true);await process.WaitForExitAsync();}
            await output;await error;
        }
    }
}

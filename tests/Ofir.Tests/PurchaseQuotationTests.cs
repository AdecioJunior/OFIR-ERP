using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Migrations;

namespace Ofir.Tests;

[Collection("PostgreSQL local")]
public sealed class PurchaseQuotationTests
{
    [Fact]
    public async Task QuotationsPreserveRequisitionAndChooseOneProposalAtomically()
    {
        var adminString=Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")??throw new InvalidOperationException("Use scripts/Test-Local.ps1.");
        var settings=new NpgsqlConnectionStringBuilder(adminString);
        if(settings.Host!="127.0.0.1"||settings.Port!=55432||settings.Database!="postgres"||settings.Username!="ofir_admin")throw new InvalidOperationException("Use somente PostgreSQL local OFIR.");
        var database="ofir_test_"+Guid.NewGuid().ToString("N");
        await using var admin=new NpgsqlConnection(adminString);await admin.OpenAsync();await admin.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
        try{
            var migration=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!){Database=database,Pooling=false};
            Assert.Equal(0,MigrationRunner.Upgrade(migration.ConnectionString));Assert.Equal(0,MigrationRunner.Upgrade(migration.ConnectionString));
            await using var owner=new NpgsqlConnection(migration.ConnectionString);await owner.OpenAsync();await owner.ExecuteAsync("REVOKE CREATE ON SCHEMA public FROM PUBLIC");
            var app=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=database,Pooling=false};
            await using var source=NpgsqlDataSource.Create(app.ConnectionString);
            var company=Guid.NewGuid();var branch=Guid.NewGuid();var other=Guid.NewGuid();var user=Guid.NewGuid();var reader=Guid.NewGuid();var requester=Guid.NewGuid();var unit=Guid.NewGuid();var product=Guid.NewGuid();var supplier=Guid.NewGuid();var supplier2=Guid.NewGuid();
            const string password="Quotation-synthetic-123!";
            var hash=new PasswordHasher<string>().HashPassword("QUOTE.ADMIN",password);
            string[] permissions=["compras.consultar","compras.gerir","compras.requisicoes.consultar","compras.requisicoes.gerir"];
            await owner.ExecuteAsync("""
                INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'QUOTE','Empresa sintética de cotações');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz','M');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Other,@Company,'F','Filial','F',@Branch);
                INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'QUOTE.ADMIN','Comprador sintético',@Hash),(@Reader,'QUOTE.READ','Consulta sintética',@Hash),(@Requester,'QUOTE.REQUEST','Solicitante sintético',@Hash);
                INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
                    (@User,@Company,@Branch,@Permissions),(@User,@Company,@Other,@Permissions),
                    (@Reader,@Company,@Branch,ARRAY['compras.consultar','compras.requisicoes.consultar']),
                    (@Requester,@Company,@Branch,ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir']);
                INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'UN','Unidade');
                INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'COT.MP','Material sintético de cotação',@Unit);
                INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor) VALUES(@Supplier,@Company,'COT.A','Fornecedor A sintético',true),(@Supplier2,@Company,'COT.B','Fornecedor B sintético',true);
                """,new{Company=company,Branch=branch,Other=other,User=user,Reader=reader,Requester=requester,Unit=unit,Product=product,Supplier=supplier,Supplier2=supplier2,Hash=hash,Permissions=permissions});
            static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
            var actor=Actor(user);var access=new AccessService(source);var tx=new ApplicationTransaction(source);var orders=new PurchaseOrderService(source,access,tx,new StockReceiptService(source,access,tx));
            await QuotationServiceChecks.VerifyAsync(owner,source,orders,actor,Actor(requester),company,branch,other,product,supplier,supplier2);
            await QuotationHttpChecks.VerifyAsync(owner,app.ConnectionString,orders,actor,company,branch,other,product,supplier,supplier2,password);
        }finally{await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");}
    }
}

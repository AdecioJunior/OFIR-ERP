using System.Security.Claims;
using DbUp;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Migrations;

namespace Ofir.Tests;

[Collection("PostgreSQL local")]
public sealed class PurchaseApprovalTests
{
    [Fact]
    public async Task ApprovalFreezesCommercialDocumentAndCopyStartsNewDraft()
    {
        var adminString=Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")??throw new InvalidOperationException("Use scripts/Test-Local.ps1.");
        var config=new NpgsqlConnectionStringBuilder(adminString);
        if(config.Host!="127.0.0.1"||config.Port!=55432||config.Database!="postgres"||config.Username!="ofir_admin")throw new InvalidOperationException("Use somente PostgreSQL local OFIR.");
        var database="ofir_test_"+Guid.NewGuid().ToString("N");await using var admin=new NpgsqlConnection(adminString);await admin.OpenAsync();await admin.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
        try{
            var migration=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!){Database=database,Pooling=false};
            var initial=DeployChanges.To.PostgresqlDatabase(migration.ConnectionString).WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly,name=>!name.EndsWith("027_aprovacao_pedidos.sql",StringComparison.Ordinal)&&!name.EndsWith("028_identificacao_emitente.sql",StringComparison.Ordinal)).WithTransaction().Build().PerformUpgrade();Assert.True(initial.Successful,initial.Error?.Message);
            await using var owner=new NpgsqlConnection(migration.ConnectionString);await owner.OpenAsync();
            var company=Guid.NewGuid();var branch=Guid.NewGuid();var other=Guid.NewGuid();var manager=Guid.NewGuid();var approver=Guid.NewGuid();var reader=Guid.NewGuid();var unit=Guid.NewGuid();var product=Guid.NewGuid();var supplier=Guid.NewGuid();var depot=Guid.NewGuid();var legacy=Guid.NewGuid();
            const string password="Approval-synthetic-123!";var hash=new PasswordHasher<string>().HashPassword("APPROVAL.MANAGER",password);
            string[] manage=["compras.consultar","compras.gerir","compras.receber","estoque.consultar","estoque.movimentar"];
            await owner.ExecuteAsync("""
                REVOKE CREATE ON SCHEMA public FROM PUBLIC;
                INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'APPROVAL','Empresa sintética aprovação');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz','M');
                INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Other,@Company,'F','Filial','F',@Branch);
                INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@Manager,'APPROVAL.MANAGER','Comprador sintético',@Hash),(@Approver,'APPROVAL.APPROVER','Aprovador sintético',@Hash),(@Reader,'APPROVAL.READER','Consulta sintética',@Hash);
                INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@Manager,@Company,@Branch,@Manage),(@Manager,@Company,@Other,@Manage),(@Approver,@Company,@Branch,ARRAY['compras.consultar','compras.aprovar']),(@Approver,@Company,@Other,ARRAY['compras.consultar','compras.aprovar']),(@Reader,@Company,@Branch,ARRAY['compras.consultar']);
                INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'UN','Unidade');
                INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'AP.MP','Material original',@Unit);
                INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(gen_random_uuid(),@Company,@Product,'SEM-LOTE','Padrão',true);
                INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome) VALUES(@Depot,@Company,@Branch,'AP.D','Depósito sintético');
                INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome,padrao) VALUES(gen_random_uuid(),@Company,@Depot,'PADRAO','Padrão',true);
                INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor) VALUES(@Supplier,@Company,'AP.SUP','Fornecedor original',true);
                INSERT INTO compras.pedidos(id,empresa_id,estabelecimento_id,referencia,fornecedor_id,prevista) VALUES(@Legacy,@Company,@Branch,'ANTERIOR.027',@Supplier,'2100-01-01');
                INSERT INTO compras.pedido_itens(id,empresa_id,estabelecimento_id,pedido_id,sequencia,produto_id,unidade_id,quantidade,preco_unitario) VALUES(gen_random_uuid(),@Company,@Branch,@Legacy,1,@Product,@Unit,10,2);
                """,new{Company=company,Branch=branch,Other=other,Manager=manager,Approver=approver,Reader=reader,Hash=hash,Manage=manage,Unit=unit,Product=product,Supplier=supplier,Depot=depot,Legacy=legacy});
            Assert.Equal(0,MigrationRunner.Upgrade(migration.ConnectionString));Assert.Equal(0,MigrationRunner.Upgrade(migration.ConnectionString));
            Assert.Equal(manage,await owner.QuerySingleAsync<string[]>("SELECT permissoes FROM infra.acessos WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=manager,Branch=branch}));
            var app=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=database,Pooling=false};await using var source=NpgsqlDataSource.Create(app.ConnectionString);
            static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
            var access=new AccessService(source);var tx=new ApplicationTransaction(source);var orders=new PurchaseOrderService(source,access,tx,new StockReceiptService(source,access,tx));
            await PurchaseApprovalChecks.VerifyAsync(owner,source,orders,Actor(manager),Actor(approver),Actor(reader),company,branch,other,product,supplier,depot,legacy);
            await PurchaseApprovalHttpChecks.VerifyAsync(owner,app.ConnectionString,orders,Actor(manager),company,branch,other,product,supplier,password);
        }finally{await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");}
    }
}

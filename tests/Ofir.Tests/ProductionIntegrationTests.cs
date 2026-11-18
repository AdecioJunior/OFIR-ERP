using Dapper;
using Npgsql;
using Ofir.Migrations;
using Ofir.Infrastructure;

namespace Ofir.Tests;
[CollectionDefinition("PostgreSQL local",DisableParallelization=true)]
public sealed class LocalPostgresCollection;

[Collection("PostgreSQL local")]
public sealed class ProductionIntegrationTests
{
    [Fact]
    public async Task InternalProductionPreservesSequenceStockGenealogyAndAtomicReversal()
    {
        var adminString=Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")??throw new InvalidOperationException("Execute scripts/Test-Local.ps1 para usar PostgreSQL OFIR real.");
        var guard=new NpgsqlConnectionStringBuilder(adminString);
        if(guard.Host!="127.0.0.1" || guard.Port!=55432 || guard.Username!="ofir_admin" || guard.Database!="postgres")throw new InvalidOperationException("Teste restrito à instância local exclusiva do OFIR.");
        var database="ofir_test_"+Guid.NewGuid().ToString("N");await using var admin=new NpgsqlConnection(adminString);await admin.OpenAsync();await admin.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
        try{
            var migrationConnection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!){Database=database,Pooling=false};
            Assert.Equal(0,MigrationRunner.Upgrade(migrationConnection.ConnectionString));await using var owner=new NpgsqlConnection(migrationConnection.ConnectionString);await owner.OpenAsync();
            var appConnection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!){Database=database,Pooling=false};await using var source=NpgsqlDataSource.Create(appConnection.ConnectionString);
            await ProductionChecks.VerifyAsync(owner,source);
            Assert.True((await RecoveryReconciliation.ReadAsync(owner,null)).Consistent);
            foreach(var field in new[]{"saldo_atual","saldo_reservado","saldo_bloqueado"}){
                await using var corruption=await owner.BeginTransactionAsync();
                // Identifiers are a closed test-only list; mutate a disposable row and always roll back.
                await owner.ExecuteAsync($"UPDATE est.saldos_estoque SET {field}={field}+1 WHERE ctid=(SELECT ctid FROM est.saldos_estoque WHERE saldo_atual-saldo_reservado-saldo_bloqueado>1 LIMIT 1)",transaction:corruption);
                Assert.False((await RecoveryReconciliation.ReadAsync(owner,corruption)).Consistent);await corruption.RollbackAsync();
            }
            Assert.True((await RecoveryReconciliation.ReadAsync(owner,null)).Consistent);
        }finally{await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");}
    }
}

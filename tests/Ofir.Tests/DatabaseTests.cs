using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Migrations;

namespace Ofir.Tests;

public class DatabaseTests
{
    [Fact]
    public async Task FreshDatabaseMigratesOnceAndRuntimeCannotCreateObjects()
    {
        var adminString = Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION")
            ?? throw new InvalidOperationException("Execute scripts/Test-Local.ps1 para configurar PostgreSQL real.");
        var adminBuilder = new NpgsqlConnectionStringBuilder(adminString);
        if (adminBuilder.Database != "postgres" || adminBuilder.Username != "ofir_admin" ||
            adminBuilder.Host != "127.0.0.1" || adminBuilder.Port != 55432)
            throw new InvalidOperationException("Teste restrito à instância local exclusiva do OFIR.");
        var database = "ofir_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(adminString);
        await admin.OpenAsync();
        await admin.ExecuteAsync($"CREATE DATABASE {database} OWNER ofir_migrator");
        try
        {
            var migrationBuilder = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable("OFIR_TEST_MIGRATION_CONNECTION")!) { Database = database, Pooling = false };
            Assert.Equal(0, MigrationRunner.Upgrade(migrationBuilder.ConnectionString));
            Assert.Equal(0, MigrationRunner.Upgrade(migrationBuilder.ConnectionString));
            await using var migration = new NpgsqlConnection(migrationBuilder.ConnectionString);
            await migration.OpenAsync();
            Assert.Equal(1, await migration.QuerySingleAsync<int>("SELECT count(*)::int FROM public.schemaversions"));
            Assert.Equal(6, await migration.QuerySingleAsync<int>(
                "SELECT count(*)::int FROM information_schema.schemata WHERE schema_name IN ('infra','prod','est','qual','compras','fin')"));
            // O banco de teste é novo: o dono revoga os privilégios públicos antes de usar a conta runtime.
            await migration.ExecuteAsync("REVOKE CREATE ON SCHEMA public FROM PUBLIC");
            var appBuilder = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable("ConnectionStrings__Ofir")!) { Database = database, Pooling = false };
            await using var dataSource = NpgsqlDataSource.Create(appBuilder.ConnectionString);
            Assert.True(await new DatabaseProbe(dataSource).IsReadyAsync(CancellationToken.None));
            await using var app = await dataSource.OpenConnectionAsync();
            var exception = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync("CREATE TABLE est.prohibited (id integer)"));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
            var journalError = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync("DELETE FROM public.schemaversions"));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, journalError.SqlState);
        }
        finally
        {
            // Nome criado internamente, limitado a um banco de teste desta execução.
            await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");
        }
    }
}

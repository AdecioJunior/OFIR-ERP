using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Migrations;

namespace Ofir.Tests;

[Collection("PostgreSQL local")]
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
            await TransferMigrationChecks.VerifyAsync(migrationBuilder.ConnectionString);
            Assert.Equal(0, MigrationRunner.Upgrade(migrationBuilder.ConnectionString));
            Assert.Equal(0, MigrationRunner.Upgrade(migrationBuilder.ConnectionString));
            await using var migration = new NpgsqlConnection(migrationBuilder.ConnectionString);
            await migration.OpenAsync();
            Assert.Equal(28, await migration.QuerySingleAsync<int>("SELECT count(*)::int FROM public.schemaversions"));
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
            var companyInsert=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync("INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Id,'NOVA-EMPRESA','Inclusão não permitida')",new {Id=Guid.NewGuid()}));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,companyInsert.SqlState);
            await VerifyAccessAsync(migration, dataSource);
            await CatalogChecks.VerifyAsync(migration, dataSource);
            await PrivacyPolicyChecks.VerifyAsync(migration,dataSource);
            await LookupChecks.VerifyAsync(migration,dataSource);
            await ProductTypeChecks.VerifyAsync(migration,dataSource);
            await StockMovementChecks.VerifyAsync(migration,dataSource);
            await StockReservationChecks.VerifyAsync(migration,dataSource);
            await StockTransferChecks.VerifyAsync(migration,dataSource);
            await StockLotChecks.VerifyAsync(migration,dataSource);
            await PartnerChecks.VerifyAsync(migration,dataSource);
            await UserAdministrationChecks.VerifyAsync(migration, dataSource, appBuilder.ConnectionString);
            await BranchAccessChecks.VerifyAsync(migration,dataSource);
        }
        finally
        {
            // Nome criado internamente, limitado a um banco de teste desta execução.
            await admin.ExecuteAsync($"DROP DATABASE {database} WITH (FORCE)");
        }
    }

    private static async Task VerifyAccessAsync(NpgsqlConnection owner, NpgsqlDataSource source)
    {
        var companyA = Guid.NewGuid(); var companyB = Guid.NewGuid();
        var matrixA = Guid.NewGuid(); var matrixB = Guid.NewGuid(); var branchA = Guid.NewGuid();
        var user = Guid.NewGuid();
        const string password = "Only-for-disposable-tests-234!";
        var hash = new Microsoft.AspNetCore.Identity.PasswordHasher<string>().HashPassword("TEST", password);
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@CompanyA,'A','Empresa A'),(@CompanyB,'B','Empresa B');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES
                (@MatrixA,@CompanyA,'M','Matriz A','M'),(@MatrixB,@CompanyB,'M','Matriz B','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id)
                VALUES(@BranchA,@CompanyA,'F','Filial A','F',@MatrixA);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'TEST','Usuário teste',@Hash);
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES(@User,@CompanyA,@MatrixA,ARRAY['cadastros.consultar']);
            """, new { CompanyA=companyA, CompanyB=companyB, MatrixA=matrixA, MatrixB=matrixB, BranchA=branchA, User=user, Hash=hash });
        var service = new AccessService(source);
        var actor = await service.LoginAsync("test", password, CancellationToken.None);
        Assert.NotNull(actor);
        var scopes = await service.ListScopesAsync(actor, CancellationToken.None);
        Assert.Single(scopes);
        Assert.Equal(matrixA, scopes[0].EstabelecimentoId);
        await service.RequireAsync(actor, companyA, matrixA, "cadastros.consultar", CancellationToken.None);
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.RequireAsync(actor, companyB, matrixB, "cadastros.consultar", CancellationToken.None));
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.RequireAsync(actor, companyA, branchA, "cadastros.consultar", CancellationToken.None));
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.RequireAsync(actor, companyA, matrixA, "organizacao.gerir", CancellationToken.None));
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.ListScopesAsync(new System.Security.Claims.ClaimsPrincipal(), CancellationToken.None));

        // A FK rejeita filial ligada à matriz de outra empresa.
        var wrongParent = await Assert.ThrowsAsync<PostgresException>(() => owner.ExecuteAsync("""
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id)
            VALUES(@Id,@CompanyA,'INVALID','Inválida','F',@MatrixB)
            """, new { Id=Guid.NewGuid(), CompanyA=companyA, MatrixB=matrixB }));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, wrongParent.SqlState);
        var duplicateMatrix = await Assert.ThrowsAsync<PostgresException>(() => owner.ExecuteAsync("""
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo)
            VALUES(@Id,@CompanyA,'M2','Segunda matriz','M')
            """, new { Id=Guid.NewGuid(), CompanyA=companyA }));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateMatrix.SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => owner.ExecuteAsync("""
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id)
            VALUES(@Id,@CompanyA,'F2','Filial de filial','F',@BranchA)
            """, new { Id=Guid.NewGuid(), CompanyA=companyA, BranchA=branchA }));

        for (var i=0; i<5; i++) Assert.Null(await service.LoginAsync("test", "wrong-password", CancellationToken.None));
        Assert.Null(await service.LoginAsync("test", password, CancellationToken.None));
        await owner.ExecuteAsync("UPDATE infra.usuarios SET ativo=false WHERE id=@Id", new { Id=user });
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.RequireAsync(actor, companyA, matrixA, "cadastros.consultar", CancellationToken.None));
        Assert.Empty(await service.ListScopesAsync(actor, CancellationToken.None));
    }
}

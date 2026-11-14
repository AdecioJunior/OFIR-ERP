using DbUp;
using Npgsql;

namespace Ofir.Migrations;

public static class MigrationRunner
{
    public static int Upgrade(string connectionString)
    {
        // Mantém exclusão mútua também entre processos distintos do runner.
        using var guard = new NpgsqlConnection(connectionString);
        guard.Open();
        using var acquire = new NpgsqlCommand("SELECT pg_try_advisory_lock(736402101)", guard);
        if (acquire.ExecuteScalar() is not true)
            throw new InvalidOperationException("Já existe uma execução de migrations neste banco.");
        try
        {
            var result = DeployChanges.To.PostgresqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly)
                .WithTransaction()
                .LogToConsole()
                .Build().PerformUpgrade();
            if (!result.Successful)
                throw new InvalidOperationException("Falha na aplicação das migrations.", result.Error);
            return 0;
        }
        finally
        {
            using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(736402101)", guard);
            release.ExecuteScalar();
        }
    }
}

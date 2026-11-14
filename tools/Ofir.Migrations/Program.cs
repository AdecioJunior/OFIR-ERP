using Ofir.Migrations;

var connectionString = Environment.GetEnvironmentVariable("OFIR_MIGRATION_CONNECTION")
    ?? throw new InvalidOperationException("Configure OFIR_MIGRATION_CONNECTION.");
if (args.Contains("--bootstrap-local"))
{
    await LocalBootstrap.RunAsync(connectionString);
    return 0;
}
return MigrationRunner.Upgrade(connectionString);

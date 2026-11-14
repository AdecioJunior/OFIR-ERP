using Ofir.Migrations;

var connectionString = Environment.GetEnvironmentVariable("OFIR_MIGRATION_CONNECTION")
    ?? throw new InvalidOperationException("Configure OFIR_MIGRATION_CONNECTION.");
return MigrationRunner.Upgrade(connectionString);

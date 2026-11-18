using Ofir.Migrations;
using System.Security.Cryptography;
using System.Text.Json;

if(args.Contains("--manifest")){
    var assembly=typeof(MigrationRunner).Assembly;
    var rows=assembly.GetManifestResourceNames().Where(n=>n.EndsWith(".sql",StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(name=>{
        using var stream=assembly.GetManifestResourceStream(name)!;return new{name,sha256=Convert.ToHexStringLower(SHA256.HashData(stream))};
    });Console.WriteLine(JsonSerializer.Serialize(rows));return 0;
}

var connectionString = Environment.GetEnvironmentVariable("OFIR_MIGRATION_CONNECTION")
    ?? throw new InvalidOperationException("Configure OFIR_MIGRATION_CONNECTION.");
if (args.Contains("--bootstrap-local"))
{
    await LocalBootstrap.RunAsync(connectionString);
    return 0;
}
return MigrationRunner.Upgrade(connectionString);

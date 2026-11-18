using System.Data;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

// Ensaio local: nunca restaura sobre um banco existente nem libera tráfego.
var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("OFIR_TEST_ADMIN_CONNECTION"));
if (connection.Host != "127.0.0.1" || connection.Port != 55432 || connection.Database != "postgres" || connection.Username != "ofir_admin")
    throw new InvalidOperationException("Use somente a instância local exclusiva do OFIR.");
if (args.Length != 2 || !Directory.Exists(args[0]) || !Directory.Exists(args[1]))
    throw new InvalidOperationException("Informe o diretório dos executáveis PostgreSQL e um diretório privado para a cópia.");
var identifier = Guid.NewGuid().ToString("N");
var restoreName = "ofir_restore_" + identifier;
var dump = Path.GetFullPath(Path.Combine(args[1], "ofir_dev_" + identifier + ".dump"));
var reportPath = Path.ChangeExtension(dump, ".json");
var capturedAt = DateTimeOffset.UtcNow;
var total = Stopwatch.StartNew();
await using var admin = new NpgsqlConnection(connection.ConnectionString);
await admin.OpenAsync();
connection.Database = "ofir_dev";
await using var source = new NpgsqlConnection(connection.ConnectionString);
await source.OpenAsync();
var created = false;
try
{
    Dictionary<string, TableEvidence> expected;
    RecoveryReconciliation expectedReconciliation;
    var backupTimer = Stopwatch.StartNew();
    await using (var snapshot = await source.BeginTransactionAsync(IsolationLevel.RepeatableRead))
    {
        await source.ExecuteAsync("SET TRANSACTION READ ONLY", transaction: snapshot);
        var snapshotId = await source.QuerySingleAsync<string>("SELECT pg_export_snapshot()", transaction: snapshot);
        expected = await Evidence(source, snapshot);
        expectedReconciliation=await RecoveryReconciliation.ReadAsync(source,snapshot);
        if(!expectedReconciliation.Consistent)throw new InvalidOperationException("O snapshot tem divergências de estoque/reserva/qualidade; requer revisão, sem ajuste automático.");
        await Native("pg_dump", ["--format=custom", "--no-owner", "--snapshot=" + snapshotId, "--file=" + dump, "--dbname=ofir_dev"]);
        await snapshot.CommitAsync();
    }
    backupTimer.Stop();
    await admin.ExecuteAsync($"CREATE DATABASE {Quote(restoreName)} OWNER ofir_migrator");
    created = true;
    var recoveryTimer = Stopwatch.StartNew();
    await Native("pg_restore", ["--exit-on-error", "--single-transaction", "--no-owner", "--role=ofir_migrator", "--dbname=" + restoreName, dump]);
    connection.Database = restoreName;
    await using (var restored = new NpgsqlConnection(connection.ConnectionString))
    {
        await restored.OpenAsync();
        var actual = await Evidence(restored, null);
        var reconciliation=await RecoveryReconciliation.ReadAsync(restored,null);
        if(!reconciliation.Consistent||reconciliation!=expectedReconciliation)throw new InvalidOperationException("Reconciliação da restauração divergente.");
        if (expected.Count != actual.Count || expected.Any(pair => !actual.TryGetValue(pair.Key, out var value) || value != pair.Value))
            throw new InvalidOperationException("Restauração divergiu das contagens ou assinaturas do snapshot.");
    }
    recoveryTimer.Stop();
    await using var dumpStream = File.OpenRead(dump);
    var dumpHash = Convert.ToHexString(await SHA256.HashDataAsync(dumpStream)).ToLowerInvariant();
    var report = new
    {
        version = 2, source = "ofir_dev", capturedAt, verifiedAt = DateTimeOffset.UtcNow,reconciliation=expectedReconciliation,
        backupSeconds = backupTimer.Elapsed.TotalSeconds, restoreAndVerifySeconds = recoveryTimer.Elapsed.TotalSeconds,
        totalSeconds = total.Elapsed.TotalSeconds, tableCount = expected.Count, rowCount = expected.Values.Sum(x => x.Rows),
        dumpSha256 = dumpHash,
        tables = expected, verified = true, pilotReleased = false,
        rpoTarget = "A definir após medir a recuperação", rtoTarget = "A validar com a operação",
        scope = "Ensaio local isolado; não inclui provisionamento de servidor, chaves, aplicação ou reaplicação de destinações."
    };
    await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine(JsonSerializer.Serialize(new { verified = true, reportPath, report.tableCount, report.rowCount, report.restoreAndVerifySeconds }));
}
finally
{
    if (created)
    {
        NpgsqlConnection.ClearAllPools();
        if (restoreName != "ofir_restore_" + identifier || identifier.Length != 32) throw new InvalidOperationException("Nome de destino inválido.");
        await admin.ExecuteAsync($"DROP DATABASE {Quote(restoreName)} WITH (FORCE)");
    }
}

async Task Native(string command, string[] arguments)
{
    var executable = Path.Combine(args[0], command + (OperatingSystem.IsWindows() ? ".exe" : ""));
    var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    start.Environment["PGHOST"] = "127.0.0.1"; start.Environment["PGPORT"] = "55432";
    start.Environment["PGUSER"] = "ofir_admin"; start.Environment["PGPASSWORD"] = connection.Password;
    start.Environment["PGCONNECT_TIMEOUT"] = "5";
    using var process = Process.Start(start) ?? throw new InvalidOperationException("Não foi possível iniciar ferramenta PostgreSQL.");
    var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
    try { await process.WaitForExitAsync(timeout.Token); }
    catch { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); throw; }
    await Task.WhenAll(output, error);
    if (process.ExitCode != 0) throw new InvalidOperationException($"Ferramenta {command} falhou, código {process.ExitCode}. Conteúdo omitido para proteger os dados.");
}

static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
static async Task<Dictionary<string, TableEvidence>> Evidence(NpgsqlConnection database, NpgsqlTransaction? transaction)
{
    var tables = await database.QueryAsync<(string Schema, string Table)>("""
        SELECT schemaname, tablename FROM pg_tables
        WHERE schemaname IN ('infra','prod','est','qual','compras','fin','public')
        ORDER BY schemaname, tablename
        """, transaction: transaction);
    var evidence = new Dictionary<string, TableEvidence>();
    foreach (var (schema, table) in tables)
    {
        var sql = $"SELECT to_jsonb(t)::text FROM {Quote(schema)}.{Quote(table)} t ORDER BY to_jsonb(t)::text COLLATE \"C\"";
        await using var command = new NpgsqlCommand(sql, database, transaction) { CommandTimeout = 120 };
        await using var reader = await command.ExecuteReaderAsync();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long rows = 0;
        while (await reader.ReadAsync())
        {
            hash.AppendData(Encoding.UTF8.GetBytes(reader.GetString(0)));
            hash.AppendData(new byte[] { 10 }); rows++;
        }
        evidence.Add(schema + "." + table, new(rows, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
    }
    return evidence;
}
sealed record TableEvidence(long Rows, string Sha256);

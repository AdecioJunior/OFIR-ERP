using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Npgsql;

namespace Ofir.Web.Operations;

public sealed class OfirJsonFormatter() : ConsoleFormatter("ofir-json")
{
    private static readonly IReadOnlyDictionary<string, string> Allowed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["request_id"] = "request_id", ["Correlation"] = "request_id", ["Operation"] = "operation",
        ["Company"] = "company_id", ["Branch"] = "branch_id", ["SqlState"] = "sql_state",
        ["ErrorType"] = "error_type", ["status"] = "status", ["route"] = "route", ["duration_ms"] = "duration_ms"
    };

    public override void Write<TState>(in LogEntry<TState> entry, IExternalScopeProvider? scopes, TextWriter output)
    {
        var context = new Dictionary<string, object?>();
        static void Capture(object? value, Dictionary<string, object?> destination)
        {
            if (value is not IEnumerable<KeyValuePair<string, object?>> values) return;
            foreach (var pair in values)
                if (Allowed.TryGetValue(pair.Key, out var name) && pair.Value is null or string or Guid or int or long or double or bool)
                    destination[name] = pair.Value;
        }
        scopes?.ForEachScope((scope, destination) => Capture(scope, destination), context);
        Capture(entry.State, context);
        var template = (entry.State as IEnumerable<KeyValuePair<string, object?>>)?
            .FirstOrDefault(p => p.Key == "{OriginalFormat}").Value as string;

        if (entry.Exception is { } error)
        {
            context["exception_type"] = error.GetType().Name;
            if (error is PostgresException postgres) context["sql_state"] = postgres.SqlState;
            context["stack_trace"] = error.StackTrace;
        }

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("timestamp", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("level", entry.LogLevel.ToString().ToLowerInvariant());
            writer.WriteString("service", "ofir-web");
            writer.WriteString("request_id", context.GetValueOrDefault("request_id")?.ToString());
            // O template estático e os campos permitidos substituem a serialização de payloads arbitrários.
            writer.WriteString("message", template ?? entry.Formatter(entry.State, null));
            writer.WriteString("category", entry.Category);
            writer.WritePropertyName("context");
            JsonSerializer.Serialize(writer, context);
            writer.WriteEndObject();
        }
        output.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }
}

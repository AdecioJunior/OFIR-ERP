using System.Diagnostics.Metrics;

namespace Ofir.Infrastructure;

public static class OfirMetrics
{
    public const string MeterName = "Ofir.Application";
    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> Operations = Meter.CreateCounter<long>("ofir.operations", "operations");
    private static readonly Histogram<double> OperationDuration = Meter.CreateHistogram<double>("ofir.operation.duration", "ms");
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>("ofir.http.requests", "requests");
    private static readonly Histogram<double> RequestDuration = Meter.CreateHistogram<double>("ofir.http.duration", "ms");

    public static void RecordOperation(string operation, bool success, TimeSpan duration)
    {
        var tags = new KeyValuePair<string, object?>[] { new("operation", operation), new("outcome", success ? "success" : "failure") };
        Operations.Add(1, tags);
        OperationDuration.Record(duration.TotalMilliseconds, tags);
    }

    public static void RecordRequest(string route, int status, TimeSpan duration)
    {
        var tags = new KeyValuePair<string, object?>[] { new("route", route), new("status_class", status / 100) };
        Requests.Add(1, tags);
        RequestDuration.Record(duration.TotalMilliseconds, tags);
    }
}

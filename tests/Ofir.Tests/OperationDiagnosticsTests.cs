using System.Diagnostics.Metrics;
using Ofir.Infrastructure;

namespace Ofir.Tests;

public sealed class OperationDiagnosticsTests
{
    [Fact]
    public async Task CorrelationRestoresNestedScopeAndDoesNotLeakBetweenTasks()
    {
        Assert.Null(OperationCorrelation.Current);
        var parent = Guid.NewGuid();
        using (OperationCorrelation.Begin(parent))
        {
            var child = Guid.NewGuid();
            await Task.Run(() => { using var scope = OperationCorrelation.Begin(child); Assert.Equal(child,OperationCorrelation.Current); });
            Assert.Equal(parent,OperationCorrelation.Current);
        }
        Assert.Null(OperationCorrelation.Current);
    }

    [Fact]
    public void MetricsRecordOutcomesWithoutPersonalOrRequestIdentifiers()
    {
        var measurements = new List<KeyValuePair<string,object?>[]>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) => { if(instrument.Meter.Name == "Ofir.Application") current.EnableMeasurementEvents(instrument); };
        listener.SetMeasurementEventCallback<long>((_,_,tags,_) => measurements.Add(tags.ToArray()));
        listener.Start();
        OfirMetrics.RecordOperation("test.operation",false,TimeSpan.FromMilliseconds(2));
        Assert.Contains(measurements,tags => tags.Any(pair => pair.Key == "outcome" && Equals(pair.Value,"failure")));
        Assert.All(measurements,tags => Assert.All(tags,pair => Assert.Contains(pair.Key,new[]{"operation","outcome"})));
    }
}

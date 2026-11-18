using Ofir.Infrastructure;
namespace Ofir.Tests;
public sealed class OperationalTests
{
    [Fact]
    public void DrainStopsNewCasesAndPreservesInFlightAdmission()
    {
        var state=new ApplicationAvailability();var first=state.Enter();Assert.Equal(1,state.ActiveOperations);
        state.BeginDrain();Assert.True(state.IsDraining);Assert.Throws<ApplicationDrainingException>(()=>state.Enter());Assert.Equal(1,state.ActiveOperations);
        first.Dispose();first.Dispose();Assert.Equal(0,state.ActiveOperations);
    }
    [Fact]
    public void MetricsExposeOnlyAllowedDimensionsAndBoundStorage()
    {
        using var metrics=new OperationalMetrics();OfirMetrics.RecordRequest("/api/example/{id}",200,TimeSpan.FromMilliseconds(12));
        var snapshot=metrics.Snapshot();Assert.Contains(snapshot,r=>r.Name=="ofir.http.duration"&&r.Dimension=="/api/example/{id}"&&r.Result=="2"&&r.Count>0&&r.Sum>=12);
        OfirMetrics.RecordRequest("secret=value",500,TimeSpan.FromMilliseconds(1));Assert.DoesNotContain(metrics.Snapshot(),r=>r.Dimension.Contains("secret",StringComparison.Ordinal));
        using var meter=new System.Diagnostics.Metrics.Meter("Npgsql");var executing=meter.CreateUpDownCounter<long>("db.client.operation.npgsql.executing");
        var pool=new KeyValuePair<string,object?>("db.client.connection.pool.name","Ofir");executing.Add(1,pool);executing.Add(-1,pool);
        Assert.Equal(0,metrics.Snapshot().Single(r=>r.Name=="db.client.operation.npgsql.executing").Value);
        for(var i=0;i<600;i++)OfirMetrics.RecordRequest("route-"+i,200,TimeSpan.Zero);
        Assert.True(metrics.Snapshot().Count<=512);Assert.True(metrics.Dropped>0);
    }
}

using System.Diagnostics.Metrics;
namespace Ofir.Infrastructure;

public sealed record MetricReading(string Name,string Dimension,string Result,double Value,long Count,double Sum,double[] Bounds,long[] Buckets);
public sealed class OperationalMetrics:IDisposable
{
    private static readonly HashSet<string> Names=["ofir.operations","ofir.operation.duration","ofir.http.requests","ofir.http.duration",
        "db.client.connection.count","db.client.connection.max","db.client.operation.duration","db.client.operation.npgsql.executing"];
    private readonly MeterListener listener=new();private readonly object sync=new();private readonly Dictionary<string,Reading> readings=[];
    public long Dropped{get;private set;}
    public OperationalMetrics()
    {
        listener.InstrumentPublished=(instrument,l)=>{if(instrument.Meter.Name is OfirMetrics.MeterName or "Npgsql" && Names.Contains(instrument.Name))l.EnableMeasurementEvents(instrument);};
        listener.SetMeasurementEventCallback<long>((i,v,t,_)=>Record(i,v,t));
        listener.SetMeasurementEventCallback<int>((i,v,t,_)=>Record(i,v,t));
        listener.SetMeasurementEventCallback<double>((i,v,t,_)=>Record(i,v,t));listener.Start();
    }
    private static string Label(object? value)
    {
        var text=value?.ToString()??"";return text.Length<=160&&text.All(c=>char.IsAsciiLetterOrDigit(c)||"./_{}:-".Contains(c))?text:"other";
    }
    private void Record(Instrument instrument,double value,ReadOnlySpan<KeyValuePair<string,object?>> tags)
    {
        if(!double.IsFinite(value))return;
        var dimension="";var result="";var pool="";
        foreach(var tag in tags){if(tag.Key is "operation" or "route" or "state" or "db.client.connection.state")dimension=Label(tag.Value);else if(tag.Key is "outcome" or "status_class")result=Label(tag.Value);else if(tag.Key=="db.client.connection.pool.name")pool=tag.Value?.ToString()??"";}
        if(instrument.Meter.Name=="Npgsql"&&pool!="Ofir")return;
        var name=instrument.Name;var key=name+"|"+dimension+"|"+result;
        lock(sync)
        {
            if(!readings.TryGetValue(key,out var row)){
                if(readings.Count>=512){Dropped++;return;}
                row=new(name,dimension,result,name.EndsWith("duration",StringComparison.Ordinal)?(instrument.Unit=="s"?[.001,.005,.01,.025,.05,.1,.25,.5,1,2,5,10]:[1,5,10,25,50,100,250,500,1000,2000,5000,10000]):[]);readings.Add(key,row);
            }
            if(instrument.GetType().Name.StartsWith("Observable",StringComparison.Ordinal))row.Value=value;
            else if(row.Bounds.Length>0){row.Count++;row.Sum+=value;for(var b=0;b<row.Bounds.Length;b++)if(value<=row.Bounds[b])row.Buckets[b]++;}
            else row.Value+=value;
        }
    }
    public IReadOnlyList<MetricReading> Snapshot()
    {
        listener.RecordObservableInstruments();lock(sync)return readings.Values.OrderBy(r=>r.Name).ThenBy(r=>r.Dimension).ThenBy(r=>r.Result)
            .Select(r=>new MetricReading(r.Name,r.Dimension,r.Result,r.Value,r.Count,r.Sum,(double[])r.Bounds.Clone(),(long[])r.Buckets.Clone())).ToArray();
    }
    public void Dispose()=>listener.Dispose();
    private sealed class Reading(string name,string dimension,string result,double[] bounds)
    {
        public string Name{get;}=name;public string Dimension{get;}=dimension;public string Result{get;}=result;
        public double Value{get;set;}public long Count{get;set;}public double Sum{get;set;}public double[] Bounds{get;}=bounds;public long[] Buckets{get;}=new long[bounds.Length];
    }
}

namespace Ofir.Infrastructure;

public sealed class ApplicationDrainingException:Exception;

// Shared by HTTP and application cases, including existing Interactive Server circuits.
public sealed class ApplicationAvailability
{
    private readonly object sync=new();private bool draining;private int active;
    public bool IsDraining{get{lock(sync)return draining;}}
    public int ActiveOperations{get{lock(sync)return active;}}
    public void BeginDrain(){lock(sync)draining=true;}
    public IDisposable Enter()
    {
        lock(sync){if(draining)throw new ApplicationDrainingException();active++;return new Admission(this);}
    }
    private sealed class Admission(ApplicationAvailability owner):IDisposable
    {
        private int disposed;
        public void Dispose(){if(Interlocked.Exchange(ref disposed,1)==0)lock(owner.sync)owner.active--;}
    }
}

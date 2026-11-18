namespace Ofir.Infrastructure;

public static class OperationCorrelation
{
    private static readonly AsyncLocal<Guid?> Slot = new();
    public static Guid? Current => Slot.Value;

    public static IDisposable Begin(Guid id) => new Scope(id);

    private sealed class Scope : IDisposable
    {
        private readonly Guid? previous = Slot.Value;
        private bool disposed;

        public Scope(Guid id) => Slot.Value = id;

        public void Dispose()
        {
            if (disposed) return;
            Slot.Value = previous;
            disposed = true;
        }
    }
}

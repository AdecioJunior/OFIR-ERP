using Microsoft.AspNetCore.Components.Server.Circuits;
namespace Ofir.Web.Operations;

public sealed class CircuitMetrics:CircuitHandler
{
    private long open,connections;public long Open=>Interlocked.Read(ref open);public long Connections=>Interlocked.Read(ref connections);
    public override Task OnCircuitOpenedAsync(Circuit circuit,CancellationToken cancellationToken){Interlocked.Increment(ref open);return Task.CompletedTask;}
    public override Task OnCircuitClosedAsync(Circuit circuit,CancellationToken cancellationToken){Interlocked.Decrement(ref open);return Task.CompletedTask;}
    public override Task OnConnectionUpAsync(Circuit circuit,CancellationToken cancellationToken){Interlocked.Increment(ref connections);return Task.CompletedTask;}
    public override Task OnConnectionDownAsync(Circuit circuit,CancellationToken cancellationToken){Interlocked.Decrement(ref connections);return Task.CompletedTask;}
}

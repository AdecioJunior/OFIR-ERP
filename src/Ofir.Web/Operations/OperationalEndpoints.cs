using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Reflection;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
namespace Ofir.Web.Operations;

public sealed class OperationsSettings
{
    public bool Enabled{get;init;}public string Key{get;init;}="";public int ShutdownSeconds{get;init;}=30;
    public void Validate(){if(ShutdownSeconds is <5 or >120 || Enabled&&(Key.Length is <32 or >200||Key.Any(char.IsControl)))throw new InvalidOperationException("OFIR_OPERATIONS_CONFIG_INVALID");}
}
public sealed record OperationalDatabase(long Pending,long Failed,long Leased,double OldestPendingSeconds,long LockWaits,long Deadlocks);
public static class OperationalEndpoints
{
    public static void Map(WebApplication app,OperationsSettings settings,ApplicationAvailability availability,OperationalMetrics metrics,CircuitMetrics circuits)
    {
        bool Allowed(HttpContext c)=>settings.Enabled&&c.Connection.RemoteIpAddress is {} ip&&IPAddress.IsLoopback(ip)&&
            (app.Environment.IsDevelopment()||c.Request.IsHttps)&&c.Request.Headers["X-Ofir-Operations-Key"].Count==1&&
            CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(c.Request.Headers["X-Ofir-Operations-Key"].ToString())),SHA256.HashData(Encoding.UTF8.GetBytes(settings.Key)));
        var started=DateTimeOffset.UtcNow;var instance=Guid.NewGuid();
        app.MapGet("/ops/snapshot",async(HttpContext c,NpgsqlDataSource source,CancellationToken ct)=>{
            c.Response.Headers.CacheControl="no-store";if(!Allowed(c))return Results.NotFound();
            OperationalDatabase? database=null;var ready=false;
            try{
                ready=!availability.IsDraining&&await c.RequestServices.GetRequiredService<DatabaseProbe>().IsReadyAsync(ct);
                await using var conn=await source.OpenConnectionAsync(ct);
                database=await conn.QuerySingleAsync<OperationalDatabase>(new CommandDefinition("""
                    SELECT count(*) FILTER(WHERE p.estado IS NULL OR p.estado='P') AS Pending,count(*) FILTER(WHERE p.estado='F') AS Failed,
                        count(*) FILTER(WHERE p.estado='L') AS Leased,
                        coalesce(max(extract(epoch FROM clock_timestamp()-o.criada_utc)) FILTER(WHERE p.estado IS NULL OR p.estado IN('P','L')),0)::double precision AS OldestPendingSeconds,
                        (SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a ON a.pid=l.pid WHERE a.datname=current_database() AND a.usename=current_user AND NOT l.granted) AS LockWaits,
                        (SELECT deadlocks FROM pg_stat_database WHERE datname=current_database()) AS Deadlocks
                    FROM prod.outbox o LEFT JOIN prod.outbox_entregas p ON p.empresa_id=o.empresa_id AND p.estabelecimento_id=o.estabelecimento_id AND p.evento_id=o.id AND p.destino='simulador-local-v1'
                    """,commandTimeout:5,cancellationToken:ct));
            }catch(Exception error)when(error is NpgsqlException or TimeoutException){ }
            return Results.Ok(new{version=1,instance,startedUtc=started,sampledUtc=DateTimeOffset.UtcNow,
                artifact=typeof(OperationalEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                ready,draining=availability.IsDraining,activeOperations=availability.ActiveOperations,circuits=circuits.Open,connections=circuits.Connections,
                database,metrics=metrics.Snapshot(),droppedSeries=metrics.Dropped});
        });
        app.MapPost("/ops/drain",(HttpContext c)=>{if(!Allowed(c))return Results.NotFound();availability.BeginDrain();return Results.Ok(new{draining=true,activeOperations=availability.ActiveOperations});});
        app.MapPost("/ops/stop",(HttpContext c)=>{
            if(!Allowed(c))return Results.NotFound();if(!availability.IsDraining)return Results.Conflict(new{code="DRAIN_REQUIRED"});
            c.Response.OnCompleted(()=>{app.Lifetime.StopApplication();return Task.CompletedTask;});return Results.Accepted(value:new{stopping=true});
        });
    }
}

using System.Diagnostics;
using Ofir.Infrastructure;

namespace Ofir.Web.Operations;

public sealed class RequestDiagnosticsMiddleware(RequestDelegate next, ILogger<RequestDiagnosticsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var id = Guid.TryParseExact(context.Request.Headers["X-Request-Id"], "D", out var received) ? received : Guid.NewGuid();
        context.TraceIdentifier = id.ToString("D");
        context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Request-Id"] = id.ToString("D");
            return Task.CompletedTask;
        });
        using var correlation = OperationCorrelation.Begin(id);
        using var scope = logger.BeginScope(new Dictionary<string, object?> { ["request_id"] = context.TraceIdentifier });
        Activity.Current?.SetTag("ofir.request_id", context.TraceIdentifier);
        var timer = Stopwatch.StartNew();
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            if (!context.Response.HasStarted) context.Response.StatusCode = 499;
        }
        catch (Exception error) when (HttpProblems.WantsJson(context) && !context.Response.HasStarted)
        {
            var problem = HttpProblems.Classify(error);
            if (problem.Status >= 500) logger.LogError(error, "Falha na requisição JSON. Código {ErrorType}", problem.Code);
            else logger.LogWarning("Solicitação recusada. Código {ErrorType}", problem.Code);
            await HttpProblems.WriteAsync(context, problem.Status, problem.Code, problem.Detail);
        }
        finally
        {
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            OfirMetrics.RecordRequest(route, context.Response.StatusCode, timer.Elapsed);
            if (HttpProblems.WantsJson(context))
                logger.LogInformation("Requisição concluída. Rota {route}, status {status}, duração {duration_ms}",
                    route, context.Response.StatusCode, timer.Elapsed.TotalMilliseconds);
        }
    }
}

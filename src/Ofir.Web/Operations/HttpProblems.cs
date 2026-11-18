using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Operations;

public static class HttpProblems
{
    public static bool WantsJson(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api") ||
        context.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
        context.Request.Headers.Accept.Any(v => v?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);

    public static (int Status, string Code, string Detail) Classify(Exception error) => error switch
    {
        ApplicationDrainingException => (503,"APPLICATION_DRAINING","O sistema está encerrando o atendimento. Preserve os dados e a chave para conferir o resultado ao retornar."),
        BadHttpRequestException => (400,"INPUT_INVALID","Confira o formato da solicitação e a chave da operação."),
        AccessDeniedException => (403, "ACCESS_DENIED", "Você não possui acesso a esta operação ou recurso."),
        CatalogValidationException validation => (422, "BUSINESS_VALIDATION", validation.Message),
        CatalogConflictException => (409, "RESOURCE_CHANGED", "O recurso foi alterado. Confira o estado atual antes de continuar."),
        IdempotencyConflictException => (409, "IDEMPOTENCY_CONFLICT", "A chave da operação já foi confirmada com outros dados."),
        StockInsufficientException => (409, "STOCK_INSUFFICIENT", "Saldo disponível insuficiente para esta operação."),
        NpgsqlException or TimeoutException => (503, "DEPENDENCY_UNAVAILABLE", "Não foi possível consultar a dependência agora. Preserve os dados e a chave da operação para conferir o resultado."),
        _ => (500, "UNEXPECTED_ERROR", "Não foi possível concluir a solicitação. Informe o identificador da requisição ao responsável.")
    };

    public static ProblemDetails Create(HttpContext context, int status, string? code = null, string? detail = null)
    {
        var fallback = status switch
        {
            400 => ("INPUT_INVALID", "Confira os dados da solicitação."),
            401 => ("AUTHENTICATION_REQUIRED", "Entre novamente para continuar."),
            403 => ("ACCESS_DENIED", "Você não possui acesso a esta operação ou recurso."),
            404 => ("RESOURCE_NOT_FOUND", "O recurso solicitado não foi encontrado."),
            409 => ("RESOURCE_CONFLICT", "Confira o estado atual antes de continuar."),
            422 => ("BUSINESS_VALIDATION", "Confira as regras e os dados informados."),
            429 => ("RATE_LIMITED", "Aguarde antes de tentar novamente."),
            503 => ("DEPENDENCY_UNAVAILABLE", "Serviço temporariamente indisponível."),
            _ => ("UNEXPECTED_ERROR", "Não foi possível concluir a solicitação.")
        };
        var problem = new ProblemDetails
        {
            Type = "urn:ofir:error:" + (code ?? fallback.Item1).ToLowerInvariant().Replace('_', '-'),
            Title = "Não foi possível concluir a solicitação",
            Status = status, Detail = detail ?? fallback.Item2, Instance = context.Request.Path
        };
        problem.Extensions["code"] = code ?? fallback.Item1;
        problem.Extensions["requestId"] = context.TraceIdentifier;
        problem.Extensions["error"] = problem.Detail; // Compatibilidade dos auxiliares JSON existentes.
        return problem;
    }

    public static JsonResult InvalidInput(HttpContext context, string detail) =>
        new(Create(context, 400, "INPUT_INVALID", detail)) { StatusCode = 400, ContentType = "application/problem+json" };

    public static async Task WriteAsync(HttpContext context, int status, string? code = null, string? detail = null)
    {
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(Create(context, status, code, detail),
            options: null, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
    }
}

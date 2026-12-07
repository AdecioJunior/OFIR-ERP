using Microsoft.Extensions.AI;
using OllamaSharp;

namespace Ofir.Web.Assistant;

public interface IAssistantModel
{
    Task<ChatResponse> RespondAsync(IEnumerable<ChatMessage> messages, ChatOptions options, CancellationToken ct);
}

public sealed class AssistantUnavailableException : Exception;
public sealed class AssistantBusyException : Exception;

public sealed class OllamaAssistantModel(IConfiguration configuration) : IAssistantModel
{
    public async Task<ChatResponse> RespondAsync(IEnumerable<ChatMessage> messages, ChatOptions options, CancellationToken ct)
    {
        if (!configuration.GetValue("Assistant:Enabled", true)) throw new AssistantUnavailableException();
        var endpoint = configuration["Assistant:Endpoint"] ?? "http://localhost:11434";
        var model = configuration["Assistant:Model"] ?? "llama3.2";
        // Esta experiência envia dados exclusivamente ao Ollama da própria máquina.
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || !uri.IsLoopback ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0)
            throw new AssistantUnavailableException();
        using var http = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromMinutes(3) };
        using IChatClient client = ((IChatClient)new OllamaApiClient(http, model)).AsBuilder()
            .UseFunctionInvocation(configure: o =>
            {
                o.MaximumIterationsPerRequest = 5;
                o.AllowConcurrentInvocation = false;
                o.IncludeDetailedErrors = false;
            }).Build();
        try { return await client.GetResponseAsync(messages, options, ct); }
        catch (HttpRequestException) { throw new AssistantUnavailableException(); }
    }
}

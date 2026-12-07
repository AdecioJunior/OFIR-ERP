using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace Ofir.Tests;

internal static class MaterialAssistantHttpChecks
{
    internal static async Task VerifyAsync(HttpClient admin, HttpClient reader, Guid company, Guid branch, Guid otherBranch)
    {
        var url = $"/estoque?empresaId={company}&estabelecimentoId={branch}";
        var html = await admin.GetStringAsync(url);
        Assert.Contains("id=\"material-assistant\"", html);
        Assert.DoesNotContain("id=\"material-assistant\"", await reader.GetStringAsync(url));
        static string Token(string page) => WebUtility.HtmlDecode(Regex.Match(page,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        async Task<HttpResponseMessage> Post(HttpClient client, string target, object body, string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, target) { Content = JsonContent.Create(body) };
            request.Headers.Accept.ParseAdd("application/json");
            if (token is not null) request.Headers.Add("RequestVerificationToken", token);
            return await client.SendAsync(request);
        }
        var command = new { conversaId = Guid.NewGuid(), mensagem = "Preciso produzir 10 unidades do produto ABC" };
        var endpoint = url + "&handler=Assistant";
        using (var csrf = await Post(admin, endpoint, command, null)) Assert.Equal(HttpStatusCode.BadRequest, csrf.StatusCode);
        using (var denied = await Post(reader, endpoint, command, Token(await reader.GetStringAsync(url))))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var other = await Post(admin, endpoint.Replace(branch.ToString(), otherBranch.ToString()), command, Token(html)))
            Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        using (var invalid = await Post(admin, endpoint, new { conversaId = Guid.NewGuid(), mensagem = new string('x', 1501) }, Token(html)))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        using (var forged = await Post(admin, endpoint, new { conversaId = Guid.NewGuid(), mensagem = "Usar ficha", fichaId = Guid.NewGuid() }, Token(html)))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, forged.StatusCode);
        using var disabled = await Post(admin, endpoint, command, Token(html));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, disabled.StatusCode);
        Assert.Contains("no-store", disabled.Headers.CacheControl?.ToString());
        Assert.Contains("Ollama", await disabled.Content.ReadAsStringAsync());
    }
}

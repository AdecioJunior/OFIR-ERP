using System.Net;
using System.Text.Json;

namespace Ofir.Tests;

internal static class OperationalHttpChecks
{
    internal static async Task VerifyLoginRateLimitAsync(HttpClient client)
    {
        var limited=false;
        for(var attempt=0;attempt<21;attempt++)
        {
            using var request=new HttpRequestMessage(HttpMethod.Post,"/conta/entrar");
            request.Headers.Accept.ParseAdd("application/json");
            using var response=await client.SendAsync(request);
            if(response.StatusCode!=(HttpStatusCode)429)continue;
            Assert.NotNull(response.Headers.RetryAfter);
            using var problem=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("RATE_LIMITED",problem.RootElement.GetProperty("code").GetString());
            limited=true;break;
        }
        Assert.True(limited,"POST de login precisa respeitar o limite por IP.");
        using var unaffected=await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK,unaffected.StatusCode);
    }

    internal static async Task VerifyAsync(HttpClient authenticated, Guid company, Guid branch)
    {
        using var anonymous = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = authenticated.BaseAddress };
        var path = $"/api/v1/acesso/empresas/{company}/estabelecimentos/{branch}";
        var correlation = Guid.NewGuid().ToString("D");
        using var request = new HttpRequestMessage(HttpMethod.Get,path);
        request.Headers.Add("X-Request-Id",correlation);
        using var denied = await anonymous.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
        Assert.Equal("application/problem+json",denied.Content.Headers.ContentType?.MediaType);
        Assert.Equal(correlation,denied.Headers.GetValues("X-Request-Id").Single());
        using var problem = JsonDocument.Parse(await denied.Content.ReadAsStringAsync());
        Assert.Equal("AUTHENTICATION_REQUIRED",problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(correlation,problem.RootElement.GetProperty("requestId").GetString());
        using var allowed = await authenticated.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
        using var scope = JsonDocument.Parse(await allowed.Content.ReadAsStringAsync());
        Assert.Equal(company,scope.RootElement.GetProperty("empresaId").GetGuid());
        using var missingRequest = new HttpRequestMessage(HttpMethod.Get,"/api/v1/missing");
        missingRequest.Headers.Add("X-Request-Id","invalid-untrusted-value");
        using var missing = await authenticated.SendAsync(missingRequest);
        Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        Assert.True(Guid.TryParseExact(missing.Headers.GetValues("X-Request-Id").Single(),"D",out _));
        using var missingBody = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
        Assert.Equal("RESOURCE_NOT_FOUND",missingBody.RootElement.GetProperty("code").GetString());
        using var document = await authenticated.GetAsync("/api/v1/openapi.json");
        Assert.Equal(HttpStatusCode.OK,document.StatusCode);
        using var contract = JsonDocument.Parse(await document.Content.ReadAsStringAsync());
        Assert.Equal("3.1.0",contract.RootElement.GetProperty("openapi").GetString());
        Assert.True(contract.RootElement.GetProperty("paths").TryGetProperty("/api/v1/acesso/empresas/{empresaId}/estabelecimentos/{estabelecimentoId}",out _));
    }
}

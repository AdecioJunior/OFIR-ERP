using System.Net;
using System.Text.Json;

namespace Ofir.Tests;
internal static class LookupHttpChecks
{
    internal static async Task VerifyAsync(HttpClient admin,HttpClient limited,Guid company,Guid branch)
    {
        var path=$"/api/v1/selections/product?empresaId={company}&estabelecimentoId={branch}&scope=stock";
        using(var response=await admin.GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.InRange(json.RootElement.GetProperty("rows").GetArrayLength(),0,50);
        }
        using(var denied=await limited.GetAsync(path))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var invalid=await admin.GetAsync(path+"&page=0"))Assert.Equal(HttpStatusCode.UnprocessableEntity,invalid.StatusCode);
        using(var foreign=await admin.GetAsync(path.Replace(company.ToString(),Guid.NewGuid().ToString())))Assert.Equal(HttpStatusCode.Forbidden,foreign.StatusCode);
    }
}

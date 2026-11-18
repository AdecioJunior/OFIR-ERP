using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class PrivacyPolicyHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient limited,Guid company,Guid branch)
    {
        var path=$"/privacidade?empresaId={company}&estabelecimentoId={branch}";
        using(var denied=await admin.GetAsync(path))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'privacidade.gerir') WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST')",new{Company=company,Branch=branch});
        using(var denied=await limited.GetAsync(path))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var response=await admin.GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("Privacidade e retenção",html);Assert.Contains("A definir",html);
        }
        var edit=path+"&categoria=LOGS";
        using(var missingToken=await admin.PostAsync(edit+"&handler=Save",new FormUrlEncodedContent([])))Assert.Equal(HttpStatusCode.BadRequest,missingToken.StatusCode);
        using var form=await admin.GetAsync(edit);
        var body=await form.Content.ReadAsStringAsync();
        var token=WebUtility.HtmlDecode(Regex.Match(body,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        using var saved=await admin.PostAsync(edit+"&handler=Save",new FormUrlEncodedContent(new Dictionary<string,string>{
            ["__RequestVerificationToken"]=token,["Input.Version"]="0",["Input.Disposition"]="AVALIAR",["Input.Validated"]="false",
            ["Input.Purpose"]="",["Input.Basis"]="",["Input.StartEvent"]="",["Input.Criterion"]="",["Input.ClientReference"]=""}));
        Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        Assert.False(await owner.QuerySingleAsync<bool>("SELECT validada FROM infra.politicas_privacidade WHERE empresa_id=@Company AND categoria='LOGS'",new{Company=company}));
    }
}

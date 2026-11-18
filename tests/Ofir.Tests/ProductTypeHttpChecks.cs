using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class ProductTypeHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch)
    {
        var url=$"/cadastros?empresaId={company}&estabelecimentoId={branch}&kind=Produto";
        async Task<string> Get(HttpClient client,string target) {using var response=await client.GetAsync(target);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());}
        static string Field(string html,string name) {var match=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(match.Success,name);return WebUtility.HtmlDecode(match.Groups[1].Value);}
        var html=await Get(admin,url);Assert.DoesNotContain("name=\"Input.Codigo\"",html);Assert.Contains("Novo produto",html);html=await Get(admin,url+"&novo=true");Assert.Contains("Tipo do produto",html);Assert.Contains("tabindex=\"-1\"",html);
        var unit=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.unidades WHERE empresa_id=@Company AND codigo='LOT.HTTP.UN'",new {Company=company});
        var data=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Codigo"]="HTTP-TIPO",["Input.Nome"]="Produto com tipo HTTP",["Input.ParentId"]=unit.ToString(),["Input.Controlado"]="false",["Input.TipoProduto"]="XX",["Input.Versao"]="0"};
        using(var invalid=await admin.PostAsync(url+"&handler=Save",new FormUrlEncodedContent(data))){Assert.Equal(HttpStatusCode.OK,invalid.StatusCode);Assert.Contains("tipo de produto válido",WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync()));}
        data["Input.TipoProduto"]="MP";
        using(var saved=await admin.PostAsync(url+"&handler=Save",new FormUrlEncodedContent(data)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.produtos WHERE empresa_id=@Company AND codigo='HTTP-TIPO'",new {Company=company});
        Assert.Contains("HTTP-TIPO",await Get(reader,url+"&tipoProdutoFiltro=MP"));
        Assert.DoesNotContain("HTTP-TIPO",await Get(reader,url+"&tipoProdutoFiltro=PA"));
        Assert.DoesNotContain("HTTP-TIPO",await Get(reader,url+"&tipoProdutoFiltro=NI"));
        html=await Get(admin,url+"&editId="+id);Assert.Matches("<option value=\"MP\" selected=\"selected\">",html);
        data["Input.Id"]=id.ToString();data["Input.Versao"]=Field(html,"Input.Versao");data["Input.TipoProduto"]="MC";
        using(var denied=await reader.PostAsync(url+"&handler=Save",new FormUrlEncodedContent(data)))Assert.True(denied.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden); // token do administrador não vale para outro usuário
        using(var saved=await admin.PostAsync(url+"&handler=Save",new FormUrlEncodedContent(data)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        using(var stale=await admin.PostAsync(url+"&handler=Save",new FormUrlEncodedContent(data))){Assert.Equal(HttpStatusCode.OK,stale.StatusCode);Assert.Contains("Registro alterado",WebUtility.HtmlDecode(await stale.Content.ReadAsStringAsync()));}
        var preview=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(!string.IsNullOrEmpty(preview)){
            if(!Path.IsPathFullyQualified(preview))throw new InvalidOperationException("Prévia exige caminho absoluto.");
            html=Regex.Replace(await Get(admin,url+"&editId="+id),"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
            await File.WriteAllTextAsync(Path.Combine(preview,"produtos-tipo.html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"),new UTF8Encoding(false));
        }
    }
}

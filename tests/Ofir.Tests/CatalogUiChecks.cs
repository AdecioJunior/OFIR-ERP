using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class CatalogUiChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid matrix)
    {
        static string Field(string html,string name) {var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Get(HttpClient client,string url) {using var r=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());}
        var context=$"empresaId={company}&estabelecimentoId={matrix}";
        foreach(var kind in new[]{"Produto","Unidade","Deposito","Endereco","Lote"}) {
            var url="/cadastros?"+context+"&kind="+kind;
            var list=await Get(admin,url);Assert.DoesNotContain("name=\"Input.Codigo\"",list);Assert.Contains("novo=True",list,StringComparison.OrdinalIgnoreCase);
            var form=await Get(admin,url+"&novo=true");Assert.Contains("name=\"Input.Codigo\"",form);Assert.Contains("Cancelar e voltar à consulta",form);Assert.DoesNotContain("<h2>Registros</h2>",form);
            using var denied=await reader.GetAsync(url+"&novo=true");Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        }
        var users="/usuarios?"+context;
        Assert.DoesNotContain("name=\"login\"",await Get(admin,users));Assert.Contains("name=\"login\"",await Get(admin,users+"&novo=true"));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['organizacao.gerir'])) WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Matrix",new {Matrix=matrix});
        var organization="/organizacao?"+context;var html=await Get(admin,organization);
        Assert.Contains("Nova filial",html);Assert.Contains("Configurar empresa",html);Assert.DoesNotContain("name=\"Code\"",html);
        var before=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.empresas");
        var creation=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(await Get(admin,organization+"&novaFilial=true"),"__RequestVerificationToken"),["code"]="UI-FILIAL",["name"]="Filial de depósitos UI",["active"]="true",["grantMyAccess"]="true",["tipo"]="M"};
        using(var saved=await admin.PostAsync(organization+"&handler=Branch",new FormUrlEncodedContent(creation)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var branch=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.estabelecimentos WHERE empresa_id=@Company AND codigo='UI-FILIAL' AND tipo='F' AND matriz_id=@Matrix",new {Company=company,Matrix=matrix});
        Assert.Equal(before,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.empresas"));
        Assert.Contains("name=\"Code\"",await Get(admin,organization+"&configurarEmpresa=true"));
        Assert.Contains("Identificação da filial",await Get(admin,organization+"&editId="+branch));
        var depots=$"/cadastros?empresaId={company}&estabelecimentoId={branch}&kind=Deposito";
        html=await Get(admin,depots+"&novo=true");Assert.Contains("Unidade do depósito",html);Assert.Contains("Filial de depósitos UI",html);
        var data=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Codigo"]="UI.D",["Input.Nome"]="Depósito da filial UI",["Input.Controlado"]="false",["Input.EstabelecimentoId"]=matrix.ToString()};
        using(var saved=await admin.PostAsync(depots+"&handler=Save",new FormUrlEncodedContent(data)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var depot=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.depositos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND codigo='UI.D'",new {Company=company,Branch=branch});
        using(var wrong=await admin.GetAsync("/cadastros?"+context+"&kind=Deposito&editId="+depot))Assert.Equal(HttpStatusCode.NotFound,wrong.StatusCode);
        Assert.DoesNotContain("UI.D",await Get(admin,"/cadastros?"+context+"&kind=Deposito"));
        html=await Get(admin,depots);Assert.DoesNotContain("Unidade dos depósitos:",html);Assert.Contains("Filtros da consulta",html);
        var controlled=new Dictionary<string,string>(data){["Input.Codigo"]="UI.C",["Input.Nome"]="Depósito endereçado UI",["Input.Controlado"]="true"};
        using(var saved=await admin.PostAsync(depots+"&handler=Save",new FormUrlEncodedContent(controlled)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var controlledId=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.depositos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND codigo='UI.C'",new {Company=company,Branch=branch});
        html=await Get(admin,depots+"&Busca=ui.d");Assert.Contains(">UI.D</td>",html);Assert.DoesNotContain(">UI.C</td>",html);
        html=await Get(admin,depots+"&Busca=endereçado&EnderecamentoFiltro=C&SituacaoFiltro=A");Assert.Contains(">UI.C</td>",html);Assert.DoesNotContain(">UI.D</td>",html);
        html=await Get(admin,depots+"&EnderecamentoFiltro=S");Assert.Contains(">UI.D</td>",html);Assert.DoesNotContain(">UI.C</td>",html);
        var filtered=depots+"&Busca=UI&EnderecamentoFiltro=C&SituacaoFiltro=A";
        var status=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(await Get(admin,filtered),"__RequestVerificationToken"),["id"]=controlledId.ToString(),["version"]="1",["active"]="false"};
        using(var changed=await admin.PostAsync(filtered+"&handler=Status",new FormUrlEncodedContent(status))){Assert.Equal(HttpStatusCode.Redirect,changed.StatusCode);Assert.Contains("situacaoFiltro=A",changed.Headers.Location!.OriginalString,StringComparison.OrdinalIgnoreCase);Assert.Contains("enderecamentoFiltro=C",changed.Headers.Location.OriginalString,StringComparison.OrdinalIgnoreCase);}
        html=await Get(admin,depots+"&SituacaoFiltro=I");Assert.Contains(">UI.C</td>",html);Assert.DoesNotContain(">UI.D</td>",html);
        html=await Get(admin,depots+"&SituacaoFiltro=A");Assert.Contains(">UI.D</td>",html);Assert.DoesNotContain(">UI.C</td>",html);
        using(var invalid=await admin.GetAsync(depots+"&SituacaoFiltro=XX"))Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        // A matriz habilita explicitamente o próprio acesso à filial; seu vínculo na matriz não muda.
        var adminId=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST'");
        var central=users+"&unidadeAlvoId="+branch;
        html=await Get(admin,central+"&editId="+adminId);
        Assert.Contains("name=\"permissions\"",html);Assert.DoesNotContain("Seu próprio acesso é preservado",html);
        var permissions=new List<KeyValuePair<string,string>> {
            new("__RequestVerificationToken",Field(html,"__RequestVerificationToken")),new("id",adminId.ToString()),new("version",Field(html,"version"))
        };
        var existing=await owner.QuerySingleAsync<string[]>("SELECT permissoes FROM infra.acessos WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new {Id=adminId,Branch=branch});
        permissions.AddRange(existing.Concat(new[]{"estoque.consultar","estoque.receber"}).Distinct().Select(p=>new KeyValuePair<string,string>("permissions",p)));
        using(var saved=await admin.PostAsync(central+"&handler=Permissions",new FormUrlEncodedContent(permissions)))Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        html=await Get(admin,$"/?empresaId={company}&estabelecimentoId={branch}");Assert.Contains("Transferências entre unidades",html);
        Assert.Contains("Seu próprio acesso é preservado",await Get(admin,users+"&editId="+adminId));
        using(var denied=await reader.GetAsync(central))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var preview=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(!string.IsNullOrEmpty(preview)){
            if(!Path.IsPathFullyQualified(preview))throw new InvalidOperationException("Prévia exige caminho absoluto.");
            foreach(var (name,url) in new[]{("organizacao-consulta",organization),("organizacao-empresa",organization+"&configurarEmpresa=true"),("organizacao-filial",organization+"&novaFilial=true"),("depositos-consulta",depots),("depositos-novo",depots+"&novo=true"),("usuarios-consulta",users),("usuarios-novo",users+"&novo=true"),("produtos-consulta","/cadastros?"+context+"&kind=Produto")}){
                html=Regex.Replace(await Get(admin,url),"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
                await File.WriteAllTextAsync(Path.Combine(preview,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"),new UTF8Encoding(false));
            }
        }
    }
}

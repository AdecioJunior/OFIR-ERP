using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class StockLotHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch)
    {
        var product=Guid.NewGuid();var unit=Guid.NewGuid();var manufacturer=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'LOT.HTTP.UN','Unidade de lote HTTP');
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id,controla_lote) VALUES(@Product,@Company,'LOT.HTTP.P','Produto controlado HTTP',@Unit,true);
            INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor,fabricante) VALUES(@Manufacturer,@Company,'FAB.HTTP','Fabricante sintético',false,true);
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['estoque.qualidade','cadastros.gerir']))
            WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch;
            """,new {Company=company,Branch=branch,Unit=unit,Product=product,Manufacturer=manufacturer});
        var list=$"/cadastros?empresaId={company}&estabelecimentoId={branch}&kind=Lote";var create=list+"&novo=true";
        var html=await Get(admin,list);Assert.DoesNotContain("name=\"Input.Codigo\"",html);Assert.Contains("Novo lote",WebUtility.HtmlDecode(html));
        html=await Get(admin,create);
        var data=new Dictionary<string,string> {
            ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Codigo"]="HTTP-LOT-01",["Input.Nome"]="Lote para conferência HTTP",
            ["Input.ParentId"]=product.ToString(),["Input.Versao"]="0",["Input.Fabricacao"]="2026-01-15",["Input.Validade"]="2028-01-15",
            ["Input.LoteFabricante"]="FAB-HTTP-001",["Input.FabricanteId"]=manufacturer.ToString(),["Input.Observacoes"]="Conferência & rastreabilidade"
        };
        using(var rejected=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(data.Where(k=>k.Key!="__RequestVerificationToken")))) Assert.Equal(HttpStatusCode.BadRequest,rejected.StatusCode);
        var invalid=new Dictionary<string,string>(data){["Input.Validade"]="2025-12-31"};
        using(var rejected=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(invalid))) {
            Assert.Equal(HttpStatusCode.OK,rejected.StatusCode);Assert.Contains("validade não pode ser anterior",WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));
        }
        using(var saved=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(data))) Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.lotes WHERE empresa_id=@Company AND codigo='HTTP-LOT-01'",new {Company=company});
        html=await Get(admin,list+"&editId="+id);Assert.Equal("2026-01-15",Field(html,"Input.Fabricacao"));Assert.Equal("2028-01-15",Field(html,"Input.Validade"));
        Assert.Equal("FAB-HTTP-001",Field(html,"Input.LoteFabricante"));
        Assert.Contains("HTTP-LOT-01",await Get(admin,list+"&busca=FAB-HTTP-001"));
        Assert.DoesNotContain("HTTP-LOT-01",await Get(admin,list+"&qualidadeFiltro=B"));
        var quality=list+"&qualidadeId="+id;
        var readOnly=await Get(reader,quality);Assert.DoesNotContain("Confirmar alteração de qualidade",WebUtility.HtmlDecode(readOnly));
        var block=Command(await Get(admin,quality),"B","Bloqueio para conferência HTTP");
        var stolen=new Dictionary<string,string>(block){["__RequestVerificationToken"]=Field(readOnly,"__RequestVerificationToken")};
        using(var denied=await reader.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(stolen))) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var saved=await admin.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(block))) {
            if(saved.StatusCode==HttpStatusCode.OK) {
                var body=WebUtility.HtmlDecode(await saved.Content.ReadAsStringAsync());
                var summary=Regex.Match(body,"<div[^>]*validation-summary-errors[^>]*>(.*?)</div>",RegexOptions.Singleline).Groups[1].Value;
                Assert.Fail("Alteração não confirmada: "+Regex.Replace(summary,"<[^>]+>"," ").Trim());
            }
            Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        }
        using(var replay=await admin.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(block))) Assert.Equal(HttpStatusCode.Redirect,replay.StatusCode);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.lote_qualidade_eventos WHERE lote_id=@Id",new {Id=id}));
        var history=WebUtility.HtmlDecode(await Get(admin,quality));Assert.Contains("Bloqueio para conferência HTTP",history);Assert.Contains("todas as unidades",history);
        Assert.Contains("HTTP-LOT-01",await Get(admin,list+"&qualidadeFiltro=B"));
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_http_lot_fail() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='HTTP.LOT.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_http_lot_fail BEFORE INSERT ON est.lote_qualidade_eventos FOR EACH ROW EXECUTE FUNCTION est.test_http_lot_fail();
            """);
        var failure=Command(await Get(admin,quality),"Q","HTTP.LOT.FAIL");
        using(var uncertain=await admin.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(failure))) {
            Assert.Equal(HttpStatusCode.OK,uncertain.StatusCode);html=WebUtility.HtmlDecode(await uncertain.Content.ReadAsStringAsync());
            Assert.Contains("Confirmação pendente",html);Assert.DoesNotContain("Voltar à consulta",html);
            foreach(var key in new[]{"QualityInput.OperationId","QualityInput.Version","QualityInput.Status","QualityInput.Reason"}) Assert.Equal(failure[key],Field(html,key));
        }
        await owner.ExecuteAsync("DROP TRIGGER test_http_lot_fail ON est.lote_qualidade_eventos;DROP FUNCTION est.test_http_lot_fail()");
        using(var recovered=await admin.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(failure))) Assert.Equal(HttpStatusCode.Redirect,recovered.StatusCode);
        var directory=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(!string.IsNullOrEmpty(directory)) {
            if(!Path.IsPathFullyQualified(directory)) throw new InvalidOperationException("Prévias exigem caminho absoluto.");
            Directory.CreateDirectory(directory);
            foreach(var (name,url) in new[]{("lotes-consulta",list),("lotes-editar",list+"&editId="+id),("lotes-qualidade",quality)}) {
                html=await Get(admin,url);html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
                await File.WriteAllTextAsync(Path.Combine(directory,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"),new UTF8Encoding(false));
            }
        }
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.qualidade') WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch",new {Branch=branch});
        using(var revoked=await admin.PostAsync(quality+"&handler=Quality",new FormUrlEncodedContent(failure))) Assert.Equal(HttpStatusCode.Forbidden,revoked.StatusCode);
    }
    private static Dictionary<string,string> Command(string html,string status,string reason)=>new() { ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["QualityInput.OperationId"]=Field(html,"QualityInput.OperationId"),["QualityInput.Version"]=Field(html,"QualityInput.Version"),["QualityInput.Status"]=status,["QualityInput.Reason"]=reason };
    private static string Field(string html,string name) {var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,$"Campo ausente: {name}");return WebUtility.HtmlDecode(m.Groups[1].Value);}
    private static async Task<string> Get(HttpClient client,string url) {using var r=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await r.Content.ReadAsStringAsync();}
}

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class PartnerHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid readerId,Guid depot)
    {
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'cadastros.gerir') WHERE usuario_id=@Reader AND estabelecimento_id=@Branch",new {Reader=readerId,Branch=branch});
        var list=$"/parceiros?empresaId={company}&estabelecimentoId={branch}";var create=list+"&novo=true";
        var html=await Get(admin,list);Assert.DoesNotContain("name=\"Input.Codigo\"",html);Assert.Contains("Novo parceiro",WebUtility.HtmlDecode(html));
        using(var denied=await reader.GetAsync(create)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        async Task<Guid> Create(string code,string name,bool manufacturer,string type="J",string? document=null)
        {
            var data=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(await Get(admin,create),"__RequestVerificationToken"),["Input.TipoPessoa"]=type,["Input.Documento"]=document??"",["Input.Codigo"]=code,["Input.Nome"]=name,["Input.Fornecedor"]="true",["Input.Fabricante"]=manufacturer?"true":"false",["Input.Versao"]="0" };
            using(var missing=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(data.Where(k=>k.Key!="__RequestVerificationToken")))) Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);
            using(var saved=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(data))) Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
            return await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.parceiros WHERE empresa_id=@Company AND codigo=@Code",new {Company=company,Code=code});
        }
        var maker=await Create("HTTP-MAKER","Indústria & fabricante HTTP",true);
        var supplier=await Create("HTTP-SUPPLIER","Distribuidor HTTP",false);
        var person=await Create("HTTP-PF","Pessoa física sintética HTTP",false,"F","123.456.789-09");
        var alpha=await Create("HTTP-ALFA","Empresa alfanumérica sintética",false,"J","12.abc.345/01de-35");
        html=await Get(admin,list+"&editId="+person);Assert.Equal("12345678909",Field(html,"Input.Documento"));
        Assert.DoesNotContain("12345678909",await Get(reader,list));
        using(var denied=await reader.GetAsync(list+"&editId="+person))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var invalid=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(await Get(admin,create),"__RequestVerificationToken"),["Input.TipoPessoa"]="F",["Input.Codigo"]="HTTP-INVALID",["Input.Nome"]="Pessoa de teste",["Input.Fornecedor"]="true",["Input.Documento"]="12345678900" };
        using(var rejected=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(invalid))) {
            Assert.Equal(HttpStatusCode.OK,rejected.StatusCode);html=WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync());Assert.Contains("CPF inválido",html);Assert.Equal(invalid["Input.Documento"],Field(html,"Input.Documento"));
        }
        invalid["Input.Documento"]="12345678909";
        using(var rejected=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(invalid))) {Assert.Equal(HttpStatusCode.OK,rejected.StatusCode);Assert.Contains("Já existe um parceiro com esse CPF/CNPJ",WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));}
        Assert.Contains("HTTP-MAKER",await Get(reader,list+"&papel=Fabricante"));
        Assert.DoesNotContain("HTTP-SUPPLIER",await Get(reader,list+"&papel=Fabricante"));
        var lots=$"/cadastros?empresaId={company}&estabelecimentoId={branch}&kind=Lote";
        var product=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.produtos WHERE empresa_id=@Company AND codigo='LOT.HTTP.P'",new {Company=company});
        html=await Get(admin,lots+"&novo=true");
        Assert.Contains($"value=\"{maker}\"",html);Assert.DoesNotContain($"value=\"{supplier}\"",html);
        var lotData=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Codigo"]="HTTP-LINK",["Input.Nome"]="Lote com fabricante vinculado",["Input.ParentId"]=product.ToString(),["Input.FabricanteId"]=maker.ToString(),["Input.LoteFabricante"]="ORIGINAL-99",["Input.Versao"]="0" };
        using(var saved=await admin.PostAsync(lots+"&handler=Save",new FormUrlEncodedContent(lotData))) Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        var lot=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.lotes WHERE empresa_id=@Company AND codigo='HTTP-LINK'",new {Company=company});
        Assert.Contains("HTTP-LINK",await Get(admin,lots+"&fabricanteFiltro="+maker));
        Assert.DoesNotContain("HTTP-LINK",await Get(admin,lots+"&fabricanteFiltro="+supplier));
        var stock=$"/estoque?empresaId={company}&estabelecimentoId={branch}";var movement=stock+"&nova=true";
        html=await Get(admin,movement);
        Assert.DoesNotContain("12345678909",html);Assert.DoesNotContain("12ABC34501DE35",html);
        var receipt=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Type"]="Entrada",["Input.Quantity"]="1.25",["Input.ProdutoId"]=product.ToString(),["Input.DepositoId"]=depot.ToString(),["Input.LoteId"]=lot.ToString(),["Input.FornecedorId"]=supplier.ToString(),["Input.Documento"]="NF-HTTP-55",["Input.Reason"]="Conferência de origem HTTP" };
        using(var saved=await admin.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        using(var replay=await admin.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Redirect,replay.StatusCode);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.movimentos WHERE empresa_id=@Company AND operacao_id=@Key",new {Company=company,Key=Guid.Parse(receipt["Input.OperationId"])});
        var detail=$"/movimento?empresaId={company}&estabelecimentoId={branch}&id={id}";
        html=WebUtility.HtmlDecode(await Get(admin,detail));Assert.Contains("Distribuidor HTTP",html);Assert.Contains("NF-HTTP-55",html);
        Assert.Equal(maker,await owner.QuerySingleAsync<Guid>("SELECT fabricante_id FROM est.lotes WHERE id=@Id",new {Id=lot}));
        Assert.Contains("Conferência de origem HTTP",WebUtility.HtmlDecode(await Get(admin,stock+"&fornecedor="+supplier)));
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_http_origin_fail() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.documento_referencia='HTTP.PART.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_http_origin_fail BEFORE INSERT ON est.entrada_origens FOR EACH ROW EXECUTE FUNCTION est.test_http_origin_fail();
            """);
        var failure=new Dictionary<string,string>(receipt){["Input.OperationId"]=Field(await Get(admin,movement),"Input.OperationId"),["Input.Documento"]="HTTP.PART.FAIL",["Input.Quantity"]="0.25"};
        using(var pending=await admin.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(failure))) {
            Assert.Equal(HttpStatusCode.OK,pending.StatusCode);html=WebUtility.HtmlDecode(await pending.Content.ReadAsStringAsync());
            Assert.Contains("Confirmação pendente",html);
            foreach(var field in new[]{"Input.OperationId","Input.FornecedorId","Input.Documento"}) Assert.Equal(failure[field],Field(html,field));
        }
        await owner.ExecuteAsync("DROP TRIGGER test_http_origin_fail ON est.entrada_origens;DROP FUNCTION est.test_http_origin_fail()");
        using(var recovered=await admin.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(failure))) Assert.Equal(HttpStatusCode.Redirect,recovered.StatusCode);
        html=await Get(admin,list+"&editId="+supplier);
        var removeRole=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Id"]=supplier.ToString(),["Input.TipoPessoa"]="J",["Input.Versao"]=Field(html,"Input.Versao"),["Input.Codigo"]="HTTP-SUPPLIER",["Input.Nome"]="Distribuidor HTTP",["Input.Fornecedor"]="false",["Input.Fabricante"]="true" };
        using(var denied=await admin.PostAsync(list+"&handler=Save",new FormUrlEncodedContent(removeRole))) {
            Assert.Equal(HttpStatusCode.OK,denied.StatusCode);Assert.Contains("papel já usado",WebUtility.HtmlDecode(await denied.Content.ReadAsStringAsync()));
        }
        var status=new Dictionary<string,string> { ["__RequestVerificationToken"]=Field(await Get(admin,list),"__RequestVerificationToken"),["id"]=supplier.ToString(),["version"]="1",["active"]="false" };
        using(var saved=await admin.PostAsync(list+"&handler=Status",new FormUrlEncodedContent(status))) Assert.Equal(HttpStatusCode.Redirect,saved.StatusCode);
        using(var replay=await admin.PostAsync(stock+"&handler=Move",new FormUrlEncodedContent(receipt))) Assert.Equal(HttpStatusCode.Redirect,replay.StatusCode);
        Assert.Contains("Distribuidor HTTP",WebUtility.HtmlDecode(await Get(admin,detail)));
        var preview=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(!string.IsNullOrEmpty(preview)) {
            if(!Path.IsPathFullyQualified(preview))throw new InvalidOperationException("Prévias exigem caminho absoluto.");Directory.CreateDirectory(preview);
            foreach(var (name,url) in new[]{("parceiros-consulta",list),("parceiros-editar",list+"&editId="+maker),("parceiros-pf",list+"&editId="+person),("parceiros-pj",list+"&editId="+alpha),("parceiros-lote",lots+"&editId="+lot),("parceiros-entrada",detail),("parceiros-nova-entrada",movement)}) {
                html=Regex.Replace(await Get(admin,url),"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
                await File.WriteAllTextAsync(Path.Combine(preview,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"),new UTF8Encoding(false));
            }
        }
    }
    private static string Field(string html,string name) {var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,$"Campo ausente: {name}");return WebUtility.HtmlDecode(m.Groups[1].Value);}
    private static async Task<string> Get(HttpClient client,string url) {using var r=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await r.Content.ReadAsStringAsync();}
}

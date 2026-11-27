using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using Ofir.Compras;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class PurchaseDocumentHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient manager,HttpClient reader,HttpClient approver,PurchaseOrderService orders,ClaimsPrincipal actor,
        Guid company,Guid branch,Guid other,Guid product,Guid supplier,Guid approved,Guid draft)
    {
        var ct=CancellationToken.None;var context=$"empresaId={company}&estabelecimentoId={branch}";var url=$"/compras/documento?{context}&id={approved}";
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        static async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var h=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"{url}: {r.StatusCode}: {h}");return h;}
        static async Task Preview(string name,string text){if(Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY") is {} dir)await File.WriteAllTextAsync(Path.Combine(dir,name+".html"),Regex.Replace(text,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1"));}
        async Task Pdf(string address,string name){using var r=await reader.GetAsync(address+"&handler=Pdf");Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("application/pdf",r.Content.Headers.ContentType!.MediaType);Assert.True(r.Headers.CacheControl!.NoStore);Assert.Equal("attachment",r.Content.Headers.ContentDisposition!.DispositionType);var bytes=await r.Content.ReadAsByteArrayAsync();Assert.True(bytes.Length>3000);Assert.Equal("%PDF-",Encoding.ASCII.GetString(bytes,0,5));if(Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY") is {} dir)await File.WriteAllBytesAsync(Path.Combine(dir,name+".pdf"),bytes);}
        using(var r=await reader.GetAsync($"/compras/documento?{context}&id={draft}"))Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);
        using(var r=await reader.GetAsync($"/compras/documento?{context}&id={draft}&handler=Pdf"))Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);
        using(var r=await reader.GetAsync($"/compras/documento?empresaId={company}&estabelecimentoId={other}&id={approved}"))Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);
        var legacy=await owner.QuerySingleAsync<Guid>("SELECT id FROM compras.pedidos WHERE aprovacao='L' AND empresa_id=@Company LIMIT 1",new{Company=company});
        using(var r=await reader.GetAsync($"/compras/documento?{context}&id={legacy}&handler=Pdf"))Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);
        var actorId=AccessService.ActorId(actor);await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'organizacao.gerir') WHERE usuario_id=@Actor AND estabelecimento_id=@Branch",new{Actor=actorId,Branch=branch});
        var org="/organizacao?"+context;var html=await Get(manager,org+"&configurarEmpresa=true");
        using(var r=await manager.PostAsync(org+"&handler=Company",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Code"]="EMITENTE",["Name"]="Indústria de Validação Ltda.",["Version"]=Field(html,"Version"),["CompanyDetails.NomeFantasia"]="Indústria sintética"})))Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);
        html=await Get(manager,org+"&editId="+branch);await Preview("organization-unit",html);
        var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Id"]=branch.ToString(),["Code"]="M",["Name"]="Matriz industrial",["Version"]=Field(html,"Version"),["Active"]="true",
            ["BranchDetails.Cnpj"]="11222333000181",["BranchDetails.InscricaoEstadual"]="ISENTO",["BranchDetails.Logradouro"]="Rua de Validação",["BranchDetails.Numero"]="123",["BranchDetails.Bairro"]="Distrito Industrial",["BranchDetails.Cidade"]="São Paulo",["BranchDetails.Uf"]="SP",["BranchDetails.Cep"]="01001-000",["BranchDetails.EmailComercial"]="compras@example.test",["BranchDetails.TelefoneComercial"]="(11) 0000-0000"};
        var invalid=new Dictionary<string,string>(fields){["BranchDetails.Cnpj"]="11111111111111"};
        using(var r=await manager.PostAsync(org+"&handler=Branch",new FormUrlEncodedContent(invalid))){Assert.Equal(HttpStatusCode.OK,r.StatusCode);var body=await r.Content.ReadAsStringAsync();Assert.Contains("CNPJ inv",WebUtility.HtmlDecode(body));Assert.Contains("Rua de Valida",WebUtility.HtmlDecode(body));}
        using(var r=await manager.PostAsync(org+"&handler=Branch",new FormUrlEncodedContent(fields)))Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);
        using(var r=await manager.PostAsync(org+"&handler=Branch",new FormUrlEncodedContent(fields.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);
        html=await Get(manager,org+"&editId="+branch);await Preview("organization-unit-filled",html);await Preview("organization-company",await Get(manager,org+"&configurarEmpresa=true"));await Preview("organization-list",await Get(manager,org));
        using(var r=await reader.GetAsync(org))Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'organizacao.gerir') WHERE usuario_id=@Actor AND estabelecimento_id=@Branch",new{Actor=actorId,Branch=branch});
        var frozen=await orders.DocumentAsync(actor,company,branch,approved,ct);
        await owner.ExecuteAsync("UPDATE est.produtos SET nome='Descrição atual não aprovada' WHERE id=@Id;UPDATE infra.parceiros SET nome='Fornecedor atual não aprovado' WHERE id=@Supplier",new{Id=product,Supplier=supplier});
        using(var r=await reader.GetAsync(url)){Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.True(r.Headers.CacheControl!.NoStore);html=await r.Content.ReadAsStringAsync();}
        Assert.Contains(frozen.Assinatura,html);Assert.Contains(frozen.Pedido.Fornecedor,WebUtility.HtmlDecode(html));Assert.DoesNotContain("Fornecedor atual não aprovado",WebUtility.HtmlDecode(html));Assert.DoesNotContain("@issuer.",html);Assert.Contains("11.222.333/0001-81",html);Assert.Contains("2,123456",html);await Preview("document-approved",html);await Pdf(url,"document-approved");
        // A prévia é somente leitura e não altera a aprovação ou o estado do pedido.
        Assert.Equal(frozen.Assinatura,(await orders.DocumentAsync(actor,company,branch,approved,ct)).Assinatura);
        await owner.ExecuteAsync("UPDATE est.produtos SET nome=@Name WHERE id=@Id",new{Name="Material "+new string('X',100),Id=product});
        var large=await orders.SaveAsync(actor,company,branch,new(Guid.NewGuid(),null,0,"DOCUMENTO.100",supplier,new(2100,1,1),Enumerable.Range(1,100).Select(i=>new PurchaseItemInput(null,product,i==1?0.000001m:i==2?99999999999999.999999m:10,i==1?999999999.999999m:i==2?0.000001m:2.123456m)).ToArray()),ct);
        var largeDetail=await orders.DetailsAsync(actor,company,branch,large,ct);await orders.SubmitPurchaseAsync(actor,company,branch,large,largeDetail.Pedido.Versao,Guid.NewGuid(),ct);largeDetail=await orders.DetailsAsync(actor,company,branch,large,ct);
        var approvalActorId=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.usuarios WHERE login='APPROVAL.APPROVER'");var approvalActor=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,approvalActorId.ToString()),new Claim("ofir.session_version","1")],"test"));
        await orders.DecidePurchaseAsync(approvalActor,company,branch,large,largeDetail.Pedido.Versao,Guid.NewGuid(),true,null,ct);
        var longUrl=$"/compras/documento?{context}&id={large}";await Preview("document-long",await Get(reader,longUrl));await Pdf(longUrl,"document-long");
        await orders.CancelAsync(actor,company,branch,large,(await orders.DetailsAsync(actor,company,branch,large,ct)).Pedido.Versao,Guid.NewGuid(),"Cancelar saldo sintético",ct);
        html=await Get(reader,longUrl);Assert.Contains("CANCELADO",html);await Preview("document-canceled",html);await Pdf(longUrl,"document-canceled");
        var readerId=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.usuarios WHERE login='APPROVAL.READER'");
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes='{}' WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=readerId,Branch=branch});
        using(var r=await reader.GetAsync(url+"&handler=Pdf"))Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['compras.consultar'] WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=readerId,Branch=branch});
    }
}

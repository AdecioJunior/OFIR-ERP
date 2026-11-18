using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Ofir.Tests;

internal static class StockActionsHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid otherBranch,Guid readerId,Guid product,Guid depot)
    {
        var context=$"empresaId={company}&estabelecimentoId={branch}";
        var list="/reservas?"+context;
        var create=list+"&acao=reservar";
        using(var denied=await reader.GetAsync(create)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("""
            UPDATE infra.acessos SET permissoes=permissoes||ARRAY['estoque.reservar','estoque.estornar']
            WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch
            """,new {Branch=branch});
        var createHtml=await GetAsync(admin,create);
        var command=Command(createHtml,"6","Reserva reunião");
        command["Input.Reference"]="REUNIAO-TESTE";
        command["Input.DepositoId"]=depot.ToString();command["Input.ProdutoId"]=product.ToString();
        using(var noCsrf=await admin.PostAsync(create+"&handler=Confirm",Form(command.Where(k=>k.Key!="__RequestVerificationToken")) )) Assert.Equal(HttpStatusCode.BadRequest,noCsrf.StatusCode);
        using(var created=await admin.PostAsync(create+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,created.StatusCode);
        using(var duplicate=await admin.PostAsync(create+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,duplicate.StatusCode);
        var reservation=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.reservas WHERE empresa_id=@Company AND referencia='REUNIAO-TESTE'",new {Company=company});
        Assert.Equal(6m,await ReservedAsync());
        Assert.DoesNotContain("REUNIAO-TESTE",await GetAsync(reader,list));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['estoque.consultar','estoque.reservar','estoque.movimentar'] WHERE usuario_id=@Reader AND estabelecimento_id=@Branch",new {Reader=readerId,Branch=branch});
        var consume=list+$"&acao=consumir&id={reservation}";
        using(var hidden=await reader.GetAsync(consume)) Assert.Equal(HttpStatusCode.NotFound,hidden.StatusCode);
        var stolen=Command(createHtml,"1","Reserva alheia");
        stolen["__RequestVerificationToken"]=Field(await GetAsync(reader,list),"__RequestVerificationToken");
        using(var denied=await reader.PostAsync(consume+"&handler=Confirm",Form(stolen))) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['estoque.consultar'] WHERE usuario_id=@Reader AND estabelecimento_id=@Branch",new {Reader=readerId,Branch=branch});
        command=Command(await GetAsync(admin,consume),"2","Consumo demonstração");
        var consumeKey=Guid.Parse(command["Input.OperationId"]);
        using(var consumed=await admin.PostAsync(consume+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,consumed.StatusCode);
        using(var duplicate=await admin.PostAsync(consume+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,duplicate.StatusCode);
        var movement=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.movimentos WHERE operacao_id=@Key",new {Key=consumeKey});
        Assert.Equal(4m,await ReservedAsync());
        var detail="/movimento?"+context+$"&id={movement}";
        var reverse=detail+"&estornar=true";
        var readDetail=WebUtility.HtmlDecode(await GetAsync(reader,detail));
        Assert.Contains("Detalhes da movimentação",readDetail);
        Assert.DoesNotContain("estornar=true",readDetail);
        using(var denied=await reader.GetAsync(reverse)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        command=Command(await GetAsync(admin,reverse),"1","Estorno consumo demonstração");
        var undoKey=Guid.Parse(command["Input.OperationId"]);
        using(var undone=await admin.PostAsync(reverse+"&handler=Reverse",Form(command))) Assert.Equal(HttpStatusCode.Redirect,undone.StatusCode);
        using(var duplicate=await admin.PostAsync(reverse+"&handler=Reverse",Form(command))) Assert.Equal(HttpStatusCode.Redirect,duplicate.StatusCode);
        Assert.Equal(5m,await ReservedAsync());
        Assert.Equal(movement,await owner.QuerySingleAsync<Guid>("SELECT movimento_origem_id FROM est.movimentos WHERE operacao_id=@Key",new {Key=undoKey}));
        var details=WebUtility.HtmlDecode(await GetAsync(admin,detail));
        Assert.Contains("Estornos vinculados",details);Assert.Contains("Estorno consumo demonstração",details);
        var excessive=Command(await GetAsync(admin,reverse),"2","Exceder origem");
        using(var denied=await admin.PostAsync(reverse+"&handler=Reverse",Form(excessive)))
        {
            Assert.Equal(HttpStatusCode.OK,denied.StatusCode);
            var html=WebUtility.HtmlDecode(await denied.Content.ReadAsStringAsync());
            Assert.Contains("ultrapassa o saldo ainda estornável",html);
            Assert.Equal(excessive["Input.OperationId"],Field(html,"Input.OperationId"));
        }
        var release=list+$"&acao=liberar&id={reservation}";
        command=Command(await GetAsync(admin,release),"1","Liberação parcial demonstração");
        using(var released=await admin.PostAsync(release+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,released.StatusCode);
        using(var duplicate=await admin.PostAsync(release+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,duplicate.StatusCode);
        Assert.Equal(4m,await ReservedAsync());
        // Recuperação do formulário mantém inclusive a ação, o ID da reserva e a chave.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_http_reserva() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='ACTIONS.FAIL' THEN RAISE EXCEPTION 'Induced action failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_http_reserva BEFORE INSERT ON est.reserva_eventos FOR EACH ROW EXECUTE FUNCTION est.test_http_reserva();
            """);
        command=Command(await GetAsync(admin,consume),"1","ACTIONS.FAIL");
        using(var pending=await admin.PostAsync(consume+"&handler=Confirm",Form(command)))
        {
            Assert.Equal(HttpStatusCode.OK,pending.StatusCode);
            var html=WebUtility.HtmlDecode(await pending.Content.ReadAsStringAsync());
            Assert.Contains("Confirmação pendente",html);Assert.DoesNotContain("Cancelar e voltar",html);
            Assert.Equal(command["Input.OperationId"],Field(html,"Input.OperationId"));
            Assert.Equal(command["Input.Quantity"],Field(html,"Input.Quantity"));
        }
        Assert.Equal(4m,await ReservedAsync());
        await owner.ExecuteAsync("DROP TRIGGER test_http_reserva ON est.reserva_eventos;DROP FUNCTION est.test_http_reserva()");
        using(var retried=await admin.PostAsync(consume+"&handler=Confirm",Form(command))) Assert.Equal(HttpStatusCode.Redirect,retried.StatusCode);
        Assert.Equal(3m,await ReservedAsync());
        var stock="/estoque?"+context;
        var statement=WebUtility.HtmlDecode(await GetAsync(admin,stock));
        Assert.Contains("Detalhes</a>",statement);Assert.Contains("Estornar</a>",statement);
        using(var missing=await admin.GetAsync("/movimento?"+context+$"&id={Guid.NewGuid()}")) Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        using(var other=await reader.GetAsync($"/reservas?empresaId={company}&estabelecimentoId={otherBranch}")) Assert.Equal(HttpStatusCode.Forbidden,other.StatusCode);
        // A mesma aplicação suporta contas só de cadastros, sem liberar estoque à equipe.
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['cadastros.consultar','cadastros.gerir'] WHERE usuario_id=@Reader AND estabelecimento_id=@Branch",new {Reader=readerId,Branch=branch});
        using(var catalogs=await reader.GetAsync("/cadastros?"+context)) Assert.Equal(HttpStatusCode.OK,catalogs.StatusCode);
        using(var denied=await reader.GetAsync(list)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var denied=await reader.GetAsync(stock)) Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await CaptureAsync(admin,list,"reservas");
        await CaptureAsync(admin,detail,"movimento-detalhes");
        await CaptureAsync(admin,reverse,"movimento-estorno");
        await CaptureAsync(admin,stock,"estoque-erp033");
        async Task<decimal> ReservedAsync()=>await owner.QuerySingleAsync<decimal>("SELECT saldo_reservado FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND produto_id=@Product",new {Company=company,Depot=depot,Product=product});
    }

    private static FormUrlEncodedContent Form(IEnumerable<KeyValuePair<string,string>> values)=>new(values);
    private static Dictionary<string,string> Command(string html,string quantity,string reason)=>new() {
        ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),
        ["Input.Quantity"]=quantity,["Input.Reason"]=reason
    };
    private static string Field(string html,string name)
    {
        var match=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");
        Assert.True(match.Success,$"Campo ausente: {name}");return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
    private static async Task<string> GetAsync(HttpClient client,string url)
    {
        using var response=await client.GetAsync(url);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
    private static async Task CaptureAsync(HttpClient client,string url,string name)
    {
        var directory=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
        if(string.IsNullOrEmpty(directory)) return;
        if(!Path.IsPathFullyQualified(directory)) throw new InvalidOperationException("Diretório de prévias deve ser absoluto.");
        Directory.CreateDirectory(directory);
        var html=(await GetAsync(client,url)).Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">");
        html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");
        await File.WriteAllTextAsync(Path.Combine(directory,name+".html"),html,new UTF8Encoding(false));
    }
}

using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
namespace Ofir.Tests;
internal static class PcpHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid other,Guid product,Guid plan,Guid station,Guid depot)
    {
        var context=$"empresaId={company}&estabelecimentoId={branch}";var root="/producao/demandas?"+context;var configuration="/producao/pcp/configuracao?"+context;
        static string Field(string html,string name){var match=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(match.Success,name);return WebUtility.HtmlDecode(match.Groups[1].Value);}
        async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"PCP GET: {r.StatusCode} {url}");return html;}
        async Task<string> Post(string url,Dictionary<string,string> data,bool redirect=true){using var r=await admin.PostAsync(url,new FormUrlEncodedContent(data));var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==(redirect?HttpStatusCode.Redirect:HttpStatusCode.OK),$"PCP POST: {r.StatusCode}: {string.Join(";",Regex.Matches(html,"<li>([^<]*)</li>").Select(x=>WebUtility.HtmlDecode(x.Groups[1].Value)))}");return redirect?r.Headers.Location!.OriginalString:html;}
        var page=await Get(admin,root);Assert.Contains("Carteira de produ",WebUtility.HtmlDecode(page));Assert.DoesNotContain("name=\"Input.Reference\"",page);
        using(var denied=await reader.GetAsync(root+"&acao=Nova"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var denied=await admin.GetAsync($"/producao/demandas?empresaId={company}&estabelecimentoId={other}"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        page=await Get(admin,root+"&acao=Nova");var demandKey=Field(page,"Input.OperationId");
        var create=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Salvar",["Input.OperationId"]=demandKey,["Input.Reference"]="PCP.HTTP",["Input.ProdutoId"]=product.ToString(),["Input.Quantity"]="1",["Input.Desejada"]="2026-11-23",["Input.Priority"]="1",["Input.Version"]="0"};
        using(var csrf=await admin.PostAsync(root+"&acao=Nova",new FormUrlEncodedContent(create.Where(x=>x.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        var details=await Post(root+"&acao=Nova",create);Assert.Equal(details,await Post(root+"&acao=Nova",create));
        var demand=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.demandas WHERE empresa_id=@Company AND referencia='PCP.HTTP'",new{Company=company});
        var prepareMissing=root+"&id="+demand+"&acao=Planejar&roteiroId="+plan;var missingPage=await Get(admin,prepareMissing);
        Assert.Contains("data-planning-setup",missingPage);Assert.Contains("Configurar calendário",WebUtility.HtmlDecode(missingPage));Assert.Contains("Configurar tempo",WebUtility.HtmlDecode(missingPage));
        var missingFields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(missingPage,"__RequestVerificationToken"),["command"]="Programar",["Input.OperationId"]=Field(missingPage,"Input.OperationId"),["Input.Version"]="1",["Input.ScheduleVersion"]="0"};
        var missingSequences=(await owner.QueryAsync<int>("SELECT sequencia FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Plan ORDER BY sequencia",new{Company=company,Plan=plan})).ToArray();
        for(var i=0;i<missingSequences.Length;i++){missingFields[$"Input.Stages[{i}].Sequence"]=missingSequences[i].ToString();missingFields[$"Input.Stages[{i}].Day"]="2026-11-24";}
        var blocked=await Post(prepareMissing,missingFields,false);Assert.DoesNotContain("PCP.HTTP, etapa",WebUtility.HtmlDecode(blocked));Assert.Contains("indicados na tabela",WebUtility.HtmlDecode(blocked));Assert.Contains(missingFields["Input.OperationId"],blocked);Assert.Contains("2026-11-24",blocked);
        using(var fragment=await admin.GetAsync(prepareMissing+"&handler=PlanningSetup")){Assert.Equal(HttpStatusCode.OK,fragment.StatusCode);Assert.True(fragment.Headers.CacheControl?.NoStore);var content=await fragment.Content.ReadAsStringAsync();Assert.Contains("data-planning-setup",content);Assert.DoesNotContain("<html",content);Assert.DoesNotContain("name=\"Input.OperationId\"",content);}
        using(var denied=await reader.GetAsync(prepareMissing+"&handler=PlanningSetup"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var calendar=configuration+"&postoId="+station;page=await Get(admin,calendar);Assert.Contains("Calendário ausente",WebUtility.HtmlDecode(page));
        page=await Get(admin,calendar+"&editar=true");var cal=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Calendario",["Input.Version"]="0",["Input.Fuso"]="America/Sao_Paulo",["Input.Ativo"]="true"};for(var i=0;i<7;i++)cal[$"Input.Semana[{i}]"]=i==1?"08:00-12:00;13:00-17:00":"";await Post(calendar+"&editar=true",cal);
        var times=configuration+"&roteiroId="+plan;page=await Get(admin,times);var sequences=(await owner.QueryAsync<int>("SELECT sequencia FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Plan ORDER BY sequencia",new{Company=company,Plan=plan})).ToArray();
        foreach(var sequence in sequences){var editTime=times+"&editar=true&ocorrencia="+sequence;page=await Get(admin,editTime);await Post(editTime,new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Tempos",["Tempos[0].Sequence"]=sequence.ToString(),["Tempos[0].Version"]="0",["Tempos[0].Preparacao"]="30",["Tempos[0].Execucao"]="1",["Tempos[0].Modalidade"]="U",["Tempos[0].BaseLote"]="1"});}
        var planning=root+"&id="+demand+"&acao=Planejar&roteiroId="+plan;page=await Get(admin,planning);
        Assert.DoesNotContain("Pesquisar roteiro do produto",page);Assert.Contains("data-lookup-kind=\"pcp-plan\"",page);
        var lookup=$"/api/v1/selections/pcp-plan?{context}&scope=production&parent={product}&id={plan}";
        using(var response=await admin.GetAsync(lookup)){Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);Assert.Contains(plan.ToString(),await response.Content.ReadAsStringAsync());}
        using(var denied=await admin.GetAsync(lookup.Replace("scope=production","scope=stock")))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var wrongProduct=await admin.GetAsync(lookup.Replace(product.ToString(),Guid.NewGuid().ToString()))){Assert.Equal(HttpStatusCode.OK,wrongProduct.StatusCode);Assert.DoesNotContain(plan.ToString(),await wrongProduct.Content.ReadAsStringAsync());}
        var fields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Simular",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]="1",["Input.ScheduleVersion"]="0"};for(var i=0;i<sequences.Length;i++){fields[$"Input.Stages[{i}].Sequence"]=sequences[i].ToString();fields[$"Input.Stages[{i}].Day"]="2026-11-23";}
        var simulated=await Post(planning,fields,false);Assert.Contains("Carga diária nominal",WebUtility.HtmlDecode(simulated));Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.programacoes WHERE demanda_id=@Demand",new{Demand=demand}));
        fields["command"]="Programar";await Post(planning,fields);
        var releaseUrl=root+"&id="+demand+"&acao=Liberar";page=await Get(admin,releaseUrl);
        var release=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["command"]="Materiais",["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Version"]="1",["Input.ScheduleId"]=Field(page,"Input.ScheduleId"),["Input.Quantity"]="1",["Input.Reference"]="PCP.HTTP.OP",["Input.DepositoId"]=depot.ToString()};
        var materials=await Post(releaseUrl,release,false);Assert.Contains("Materiais consolidados",WebUtility.HtmlDecode(materials));Assert.Contains(release["Input.OperationId"],materials);
        release["command"]="Liberar";var orderUrl=await Post(releaseUrl,release);Assert.Equal(orderUrl,await Post(releaseUrl,release));Assert.Contains("/producao?",orderUrl);
        var receiptUrl=$"/api/v1/operacoes/status?{context}&kind=producao.demanda.liberar&key={release["Input.OperationId"]}&resource={demand}";var receipt=await Get(admin,receiptUrl);Assert.Contains("\"confirmed\":true",receipt);
        using(var denied=await reader.GetAsync(receiptUrl))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        Assert.Contains("Vinculada à OP",WebUtility.HtmlDecode(await Get(admin,details)));
        var previews=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(previews is not null)foreach(var (name,url) in new[]{("pcp-carteira",root),("pcp-carga",root+"&acao=Carga"),("pcp-calendario",calendar),("pcp-tempos",times)}){var html=Regex.Replace(await Get(admin,url),"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(previews,name+".html"),html);}
    }
}

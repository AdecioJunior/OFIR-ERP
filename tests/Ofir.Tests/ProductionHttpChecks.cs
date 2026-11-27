using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
namespace Ofir.Tests;
internal static class ProductionHttpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,HttpClient admin,HttpClient reader,Guid company,Guid branch,Guid other)
    {
        var context=$"empresaId={company}&estabelecimentoId={branch}";
        var root="/producao?"+context;
        using(var denied=await admin.GetAsync(root))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await owner.ExecuteAsync("""
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['producao.consultar','producao.gerir','producao.apontar','producao.estornar','estoque.qualidade'])) WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST') AND estabelecimento_id=@Branch;
            UPDATE infra.acessos SET permissoes=array_append(permissoes,'producao.consultar') WHERE usuario_id=(SELECT id FROM infra.usuarios WHERE login='HTTP.PERSON') AND estabelecimento_id=@Branch;
            """,new {Branch=branch});
        var actor=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.usuarios WHERE login='ADMIN.TEST'");
        var unit=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.unidades WHERE empresa_id=@Company AND codigo='HTTP.UN'",new {Company=company});
        var depot=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.depositos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND codigo='HTTP.D'",new {Company=company,Branch=branch});
        var raw=Guid.NewGuid();var product=Guid.NewGuid();var rawLot=Guid.NewGuid();var outputLot=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Raw,@Company,'PROD.HTTP.MP','Insumo de teste produção',@Unit),(@Product,@Company,'PROD.HTTP.PA','Produto de teste produção',@Unit);
            INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(@RawLot,@Company,@Raw,'SEM-LOTE','Padrão',true),(@OutputLot,@Company,@Product,'SEM-LOTE','Padrão',true);
            INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual) SELECT @Company,@Branch,@Depot,@Raw,@RawLot,id,20 FROM est.enderecos WHERE empresa_id=@Company AND deposito_id=@Depot AND padrao;
            INSERT INTO est.movimentos(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,tipo,quantidade,unidade_id,motivo,operacao_id,usuario_id) SELECT gen_random_uuid(),@Company,@Branch,@Depot,@Raw,@RawLot,id,'E',20,@Unit,'Entrada sintética produção HTTP',gen_random_uuid(),@Actor FROM est.enderecos WHERE empresa_id=@Company AND deposito_id=@Depot AND padrao;
            """,new {Company=company,Branch=branch,Raw=raw,Product=product,RawLot=rawLot,OutputLot=outputLot,Unit=unit,Depot=depot,Actor=actor});
        async Task<string> Get(HttpClient client,string url){using var r=await client.GetAsync(url);var html=await r.Content.ReadAsStringAsync();Assert.True(r.StatusCode==HttpStatusCode.OK,$"GET {new Uri(client.BaseAddress!,url).AbsolutePath}: {r.StatusCode}; {html.Split('\n')[0]}");return html;}
        static string Field(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert.True(m.Success,name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
        async Task<string> Post(string url,Dictionary<string,string> fields)
        {
            using var r=await admin.PostAsync(url,new FormUrlEncodedContent(fields));var html=await r.Content.ReadAsStringAsync();var messages=string.Join("; ",Regex.Matches(html,"<li>([^<]*)</li>").Select(m=>WebUtility.HtmlDecode(m.Groups[1].Value)));Assert.True(r.StatusCode==HttpStatusCode.Redirect,$"POST {new Uri(admin.BaseAddress!,url).AbsolutePath}: {r.StatusCode}; {messages}");return r.Headers.Location!.OriginalString;
        }
        async Task Preview(string name,string url,string? content=null){var target=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");if(target is null)return;var html=content??await Get(admin,url);html=Regex.Replace(html,"(<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*","$1");await File.WriteAllTextAsync(Path.Combine(target,name+".html"),html.Replace("<head>","<head><base href=\"http://127.0.0.1:5180/\">"));}
        var phases="/producao/cadastros?"+context+"&tipo=Fase";
        Assert.DoesNotContain("Input.Codigo",await Get(admin,phases));
        foreach(var (code,name) in new[]{("HTTP.1","Corte de demonstração"),("HTTP.2","Montagem final")}){
            var html=await Get(admin,phases+"&novo=true");await Post(phases+"&handler=Save",new(){["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.Codigo"]=code,["Input.Nome"]=name,["Input.Ativo"]="true",["Input.ControlaQuantidades"]=(code=="HTTP.2").ToString(),["Input.ExigeConsumo"]=(code=="HTTP.2").ToString(),["Input.GeraEntrada"]=(code=="HTTP.2").ToString(),["Input.ExigeQualidade"]=(code=="HTTP.2").ToString()});
        }
        var phase1=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.fases WHERE empresa_id=@Company AND codigo='HTTP.1'",new {Company=company});var phase2=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.fases WHERE empresa_id=@Company AND codigo='HTTP.2'",new {Company=company});
        var stations="/producao/cadastros?"+context+"&tipo=Posto";var page=await Get(admin,stations+"&novo=true");
        var stationFields=new List<KeyValuePair<string,string>>{new("__RequestVerificationToken",Field(page,"__RequestVerificationToken")),new("Input.Codigo","HTTP.P"),new("Input.Nome","Bancada de demonstração"),new("Input.Ativo","true"),new("Input.Fases",phase1.ToString()),new("Input.Fases",phase2.ToString())};
        using(var r=await admin.PostAsync(stations+"&handler=Save",new FormUrlEncodedContent(stationFields)))Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);
        var station=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.postos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND codigo='HTTP.P'",new {Company=company,Branch=branch});
        var plans="/producao/roteiros?"+context;page=await Get(admin,plans+"&novo=true");await Preview("producao-roteiro-novo",plans+"&novo=true");
        Assert.True(page.IndexOf("id=\"production-sequence\"",StringComparison.Ordinal)<page.IndexOf("<h2>Composição</h2>",StringComparison.Ordinal));
        var initialConsumption=Regex.Match(page,"<select[^>]*data-component-step[^>]*>[\\s\\S]*?</select>").Value;
        Assert.NotEmpty(initialConsumption);Assert.DoesNotContain("value=\"10\"",initialConsumption);
        Assert.Contains("data-consumption=\"true\"",page);
        await owner.ExecuteAsync("UPDATE prod.fases SET configurada=false WHERE id=@Phase",new {Phase=phase1});
        var unconfiguredPage=await Get(admin,plans+"&novo=true");
        Assert.Contains($"value=\"{phase1}\"",unconfiguredPage);Assert.DoesNotContain("Configurar controles",unconfiguredPage);Assert.DoesNotContain("Definir etapas da sequência",unconfiguredPage);
        var planFields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.ProdutoId"]=product.ToString(),["Input.Descricao"]="Processo demonstrativo HTTP",["Input.Components[0].ProdutoId"]=raw.ToString(),["Input.Components[0].PorUnidade"]="2",["Input.Components[0].Sequencia"]="20"};
        foreach(var (index,phase) in new[]{(0,phase1),(1,phase2)}){planFields[$"Input.Steps[{index}].Sequencia"]=((index+1)*10).ToString();planFields[$"Input.Steps[{index}].FaseId"]=phase.ToString();planFields[$"Input.Steps[{index}].PostoId"]=station.ToString();planFields[$"Input.Steps[{index}].ResponsavelId"]=actor.ToString();}
        var planUrl=await Post(plans+"&novo=true&handler=Save",planFields);var plan=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.roteiros WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product});page=await Get(admin,planUrl);
        await Post(planUrl+"&handler=Publish",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["version"]="1"});await Preview("producao-roteiro-detalhes",planUrl);
        using(var denied=await reader.GetAsync(root+"&novo=true"))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        // Um produto com roteiro anterior continua visível e oferece atualização sem liberar OP no fluxo antigo.
        await owner.ExecuteAsync("UPDATE prod.roteiros SET modelo_consumo=2 WHERE id=@Plan;UPDATE prod.fases SET configurada=false WHERE id=@Phase",new {Plan=plan,Phase=phase1});
        var previousChoice=await Get(admin,root+"&novo=true");Assert.Contains($"value=\"{plan}\"",previousChoice);Assert.Contains("Atualizar roteiro",previousChoice);
        var previousDetails=WebUtility.HtmlDecode(await Get(admin,root+"&novo=true&RoteiroId="+plan));
        Assert.Contains("PROD.HTTP.PA",previousDetails);Assert.Contains("Preparar nova versão deste roteiro",previousDetails);Assert.DoesNotContain("Confirme os controles destas fases",previousDetails);Assert.DoesNotContain("name=\"Input.Quantity\"",previousDetails);
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.ordens WHERE empresa_id=@Company AND roteiro_id=@Plan",new {Company=company,Plan=plan}));
        await owner.ExecuteAsync("UPDATE prod.roteiros SET modelo_consumo=3 WHERE id=@Plan;UPDATE prod.fases SET configurada=true WHERE id=@Phase",new {Plan=plan,Phase=phase1});
        page=await Get(admin,root+"&novo=true&RoteiroId="+plan);await Preview("producao-ordem-nova",root+"&novo=true&RoteiroId="+plan);
        var reviewUrl=root+"&novo=true&RoteiroId="+plan+"&handler=ReviewMaterials";
        var reviewKey=Field(page,"Input.OperationId");
        var panelUrl=root+"&novo=true&RoteiroId="+plan+"&handler=MaterialStock&material="+raw;
        using(var response=await admin.GetAsync(panelUrl)){
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);var json=await response.Content.ReadAsStringAsync();using var data=System.Text.Json.JsonDocument.Parse(json);
            Assert.Contains("PROD.HTTP.MP",data.RootElement.GetProperty("product").GetString());
            Assert.Equal("20",data.RootElement.GetProperty("positions")[0].GetProperty("available").GetString());
            var entryUrl=data.RootElement.GetProperty("entryUrl").GetString()!;var entryPage=await Get(admin,entryUrl);
            Assert.Contains("Voltar à OP",entryPage);Assert.Contains("support-work.js",entryPage);
            Assert.Contains(Regex.Matches(entryPage,"<option[^>]*>").Select(m=>m.Value),option=>option.Contains(raw.ToString())&&option.Contains("selected="));
            var target=Environment.GetEnvironmentVariable("OFIR_PREVIEW_DIRECTORY");
            if(target is not null){await File.WriteAllTextAsync(Path.Combine(target,"producao-painel-estoque.json"),json);await Preview("producao-apoio-entrada",entryUrl,entryPage);}
        }
        using(var denied=await reader.GetAsync(panelUrl))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var unrelated=await admin.GetAsync(panelUrl.Replace(raw.ToString(),product.ToString())))Assert.Equal(HttpStatusCode.NotFound,unrelated.StatusCode);
        using(var external=await admin.GetAsync("/estoque?"+context+"&nova=true&ReturnUrl=https%3A%2F%2Fexample.com"))Assert.Equal(HttpStatusCode.BadRequest,external.StatusCode);
        using(var request=new HttpRequestMessage(HttpMethod.Post,reviewUrl)){
            request.Headers.Add("X-Requested-With","XMLHttpRequest");request.Content=new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=reviewKey,["Input.RoteiroId"]=plan.ToString(),["Input.Quantity"]="300"});
            using var response=await admin.SendAsync(request);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var fragment=await response.Content.ReadAsStringAsync();Assert.Contains("data-material-review",fragment);Assert.DoesNotContain("<html",fragment);Assert.DoesNotContain("name=\"Input.OperationId\"",fragment);
        }
        using(var response=await admin.PostAsync(reviewUrl,new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=reviewKey,["Input.RoteiroId"]=plan.ToString(),["Input.Quantity"]="0"}))){
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("Informe a quantidade que pretende produzir",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
        using(var response=await admin.PostAsync(reviewUrl,new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=reviewKey,["Input.RoteiroId"]=plan.ToString(),["Input.Quantity"]="300"}))){
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);var reviewed=await response.Content.ReadAsStringAsync();var text=WebUtility.HtmlDecode(reviewed);
            Assert.Contains("Faltam materiais para liberar esta quantidade",text);Assert.Contains("PROD.HTTP.MP",text);Assert.Contains("600 HTTP.UN",text);Assert.Contains("580 HTTP.UN",text);
            Assert.Equal(reviewKey,Field(reviewed,"Input.OperationId"));Assert.Contains("Como prosseguir",text);await Preview("producao-conferencia-insuficiente",reviewUrl,reviewed);
        }
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.ordens WHERE empresa_id=@Company AND roteiro_id=@Plan",new {Company=company,Plan=plan}));
        Assert.Equal(0m,await owner.QuerySingleAsync<decimal>("SELECT saldo_reservado FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw",new {Company=company,Raw=raw}));
        var failedKey=Guid.NewGuid().ToString();
        using(var response=await admin.PostAsync(root+"&novo=true&handler=Confirm",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=failedKey,["Input.RoteiroId"]=plan.ToString(),["Input.Reference"]="OP.HTTP.SEM.SALDO",["Input.Quantity"]="300",["Input.DepositoId"]=depot.ToString()}))){
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);var failed=await response.Content.ReadAsStringAsync();var text=WebUtility.HtmlDecode(failed);
            Assert.Contains("A ordem não foi liberada",text);Assert.Contains("580 HTTP.UN",text);Assert.Equal(failedKey,Field(failed,"Input.OperationId"));await Preview("producao-falta-material",root,failed);
        }
        var create=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.RoteiroId"]=plan.ToString(),["Input.Reference"]="OP.HTTP",["Input.Quantity"]="2",["Input.DepositoId"]=depot.ToString(),["Input.Reason"]="Liberação da ordem"};
        using(var csrf=await admin.PostAsync(root+"&novo=true&handler=Confirm",new FormUrlEncodedContent(create.Where(p=>p.Key!="__RequestVerificationToken"))))Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);
        var orderUrl=await Post(root+"&novo=true&handler=Confirm",create);await Post(root+"&novo=true&handler=Confirm",create);page=await Get(admin,orderUrl);Assert.Contains(create["Input.OperationId"],page);
        var id=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.ordens WHERE empresa_id=@Company AND referencia='OP.HTTP'",new {Company=company});
        var steps=(await owner.QueryAsync<Guid>("SELECT id FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Id ORDER BY sequencia",new {Company=company,Id=id})).ToArray();
        var home=await Get(admin,"/?"+context);Assert.Contains("OP.HTTP",home);Assert.Contains("data-dashboard-toggle=\"mine\"",home);await Preview("producao-painel","/?"+context);await Preview("producao-ordem-liberada",orderUrl);
        await Preview("producao-fase-nova",phases+"&novo=true");await Preview("producao-posto-novo",stations+"&novo=true");
        Assert.Contains("data-field-help",await Get(admin,phases+"&novo=true"));Assert.Contains("data-field-help",await Get(admin,stations+"&novo=true"));
        async Task Confirm(string action,Guid step,bool final=false){var url=orderUrl+"&acao="+action+"&etapaId="+step;var html=await Get(admin,url);var f=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken"),["Input.OperationId"]=Field(html,"Input.OperationId"),["Input.Reason"]=""};if(action=="Apontar")f["Input.Quantity"]="2";if(final){f["Input.Perdas"]="0.5";f["Input.MotivoPerda"]="Refugo final HTTP";f["Input.Materials[0].ProdutoId"]=raw.ToString();f["Input.Materials[0].DepositoId"]=depot.ToString();f["Input.Materials[0].Quantidade"]="4";await Preview("producao-apontar-final",url);}await Post(url+"&handler=Confirm",f);}
        await Confirm("Iniciar",steps[0]);
        var noConsumption=await Get(admin,orderUrl+"&acao=Apontar&etapaId="+steps[0]);Assert.DoesNotContain("Consumos desta fase",noConsumption);Assert.DoesNotContain("Input.LiberarRestante",noConsumption);Assert.Contains("Observa",noConsumption);await Preview("producao-sem-consumo",orderUrl+"&acao=Apontar&etapaId="+steps[0]);
        Assert.DoesNotContain("name=\"Input.Quantity\"",noConsumption);Assert.Contains("Concluir fase",WebUtility.HtmlDecode(noConsumption));
        Assert.Contains("Concluir fase",WebUtility.HtmlDecode(await Get(admin,orderUrl)));
        var completeUrl=orderUrl+"&acao=Apontar&etapaId="+steps[0];
        var completeFields=new Dictionary<string,string>{["__RequestVerificationToken"]=Field(noConsumption,"__RequestVerificationToken"),["Input.OperationId"]=Field(noConsumption,"Input.OperationId"),["Input.Reason"]=""};
        using(var denied=await reader.GetAsync(completeUrl))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Post(completeUrl+"&handler=Confirm",completeFields);await Post(completeUrl+"&handler=Confirm",completeFields);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.apontamentos WHERE empresa_id=@Company AND ordem_id=@Order AND etapa_id=@Step",new {Company=company,Order=id,Step=steps[0]}));
        Assert.Equal(20m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw",new {Company=company,Raw=raw}));
        await Confirm("Iniciar",steps[1]);
        var reserveUrl=orderUrl+"&acao=Empenhar&etapaId="+steps[1];page=await Get(admin,reserveUrl);await Preview("producao-empenhar-materiais",reserveUrl);
        await Post(reserveUrl+"&handler=Confirm",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Reason"]="Empenho da fase HTTP",["Input.Materials[0].ProdutoId"]=raw.ToString(),["Input.Materials[0].DepositoId"]=depot.ToString(),["Input.Materials[0].Quantidade"]="1"});
        Assert.Equal(5m,await owner.QuerySingleAsync<decimal>("SELECT sum(aberta) FROM est.empenhos_producao WHERE empresa_id=@Company AND ordem_id=@Order",new {Company=company,Order=id}));
        using(var denied=await reader.GetAsync(reserveUrl))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Preview("producao-consumo-real",orderUrl+"&acao=Apontar&etapaId="+steps[1]);
        await Confirm("Apontar",steps[1],true);
        page=WebUtility.HtmlDecode(await Get(admin,orderUrl));Assert.Contains("Concluída",page);Assert.Contains("PROD.HTTP.MP",page);Assert.Contains("Rastreabilidade dos lotes",page);
        await Preview("producao-ordem-concluida",orderUrl);await Preview("producao-fases",phases);await Preview("producao-postos",stations);
        using(var wrong=await reader.GetAsync($"/producao?empresaId={company}&estabelecimentoId={other}&id={id}"))Assert.Equal(HttpStatusCode.Forbidden,wrong.StatusCode);
        var report=await owner.QuerySingleAsync<Guid>("SELECT id FROM prod.apontamentos WHERE empresa_id=@Company AND ordem_id=@Id AND etapa_id=@Step",new {Company=company,Id=id,Step=steps[1]});
        var qualityUrl=orderUrl+"&acao=Qualidade&apontamentoId="+report;page=await Get(admin,qualityUrl);
        Assert.Contains("Quantidade aprovada nesta avaliação",WebUtility.HtmlDecode(page));
        using(var denied=await reader.GetAsync(qualityUrl))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Post(qualityUrl+"&handler=Confirm",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Quantity"]="1",["Input.Reason"]="Inspeção parcial HTTP"});
        Assert.Equal(0.5m,await owner.QuerySingleAsync<decimal>("SELECT saldo_bloqueado FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product}));
        await Preview("producao-qualidade",orderUrl);await Preview("producao-qualidade-aprovar",qualityUrl);
        var reverseUrl=orderUrl+"&acao=Estornar&apontamentoId="+report;page=await Get(admin,reverseUrl);await Post(reverseUrl+"&handler=Confirm",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Reason"]="Estorno sintético HTTP"});
        Assert.Equal(0m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product}));Assert.Equal(20m,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=raw}));
        var cancelUrl=orderUrl+"&acao=Cancelar";page=await Get(admin,cancelUrl);await Preview("producao-cancelar",cancelUrl);
        await Post(cancelUrl+"&handler=Confirm",new(){["__RequestVerificationToken"]=Field(page,"__RequestVerificationToken"),["Input.OperationId"]=Field(page,"Input.OperationId"),["Input.Reason"]="Cancelamento de teste HTTP"});
        Assert.Contains("Cancelada",WebUtility.HtmlDecode(await Get(admin,orderUrl)));
        Assert.Equal(0m,await owner.QuerySingleAsync<decimal>("SELECT sum(aberta) FROM est.empenhos_producao WHERE empresa_id=@Company AND ordem_id=@Order",new {Company=company,Order=id}));
        await PcpHttpChecks.VerifyAsync(owner,admin,reader,company,branch,other,product,plan,station,depot);
        await PurchaseHttpChecks.VerifyAsync(owner,admin,reader,company,branch,other,product,depot);
    }
}

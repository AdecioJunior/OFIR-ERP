using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionCatalogService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public async Task<IReadOnlyList<PhaseRow>> PhasesAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,ProductionSearch? search=null)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<PhaseRow>(new CommandDefinition("SELECT id,codigo,nome,ativo,versao,configurada,exige_consumo AS ExigeConsumo,controla_quantidades AS ControlaQuantidades,gera_entrada AS GeraEntrada,exige_qualidade AS ExigeQualidade FROM prod.fases WHERE empresa_id=@Company AND (@Id IS NULL OR id=@Id) AND (NOT @ActiveOnly OR ativo) AND (@Text IS NULL OR strpos(lower(codigo||' '||nome),lower(@Text))>0) ORDER BY (id=ANY(@Selected)) DESC,codigo,id OFFSET @Offset LIMIT @Limit",SearchArgs(company,branch,search),cancellationToken:ct))).AsList();
    }
    public Task<Guid> SavePhaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid? id,string code,string name,bool active,long version,CancellationToken ct,PhaseSettings? settings=null)
    {
        code=ProductionRules.Text(code,20,"código");name=ProductionRules.Text(name,120,"nome");
        if(settings is {ExigeQualidade:true,GeraEntrada:false})throw new CatalogValidationException("Aprovação de qualidade exige entrada de produto nesta fase.");
        return transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.fase.salvar",async(s,token)=>{
            var result=id??Guid.NewGuid();
            var sql=id is null?"INSERT INTO prod.fases(id,empresa_id,codigo,nome,ativo) VALUES(@Id,@Company,@Code,@Name,@Active)":"UPDATE prod.fases SET codigo=@Code,nome=@Name,ativo=@Active,versao=versao+1 WHERE empresa_id=@Company AND id=@Id AND versao=@Version";
            if(await s.Connection.ExecuteAsync(new CommandDefinition(sql,new {Id=result,Company=company,Code=code,Name=name,Active=active,Version=version},s.Transaction,cancellationToken:token))!=1)throw new CatalogConflictException();
            if(settings is not null)await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.fases SET configurada=true,exige_consumo=@ExigeConsumo,controla_quantidades=@ControlaQuantidades,gera_entrada=@GeraEntrada,exige_qualidade=@ExigeQualidade WHERE empresa_id=@Company AND id=@Id",new {Company=company,Id=result,settings.ExigeConsumo,settings.ControlaQuantidades,settings.GeraEntrada,settings.ExigeQualidade},s.Transaction,cancellationToken:token));return result;
        },ct,new AuditMetadata(TargetId:id,Version:version,Active:active));
    }
    public async Task<IReadOnlyList<StationRow>> StationsAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,ProductionSearch? search=null)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<StationRow>(new CommandDefinition("SELECT p.id,p.codigo,p.nome,p.ativo,p.versao,ARRAY(SELECT f.fase_id FROM prod.posto_fases f WHERE f.empresa_id=p.empresa_id AND f.posto_id=p.id ORDER BY f.fase_id) AS Fases FROM prod.postos p WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND (@Id IS NULL OR p.id=@Id) AND (NOT @ActiveOnly OR p.ativo) AND (@Text IS NULL OR strpos(lower(p.codigo||' '||p.nome),lower(@Text))>0) AND (@Phase IS NULL OR EXISTS(SELECT 1 FROM prod.posto_fases allowed WHERE allowed.empresa_id=p.empresa_id AND allowed.posto_id=p.id AND allowed.fase_id=@Phase)) ORDER BY (p.id=ANY(@Selected)) DESC,p.codigo,p.id OFFSET @Offset LIMIT @Limit",SearchArgs(company,branch,search),cancellationToken:ct))).AsList();
    }
    public Task<Guid> SaveStationAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid? id,string code,string name,bool active,long version,Guid[] phases,CancellationToken ct)
    {
        code=ProductionRules.Text(code,20,"código");name=ProductionRules.Text(name,120,"nome");phases=phases.Distinct().Order().ToArray();if(phases.Length is <1 or >100)throw new CatalogValidationException("Selecione de uma a cem fases habilitadas para o posto.");
        return transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.posto.salvar",async(s,token)=>{
            var result=id??Guid.NewGuid();
            var found=(await s.Connection.QueryAsync<Guid>(new CommandDefinition("SELECT id FROM prod.fases WHERE empresa_id=@Company AND id=ANY(@Phases) AND ativo ORDER BY id FOR SHARE",new {Company=company,Phases=phases},s.Transaction,cancellationToken:token))).Count();
            if(found!=phases.Length)throw new CatalogValidationException("Selecione fases ativas da mesma empresa.");
            var sql=id is null?"INSERT INTO prod.postos(id,empresa_id,estabelecimento_id,codigo,nome,ativo) VALUES(@Id,@Company,@Branch,@Code,@Name,@Active)":"UPDATE prod.postos SET codigo=@Code,nome=@Name,ativo=@Active,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND versao=@Version";
            var args=new {Id=result,Company=company,Branch=branch,Code=code,Name=name,Active=active,Version=version,Phases=phases};
            if(await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token))!=1)throw new CatalogConflictException();
            await s.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM prod.posto_fases WHERE empresa_id=@Company AND posto_id=@Id AND NOT(fase_id=ANY(@Phases)); INSERT INTO prod.posto_fases(empresa_id,posto_id,fase_id) SELECT @Company,@Id,unnest(@Phases::uuid[]) ON CONFLICT DO NOTHING",args,s.Transaction,cancellationToken:token));return result;
        },ct,new AuditMetadata(TargetId:id,Version:version,Active:active));
    }
    public async Task<IReadOnlyList<ProductionOption>> PeopleAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,ProductionSearch? search=null)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<ProductionOption>(new CommandDefinition("SELECT u.id,u.nome AS Label FROM infra.usuarios u JOIN infra.acessos a ON a.usuario_id=u.id WHERE a.empresa_id=@Company AND a.estabelecimento_id=@Branch AND u.ativo AND NOT u.trocar_senha AND 'producao.apontar'=ANY(a.permissoes) AND (@Id IS NULL OR u.id=@Id) AND (@Text IS NULL OR strpos(lower(u.nome),lower(@Text))>0) ORDER BY (u.id=ANY(@Selected)) DESC,u.nome,u.id OFFSET @Offset LIMIT @Limit",SearchArgs(company,branch,search),cancellationToken:ct))).AsList();
    }
    public async Task<IReadOnlyList<PlanRow>> PlansAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,ProductionSearch? search=null)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<PlanRow>(new CommandDefinition(PlanSql+" AND (@Id IS NULL OR r.id=@Id) AND (NOT @PublishedOnly OR r.situacao='L') AND (CAST(@Product AS uuid) IS NULL OR r.produto_id=@Product) AND (NOT @ConfiguredOnly OR r.modelo_consumo=3) AND (@Text IS NULL OR strpos(lower(p.codigo||' '||p.nome||' '||r.descricao),lower(@Text))>0) ORDER BY (r.id=ANY(@Selected)) DESC,p.codigo,r.numero DESC,r.id OFFSET @Offset LIMIT @Limit",SearchArgs(company,branch,search),cancellationToken:ct))).AsList();
    }
    private static object SearchArgs(Guid company,Guid branch,ProductionSearch? search)
    {
        if(search is not null && (search.Page is <1 or >1000000 || search.Text?.Length>150 || search.Selected?.Length>500))throw new CatalogValidationException("Confira página e texto da busca.");
        var selected=search?.Selected?.Where(id=>id!=Guid.Empty).Distinct().ToArray()??[];
        return new{Company=company,Branch=branch,Id=search?.Id,Text=string.IsNullOrWhiteSpace(search?.Text)?null:search.Text.Trim(),
            ActiveOnly=search?.ActiveOnly??false,PublishedOnly=search?.PublishedOnly??false,Phase=search?.Phase,Product=search?.Product,ConfiguredOnly=search?.ConfiguredOnly??false,Selected=selected,Offset=search is null?0:(search.Page-1)*50,Limit=search is null || search.Selected is not null?50+selected.Length:51};
    }
    private const string PlanSql="SELECT r.id,r.produto_id AS ProdutoId,r.numero,r.descricao,p.codigo||' — '||p.nome AS Produto,r.situacao::text AS Situacao,r.versao,u.codigo AS Unidade,r.modelo_consumo AS ModeloConsumo FROM prod.roteiros r JOIN est.produtos p ON p.empresa_id=r.empresa_id AND p.id=r.produto_id JOIN est.unidades u ON u.empresa_id=r.empresa_id AND u.id=r.unidade_produto_id WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch";
    public async Task<PlanDetail?> PlanAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var args=new {Company=company,Branch=branch,Id=id};var row=await c.QuerySingleOrDefaultAsync<PlanRow>(new CommandDefinition(PlanSql+" AND r.id=@Id",args,tx,cancellationToken:ct));if(row is null)return null;
        var components=(await c.QueryAsync<PlanComponent>(new CommandDefinition("SELECT i.produto_id AS ProdutoId,i.unidade_id AS UnidadeId,p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,i.por_unidade AS PorUnidade,i.sequencia FROM prod.roteiro_insumos i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id WHERE i.empresa_id=@Company AND i.roteiro_id=@Id ORDER BY p.codigo",args,tx,cancellationToken:ct))).AsList();
        var steps=(await c.QueryAsync<PlanStep>(new CommandDefinition("SELECT e.sequencia,e.fase_id AS FaseId,e.posto_id AS PostoId,e.responsavel_id AS ResponsavelId,f.codigo||' — '||f.nome AS Fase,p.codigo||' — '||p.nome AS Posto,u.nome AS Responsavel,e.exige_consumo AS ExigeConsumo,e.controla_quantidades AS ControlaQuantidades,e.gera_entrada AS GeraEntrada,e.exige_qualidade AS ExigeQualidade FROM prod.roteiro_etapas e JOIN prod.fases f ON f.empresa_id=e.empresa_id AND f.id=e.fase_id JOIN prod.postos p ON p.empresa_id=e.empresa_id AND p.id=e.posto_id JOIN infra.usuarios u ON u.id=e.responsavel_id WHERE e.empresa_id=@Company AND e.roteiro_id=@Id ORDER BY e.sequencia",args,tx,cancellationToken:ct))).AsList();
        await tx.CommitAsync(ct);return new(row,components,steps);
    }
    public Task<Guid> SavePlanAsync(ClaimsPrincipal actor,Guid company,Guid branch,PlanInput input,CancellationToken ct,bool usePhaseSettings=false)
    {
        var description=ProductionRules.Text(input.Descricao,120,"descrição");
        if(input.Etapas.Count>0)input=input with {Insumos=input.Insumos.Select(i=>i.Sequencia==0?i with {Sequencia=input.Etapas.Max(e=>e.Sequencia)}:i).ToArray()};
        if(input.Insumos.Count is <1 or >100 || input.Etapas.Count is <1 or >100 || input.Insumos.Select(i=>(i.ProdutoId,i.Sequencia)).Distinct().Count()!=input.Insumos.Count || input.Etapas.Select(e=>e.Sequencia).Distinct().Count()!=input.Etapas.Count || input.Etapas.Any(e=>e.Sequencia<=0) || input.Insumos.Any(i=>i.ProdutoId==input.ProdutoId))throw new CatalogValidationException("Informe composição sem duplicar o próprio produto e etapas com sequências positivas e únicas (até 100 de cada).");
        foreach(var i in input.Insumos){ProductionRules.Quantity(i.PorUnidade);if(i.Sequencia!=0 && !input.Etapas.Any(e=>e.Sequencia==i.Sequencia))throw new CatalogValidationException("Selecione uma etapa do roteiro para cada insumo.");}
        return transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.roteiro.salvar",async(s,token)=>{
            await s.Connection.ExecuteAsync(new CommandDefinition("SELECT pg_advisory_xact_lock(hashtextextended(@Key,0))",new {Key=$"prod.recipe:{company}:{branch}:{input.ProdutoId}"},s.Transaction,cancellationToken:token));
            await s.Connection.QueryAsync<Guid>(new CommandDefinition("SELECT id FROM prod.fases WHERE empresa_id=@Company AND id=ANY(@Phases) ORDER BY id FOR SHARE",new {Company=company,Phases=input.Etapas.Select(e=>e.FaseId).Distinct().ToArray()},s.Transaction,cancellationToken:token));
            var configured=await s.Connection.QuerySingleAsync<int>(new CommandDefinition("SELECT count(*)::int FROM prod.fases WHERE empresa_id=@Company AND id=ANY(@Phases) AND configurada",new {Company=company,Phases=input.Etapas.Select(e=>e.FaseId).Distinct().ToArray()},s.Transaction,cancellationToken:token));
            var mode=usePhaseSettings || configured>0?3:2;
            var outputUnit=await ValidateProductAsync(s,company,input.ProdutoId,token);
            var id=input.Id??Guid.NewGuid();var args=new {Id=id,Company=company,Branch=branch,Product=input.ProdutoId,Description=description,Version=input.Versao,OutputUnit=outputUnit,Mode=mode};
            var sql=input.Id is null?"INSERT INTO prod.roteiros(id,empresa_id,estabelecimento_id,produto_id,unidade_produto_id,numero,descricao,modelo_consumo) SELECT @Id,@Company,@Branch,@Product,@OutputUnit,coalesce(max(numero),0)+1,@Description,@Mode FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND produto_id=@Product":"UPDATE prod.roteiros SET modelo_consumo=@Mode,descricao=@Description,unidade_produto_id=@OutputUnit,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND produto_id=@Product AND situacao='D' AND versao=@Version";
            if(await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token))!=1)throw new CatalogConflictException();
            await s.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM prod.roteiro_insumos WHERE empresa_id=@Company AND roteiro_id=@Id; DELETE FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id",args,s.Transaction,cancellationToken:token));
            foreach(var e in input.Etapas.OrderBy(e=>e.Sequencia)) {
                await ValidateStepAsync(s,company,branch,e,token);
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.roteiro_etapas(id,empresa_id,estabelecimento_id,roteiro_id,sequencia,fase_id,posto_id,responsavel_id) VALUES(@Id,@Company,@Branch,@Plan,@Sequence,@Phase,@Station,@Person)",new {Id=Guid.NewGuid(),Company=company,Branch=branch,Plan=id,Sequence=e.Sequencia,Phase=e.FaseId,Station=e.PostoId,Person=e.ResponsavelId},s.Transaction,cancellationToken:token));
            }
            if(mode==3) {
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.roteiro_etapas e SET exige_consumo=f.exige_consumo,controla_quantidades=f.controla_quantidades,gera_entrada=f.gera_entrada,exige_qualidade=f.exige_qualidade FROM prod.fases f WHERE e.empresa_id=@Company AND e.roteiro_id=@Id AND f.empresa_id=e.empresa_id AND f.id=e.fase_id",args,s.Transaction,cancellationToken:token));
                if(await s.Connection.QuerySingleAsync<int>(new CommandDefinition("SELECT count(*)::int FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id AND gera_entrada",args,s.Transaction,cancellationToken:token))!=1)throw new CatalogValidationException("O roteiro deve ter exatamente uma fase que gera o produto acabado, evitando entrada duplicada.");
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT gera_entrada FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id ORDER BY sequencia DESC LIMIT 1",args,s.Transaction,cancellationToken:token)))throw new CatalogValidationException("Neste fluxo sequencial, a fase que gera produto acabado deve ser a última etapa.");
                foreach(var i in input.Insumos)if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT exige_consumo FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id AND sequencia=@Sequence",new {Company=company,Id=id,Sequence=i.Sequencia},s.Transaction,cancellationToken:token)))throw new CatalogValidationException("Associe materiais somente a fases que exigem apontamento de consumo.");
            }
            foreach(var i in input.Insumos.OrderBy(i=>i.ProdutoId)) {
                var unit=await ValidateProductAsync(s,company,i.ProdutoId,token);
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.roteiro_insumos(empresa_id,roteiro_id,produto_id,unidade_id,por_unidade,sequencia) VALUES(@Company,@Id,@Product,@Unit,@Quantity,@Sequence)",new {Company=company,Id=id,Product=i.ProdutoId,Unit=unit,Quantity=i.PorUnidade,Sequence=i.Sequencia==0?input.Etapas.Max(e=>e.Sequencia):i.Sequencia},s.Transaction,cancellationToken:token));
            }
            if(mode==3 && await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.roteiro_etapas e WHERE e.empresa_id=@Company AND e.roteiro_id=@Id AND e.exige_consumo AND NOT EXISTS(SELECT 1 FROM prod.roteiro_insumos i WHERE i.empresa_id=e.empresa_id AND i.roteiro_id=e.roteiro_id AND i.sequencia=e.sequencia))",args,s.Transaction,cancellationToken:token)))throw new CatalogValidationException("Informe os materiais previstos de cada fase que exige consumo.");
            return id;
        },ct,new AuditMetadata(TargetId:input.Id,Version:input.Versao,ParentId:input.ProdutoId));
    }
    public Task<Guid> PublishAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,CancellationToken ct)=>transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.roteiro.liberar",async(s,token)=>{
        var args=new {Company=company,Branch=branch,Id=id,Version=version};
        var product=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT produto_id FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND situacao='D' AND versao=@Version FOR UPDATE",args,s.Transaction,cancellationToken:token));if(product is null)throw new CatalogConflictException();
        var actualUnit=await ValidateProductAsync(s,company,product.Value,token);
        var plannedUnit=await s.Connection.QuerySingleAsync<Guid>(new CommandDefinition("SELECT unidade_produto_id FROM prod.roteiros WHERE empresa_id=@Company AND id=@Id",args,s.Transaction,cancellationToken:token));
        if(actualUnit!=plannedUnit)throw new CatalogValidationException("A unidade base do produto mudou. Confira e salve o rascunho antes de liberar.");
        var components=(await s.Connection.QueryAsync<ComponentInput>(new CommandDefinition("SELECT produto_id AS ProdutoId,por_unidade AS PorUnidade,sequencia FROM prod.roteiro_insumos WHERE empresa_id=@Company AND roteiro_id=@Id",args,s.Transaction,cancellationToken:token))).AsList();
        var steps=(await s.Connection.QueryAsync<StepInput>(new CommandDefinition("SELECT sequencia,fase_id AS FaseId,posto_id AS PostoId,responsavel_id AS ResponsavelId FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id ORDER BY sequencia",args,s.Transaction,cancellationToken:token))).AsList();
        if(components.Count==0 || steps.Count==0)throw new CatalogValidationException("Composição e roteiro devem ter ao menos um item/etapa.");
        foreach(var i in components)await ValidateProductAsync(s,company,i.ProdutoId,token);foreach(var e in steps)await ValidateStepAsync(s,company,branch,e,token);
        await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.roteiros SET situacao='L',versao=versao+1 WHERE empresa_id=@Company AND id=@Id",args,s.Transaction,cancellationToken:token));return id;
    },ct,new AuditMetadata(TargetId:id,Version:version));
    internal static async Task<Guid> ValidateProductAsync(DbSession s,Guid company,Guid product,CancellationToken ct)
    {
        var unit=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT p.unidade_id FROM est.produtos p JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id WHERE p.empresa_id=@Company AND p.id=@Product AND p.ativo AND u.ativo FOR SHARE OF p,u",new {Company=company,Product=product},s.Transaction,cancellationToken:ct));return unit??throw new CatalogValidationException("Produto e unidade base devem estar ativos e pertencer à empresa.");
    }
    internal static async Task ValidateStepAsync(DbSession s,Guid company,Guid branch,StepInput e,CancellationToken ct)
    {
        var id=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
            SELECT p.id FROM prod.postos p JOIN prod.posto_fases pf ON pf.empresa_id=p.empresa_id AND pf.posto_id=p.id
            JOIN prod.fases f ON f.empresa_id=pf.empresa_id AND f.id=pf.fase_id
            JOIN infra.acessos a ON a.empresa_id=p.empresa_id AND a.estabelecimento_id=p.estabelecimento_id AND a.usuario_id=@Person
            JOIN infra.usuarios u ON u.id=a.usuario_id
            WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND p.id=@Station AND f.id=@Phase AND p.ativo AND f.ativo AND u.ativo AND NOT u.trocar_senha AND 'producao.apontar'=ANY(a.permissoes)
            FOR SHARE OF p,pf,f,a,u
            """,new {Company=company,Branch=branch,Station=e.PostoId,Phase=e.FaseId,Person=e.ResponsavelId},s.Transaction,cancellationToken:ct));
        if(id is null)throw new CatalogValidationException("Cada fase exige posto ativo habilitado na unidade e responsável ativo com permissão de apontamento nessa unidade.");
    }
}

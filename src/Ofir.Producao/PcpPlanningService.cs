using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Ofir.Infrastructure;
using Ofir.Estoque;

namespace Ofir.Producao;
public sealed record StageDay(int Sequencia,DateOnly Dia);
public sealed record ScheduleInput(Guid DemandaId,long Versao,Guid RoteiroId,StageDay[] Etapas);
public sealed record ScheduledStage(int Sequencia,Guid PostoId,string Posto,DateOnly Dia,Guid? TempoId,Guid? CalendarioId,decimal? Minutos,string Memoria);
public sealed record ScheduleSnapshot(Guid DemandaId,long Versao,Guid RoteiroId,ScheduledStage[] Etapas);
public sealed record ScheduleRow(Guid Id,long Revisao,long DemandaVersao,Guid RoteiroId,string Dados)
{
    public ScheduleSnapshot Snapshot=>JsonSerializer.Deserialize<ScheduleSnapshot>(Dados)!;
}
public sealed record DailyLoad(Guid PostoId,string Posto,DateOnly Dia,string Fuso,int? Disponivel,decimal Comprometido,decimal Selecionado)
{
    public decimal? Saldo=>Disponivel-Comprometido-Selecionado;
}
public sealed record PcpSimulation(DateTime ConsultadaUtc,IReadOnlyList<DailyLoad> Dias,IReadOnlyList<ScheduleSnapshot> Memorias,IReadOnlyList<string> Pendencias,int OrdensNaoProgramadas)
{
    public bool Completa=>Pendencias.Count==0 && OrdensNaoProgramadas==0;
    public bool SemSobrecarga=>Completa && Dias.Count>0 && Dias.All(x=>x.Saldo>=0);
}
public sealed record PcpMaterial(Guid ProdutoId,string Produto,string Unidade,decimal Necessario,decimal Disponivel)
{
    public decimal Falta=>Math.Max(0,Necessario-Disponivel);
}
public sealed record PcpMaterials(DateTime ConsultadaUtc,IReadOnlyList<PcpMaterial> Materiais);
public sealed partial class PcpService
{
    internal static async Task<DemandRow> DemandAsync(DbSession s,Guid company,Guid branch,Guid id,bool locked,CancellationToken ct)=>
        await s.Connection.QuerySingleOrDefaultAsync<DemandRow>(new CommandDefinition(DemandSql+" AND d.id=@Id"+(locked?" FOR UPDATE OF d":""),new {Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    internal static async Task<ScheduleRow?> ScheduleAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>
        await s.Connection.QuerySingleOrDefaultAsync<ScheduleRow>(new CommandDefinition("SELECT id,revisao,demanda_versao AS DemandaVersao,roteiro_id AS RoteiroId,dados::text AS Dados FROM prod.programacoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND demanda_id=@Id ORDER BY revisao DESC LIMIT 1",new {Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct));
    public async Task<ScheduleRow?> ScheduleAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        await DemandAsync(new(c,tx),company,branch,id,false,ct);return await ScheduleAsync(new DbSession(c,tx),company,branch,id,ct);
    }
    internal static async Task<ScheduleSnapshot> BuildAsync(DbSession s,Guid company,Guid branch,ScheduleInput input,List<string> pending,CancellationToken ct)
    {
        var demand=await DemandAsync(s,company,branch,input.DemandaId,false,ct);
        if(demand.Situacao!="A" || demand.Versao!=input.Versao)throw new CatalogConflictException();
        if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Plan AND produto_id=@Product AND unidade_produto_id=@Unit AND situacao='L' AND modelo_consumo=3)",new {Company=company,Branch=branch,Plan=input.RoteiroId,Product=demand.ProdutoId,Unit=demand.UnidadeId},s.Transaction,cancellationToken:ct)))throw new CatalogValidationException("Selecione roteiro liberado do modelo 3 para o produto/unidade base da demanda.");
        var steps=(await s.Connection.QueryAsync<PlanningStep>(new CommandDefinition("""
            SELECT e.sequencia,e.posto_id AS PostoId,p.codigo||' — '||p.nome AS Posto,(p.ativo AND f.ativo) AS Ativo
            FROM prod.roteiro_etapas e JOIN prod.postos p ON p.empresa_id=e.empresa_id AND p.id=e.posto_id
            JOIN prod.fases f ON f.empresa_id=e.empresa_id AND f.id=e.fase_id
            WHERE e.empresa_id=@Company AND e.roteiro_id=@Plan ORDER BY e.sequencia
            """,new {Company=company,Plan=input.RoteiroId},s.Transaction,cancellationToken:ct))).AsList();
        if(steps.Count==0 || input.Etapas.Length!=steps.Count || input.Etapas.Select(x=>x.Sequencia).Distinct().Count()!=steps.Count || steps.Any(x=>!input.Etapas.Any(d=>d.Sequencia==x.Sequencia)))throw new CatalogValidationException("Informe o dia de cada ocorrência do roteiro, sem duplicidade.");
        DateOnly? previous=null;var stages=new List<ScheduledStage>();
        foreach(var step in steps){
            var day=input.Etapas.Single(x=>x.Sequencia==step.Sequencia).Dia;
            if(day.Year is <2000 or >2199 || previous>day)throw new CatalogValidationException("Dias devem respeitar a sequência do roteiro e estar entre 2000 e 2199.");previous=day;
            var calendar=await CurrentCalendarAsync(s,company,branch,step.PostoId,ct);
            var time=await s.Connection.QuerySingleOrDefaultAsync<TimeRevision>(new CommandDefinition("SELECT id,roteiro_id AS RoteiroId,sequencia,revisao,preparacao,execucao,modalidade::text AS Modalidade,base_lote AS BaseLote FROM prod.tempos WHERE empresa_id=@Company AND roteiro_id=@Plan AND sequencia=@Sequence ORDER BY revisao DESC LIMIT 1",new {Company=company,Plan=input.RoteiroId,Sequence=step.Sequencia},s.Transaction,cancellationToken:ct));
            if(!step.Ativo)pending.Add($"{demand.Referencia}, etapa {step.Sequencia}: fase/posto inativo.");
            if(calendar is null || !calendar.Ativo)pending.Add($"{demand.Referencia}, etapa {step.Sequencia}: calendário ausente/inativo.");
            if(time is null)pending.Add($"{demand.Referencia}, etapa {step.Sequencia}: tempo desconhecido.");
            var calculation=time is null?null:PcpRules.Duration(demand.Quantidade,time.Time);
            stages.Add(new(step.Sequencia,step.PostoId,step.Posto,day,time?.Id,calendar?.Id,calculation?.Minutos,calculation?.Memoria??"Tempo desconhecido"));
        }
        return new(demand.Id,demand.Versao,input.RoteiroId,stages.ToArray());
    }
    private sealed record PlanningStep(int Sequencia,Guid PostoId,string Posto,bool Ativo);
    public Task<Guid> SaveScheduleAsync(ClaimsPrincipal actor,Guid company,Guid branch,ScheduleInput input,long previous,CancellationToken ct)=>transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.programacao.revisar",async(s,t)=>{
        await DemandAsync(s,company,branch,input.DemandaId,true,t);
        var current=await ScheduleAsync(s,company,branch,input.DemandaId,t);if((current?.Revisao??0)!=previous)throw new CatalogConflictException();
        var pending=new List<string>();var snapshot=await BuildAsync(s,company,branch,input,pending,t);
        if(pending.Count>0)throw new CatalogValidationException("Configure os calendários, os tempos e eventuais fases/postos inativos indicados na tabela antes de salvar o planejamento.");var id=Guid.NewGuid();
        await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.programacoes(id,empresa_id,estabelecimento_id,demanda_id,revisao,demanda_versao,roteiro_id,dados) VALUES(@Id,@Company,@Branch,@Demand,@Revision,@Version,@Plan,CAST(@Data AS jsonb))",new {Id=id,Company=company,Branch=branch,Demand=input.DemandaId,Revision=previous+1,Version=input.Versao,Plan=input.RoteiroId,Data=JsonSerializer.Serialize(snapshot)},s.Transaction,cancellationToken:t));return id;
    },ct,new(TargetId:input.DemandaId,Version:previous));
    public async Task<PcpSimulation> SimulateAsync(ClaimsPrincipal actor,Guid company,Guid branch,ScheduleInput[] selection,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);ValidateSelection(selection);
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var pending=new List<string>();var selected=new List<ScheduleSnapshot>();foreach(var input in selection)selected.Add(await BuildAsync(s,company,branch,input,pending,ct));
        var existing=(await c.QueryAsync<SavedPlanning>(new CommandDefinition("""
            SELECT DISTINCT ON(p.demanda_id) p.demanda_id AS DemandaId,p.dados::text AS Dados,p.demanda_versao AS Versao,d.versao AS Atual,d.situacao::text AS Situacao
            FROM prod.programacoes p JOIN prod.demandas d ON d.empresa_id=p.empresa_id AND d.id=p.demanda_id
            LEFT JOIN prod.ordens o ON o.empresa_id=d.empresa_id AND o.id=d.ordem_id
            WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND d.situacao<>'X'
            AND (o.id IS NULL OR o.estado IN ('L','E')) AND NOT(p.demanda_id=ANY(@Selected))
            ORDER BY p.demanda_id,p.revisao DESC
            """,new {Company=company,Branch=branch,Selected=selection.Select(x=>x.DemandaId).ToArray()},tx,cancellationToken:ct))).AsList();
        var committed=existing.Select(x=>JsonSerializer.Deserialize<ScheduleSnapshot>(x.Dados)!).ToArray();
        foreach(var x in existing)if(x.Situacao=="A" && x.Versao!=x.Atual)pending.Add($"Demanda {x.DemandaId}: preparação desatualizada; recalcule explicitamente.");
        var all=selected.Concat(committed).ToArray();var days=new List<DailyLoad>();
        foreach(var group in all.SelectMany(x=>x.Etapas).GroupBy(x=>(x.PostoId,x.Dia)).OrderBy(x=>x.Key.Dia).ThenBy(x=>x.Key.PostoId)){
            var cal=await CurrentCalendarAsync(s,company,branch,group.Key.PostoId,ct);
            if(cal is null || !cal.Ativo)pending.Add($"Posto {group.First().Posto}: calendário ausente/inativo.");
            foreach(var stage in group){
                if(stage.CalendarioId!=cal?.Id)pending.Add($"Posto {stage.Posto}, {stage.Dia}: calendário revisado; carga histórica preservada, recalcule o plano.");
                if(stage.Minutos is null)pending.Add($"Posto {stage.Posto}: carga desconhecida.");
            }
            days.Add(new(group.Key.PostoId,group.First().Posto,group.Key.Dia,cal?.Fuso??"Não definido",cal is {Ativo:true}?PcpRules.Capacity(cal.Calendar,group.Key.Dia):null,
                committed.SelectMany(x=>x.Etapas).Where(x=>x.PostoId==group.Key.PostoId && x.Dia==group.Key.Dia).Sum(x=>x.Minutos??0),
                selected.SelectMany(x=>x.Etapas).Where(x=>x.PostoId==group.Key.PostoId && x.Dia==group.Key.Dia).Sum(x=>x.Minutos??0)));
        }
        var unknown=await c.QuerySingleAsync<int>(new CommandDefinition("SELECT count(*)::int FROM prod.ordens o WHERE o.empresa_id=@Company AND o.estabelecimento_id=@Branch AND o.estado IN ('L','E') AND NOT EXISTS(SELECT 1 FROM prod.demandas d JOIN prod.programacoes p ON p.empresa_id=d.empresa_id AND p.demanda_id=d.id WHERE d.empresa_id=o.empresa_id AND d.ordem_id=o.id)",new {Company=company,Branch=branch},tx,cancellationToken:ct));
        var instant=await c.QuerySingleAsync<DateTime>(new CommandDefinition("SELECT clock_timestamp()",transaction:tx,cancellationToken:ct));await tx.CommitAsync(ct);
        return new(instant,days,all,pending.Distinct().ToArray(),unknown);
    }
    private sealed record SavedPlanning(Guid DemandaId,string Dados,long Versao,long Atual,string Situacao);
    private static void ValidateSelection(ScheduleInput[] selection){if(selection.Length>100 || selection.Select(x=>x.DemandaId).Distinct().Count()!=selection.Length)throw new CatalogValidationException("Selecione até 100 demandas distintas.");}
    public async Task<PcpMaterials> MaterialsAsync(ClaimsPrincipal actor,Guid company,Guid branch,ScheduleInput[] selection,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.gerir",ct);ValidateSelection(selection);
        if(selection.Length==0)throw new CatalogValidationException("Selecione demandas para conferir materiais.");
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var needs=new List<PcpMaterial>();
        foreach(var input in selection){
            // Conferência independe de tempos/calendários, mas valida roteiro, unidade e versão da demanda.
            await BuildAsync(s,company,branch,input,[],ct);var demand=await DemandAsync(s,company,branch,input.DemandaId,false,ct);
            if(await c.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.roteiro_insumos i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id WHERE i.empresa_id=@Company AND i.roteiro_id=@Plan AND p.unidade_id<>i.unidade_id)",new{Company=company,Plan=input.RoteiroId},tx,cancellationToken:ct)))throw new CatalogValidationException("Unidade base de insumo alterada. Prepare nova versão do roteiro antes da conferência.");
            var components=await c.QueryAsync<MaterialFactor>(new CommandDefinition("SELECT i.produto_id AS ProdutoId,p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,sum(i.por_unidade) AS Fator FROM prod.roteiro_insumos i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id WHERE i.empresa_id=@Company AND i.roteiro_id=@Plan GROUP BY i.produto_id,p.codigo,p.nome,u.codigo",new {Company=company,Plan=input.RoteiroId},tx,cancellationToken:ct));
            foreach(var m in components){decimal quantity;try{quantity=checked(m.Fator*demand.Quantidade);}catch(OverflowException){throw new CatalogValidationException("Necessidade excede o limite.");}ProductionRules.Quantity(quantity);needs.Add(new(m.ProdutoId,m.Produto,m.Unidade,quantity,0));}
        }
        var balances=await new ProductionStockService().AvailabilityAsync(s,company,branch,needs.Select(x=>x.ProdutoId).Distinct().ToArray(),ct);
        var result=needs.GroupBy(x=>(x.ProdutoId,x.Produto,x.Unidade)).Select(g=>new PcpMaterial(g.Key.ProdutoId,g.Key.Produto,g.Key.Unidade,g.Sum(x=>x.Necessario),balances.SingleOrDefault(x=>x.ProdutoId==g.Key.ProdutoId)?.Disponivel??0)).ToArray();
        var instant=await c.QuerySingleAsync<DateTime>(new CommandDefinition("SELECT clock_timestamp()",transaction:tx,cancellationToken:ct));await tx.CommitAsync(ct);return new(instant,result);
    }
    private sealed record MaterialFactor(Guid ProdutoId,string Produto,string Unidade,decimal Fator);
}

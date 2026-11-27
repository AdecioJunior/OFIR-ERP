using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Producao;
public sealed record CalendarRevision(Guid Id,Guid PostoId,long Revisao,string Fuso,bool Ativo,string Dados)
{
    public CalendarInput Calendar=>JsonSerializer.Deserialize<CalendarInput>(Dados)!;
}
public sealed record TimeRevision(Guid Id,Guid RoteiroId,int Sequencia,long Revisao,decimal Preparacao,decimal Execucao,string Modalidade,decimal BaseLote)
{
    public TimeInput Time=>new(Preparacao,Execucao,Modalidade,BaseLote);
}
public sealed partial class PcpService
{
    public Task<Guid> SaveCalendarAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid station,long previous,CalendarInput input,CancellationToken ct)
    {
        PcpRules.ValidateCalendar(input);
        return transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.calendario.revisar",async(s,t)=>{
            if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.postos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Station AND ativo FOR UPDATE)",new {Company=company,Branch=branch,Station=station},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();
            var current=await s.Connection.QuerySingleAsync<long>(new CommandDefinition("SELECT coalesce(max(revisao),0) FROM prod.calendarios WHERE empresa_id=@Company AND posto_id=@Station",new{Company=company,Station=station},s.Transaction,cancellationToken:t));
            if(current!=previous)throw new CatalogConflictException();var id=Guid.NewGuid();
            await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.calendarios(id,empresa_id,estabelecimento_id,posto_id,revisao,fuso,ativo,dados) VALUES(@Id,@Company,@Branch,@Station,@Revision,@Zone,@Active,CAST(@Data AS jsonb))",new {Id=id,Company=company,Branch=branch,Station=station,Revision=current+1,Zone=input.Fuso,Active=input.Ativo,Data=JsonSerializer.Serialize(input)},s.Transaction,cancellationToken:t));return id;
        },ct,new(TargetId:station,Version:previous));
    }
    public Task<Guid> SaveTimeAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid plan,int sequence,long previous,TimeInput input,CancellationToken ct)
    {
        PcpRules.ValidateTime(input);
        return transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.tempo.revisar",async(s,t)=>{
            var eligible=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.roteiros r JOIN prod.roteiro_etapas e ON e.empresa_id=r.empresa_id AND e.roteiro_id=r.id WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.id=@Plan AND e.sequencia=@Sequence AND r.situacao='L' FOR UPDATE OF r)",new {Company=company,Branch=branch,Plan=plan,Sequence=sequence},s.Transaction,cancellationToken:t));
            if(!eligible)throw new CatalogValidationException("Selecione ocorrência de uma versão liberada do roteiro desta unidade.");
            var current=await s.Connection.QuerySingleAsync<long>(new CommandDefinition("SELECT coalesce(max(revisao),0) FROM prod.tempos WHERE empresa_id=@Company AND roteiro_id=@Plan AND sequencia=@Sequence",new {Company=company,Plan=plan,Sequence=sequence},s.Transaction,cancellationToken:t));
            if(current!=previous)throw new CatalogConflictException();var id=Guid.NewGuid();
            await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.tempos(id,empresa_id,estabelecimento_id,roteiro_id,sequencia,revisao,preparacao,execucao,modalidade,base_lote) VALUES(@Id,@Company,@Branch,@Plan,@Sequence,@Revision,@Preparacao,@Execucao,@Modalidade,@BaseLote)",new {Id=id,Company=company,Branch=branch,Plan=plan,Sequence=sequence,Revision=current+1,input.Preparacao,input.Execucao,input.Modalidade,input.BaseLote},s.Transaction,cancellationToken:t));return id;
        },ct,new(TargetId:plan,Version:previous));
    }
    public async Task<IReadOnlyList<CalendarRevision>> CalendarsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid station,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);if(page is <1 or >100000)throw new CatalogValidationException("Página inválida.");await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<CalendarRevision>(new CommandDefinition("SELECT id,posto_id AS PostoId,revisao,fuso,ativo,dados::text AS Dados FROM prod.calendarios WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND posto_id=@Station ORDER BY revisao DESC LIMIT 51 OFFSET @Offset",new {Company=company,Branch=branch,Station=station,Offset=(page-1)*50},cancellationToken:ct))).AsList();
    }
    public async Task<IReadOnlyList<TimeRevision>> TimesAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid plan,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<TimeRevision>(new CommandDefinition("SELECT DISTINCT ON(sequencia) id,roteiro_id AS RoteiroId,sequencia,revisao,preparacao,execucao,modalidade::text AS Modalidade,base_lote AS BaseLote FROM prod.tempos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND roteiro_id=@Plan ORDER BY sequencia,revisao DESC",new{Company=company,Branch=branch,Plan=plan},cancellationToken:ct))).AsList();
    }
    internal static async Task<CalendarRevision?> CurrentCalendarAsync(DbSession s,Guid company,Guid branch,Guid station,CancellationToken ct)=>await s.Connection.QuerySingleOrDefaultAsync<CalendarRevision>(new CommandDefinition("SELECT c.id,c.posto_id AS PostoId,c.revisao,c.fuso,(c.ativo AND p.ativo) AS Ativo,c.dados::text AS Dados FROM prod.calendarios c JOIN prod.postos p ON p.empresa_id=c.empresa_id AND p.id=c.posto_id WHERE c.empresa_id=@Company AND c.estabelecimento_id=@Branch AND c.posto_id=@Station ORDER BY c.revisao DESC LIMIT 1",new {Company=company,Branch=branch,Station=station},s.Transaction,cancellationToken:ct));
}

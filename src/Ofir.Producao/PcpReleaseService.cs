using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Producao;
public sealed record DemandRelease(Guid DemandaId,long Versao,Guid ProgramacaoId,OrderInput Ordem);
public sealed partial class ProductionOrderService
{
    public Task<Guid> ReleaseDemandAsync(ClaimsPrincipal actor,Guid company,Guid branch,DemandRelease input,CancellationToken ct)
    {
        var quantity=ProductionRules.Quantity(input.Ordem.Quantidade);var reference=ProductionRules.Text(input.Ordem.Referencia,80,"referência da ordem");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.DemandaId,input.Versao,input.ProgramacaoId,input.Ordem.RoteiroId,Quantity=quantity,Reference=reference,input.Ordem.DepositoId,input.Ordem.EnderecoId,input.Ordem.LoteId});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.demanda.liberar",input.Ordem.OperationId,hash,
            async(s,t)=>{
                await PcpService.DemandAsync(s,company,branch,input.DemandaId,false,t);
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.programacoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND demanda_id=@Demand AND id=@Id)",new{Company=company,Branch=branch,Demand=input.DemandaId,Id=input.ProgramacaoId},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();
            },async(s,id,t)=>{
                var demand=await PcpService.DemandAsync(s,company,branch,input.DemandaId,true,t);
                if(demand.Situacao!="A" || demand.OrdemId.HasValue || demand.Versao!=input.Versao)throw new CatalogConflictException();
                var schedule=await PcpService.ScheduleAsync(s,company,branch,demand.Id,t);
                if(schedule is null || schedule.Id!=input.ProgramacaoId || schedule.DemandaVersao!=demand.Versao || schedule.RoteiroId!=input.Ordem.RoteiroId || demand.Quantidade!=quantity)throw new CatalogConflictException();
                // Revalida produto/unidade/roteiro do modelo 3; capacidade permanece consultiva.
                await PcpService.BuildAsync(s,company,branch,new(demand.Id,demand.Versao,schedule.RoteiroId,schedule.Snapshot.Etapas.Select(x=>new StageDay(x.Sequencia,x.Dia)).ToArray()),[],t);
                await CreateInSessionAsync(s,actor,company,branch,input.Ordem,quantity,reference,id,t);
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.demandas SET ordem_id=@Order,situacao='L',versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Demand",new {Company=company,Branch=branch,Demand=demand.Id,Order=id},s.Transaction,cancellationToken:t));
                await PcpService.DemandHistoryAsync(s,company,branch,demand.Id,t);
            },ct);
    }
}

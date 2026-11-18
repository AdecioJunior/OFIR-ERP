using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionOrderService
{
    private static async Task<decimal> TargetAsync(DbSession s,Guid company,ProductionOrder order,int sequence,CancellationToken ct)
    {
        if(order.ModeloConsumo!=3)return order.Quantidade;
        return await s.Connection.QuerySingleAsync<decimal>(new CommandDefinition("SELECT coalesce((SELECT aprovada FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia<@Sequence ORDER BY sequencia DESC LIMIT 1),@Quantity)",new {Company=company,Order=order.Id,Sequence=sequence,Quantity=order.Quantidade},s.Transaction,cancellationToken:ct));
    }

    public Task<Guid> ApproveQualityAsync(ClaimsPrincipal actor,Guid company,Guid branch,QualityInput input,CancellationToken ct)
    {
        var quantity=ProductionRules.Quantity(input.Quantidade);var reason=ProductionRules.Text(input.Motivo,300,"motivo da aprovação");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.ApontamentoId,Quantity=quantity,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.qualidade","producao.qualidade.aprovar",input.OperationId,hash,
            (s,t)=>AuthorizeReportAsync(s,company,branch,input.OrdemId,input.ApontamentoId,t),async(s,id,token)=>{
                await LockOrderAsync(s,company,branch,input.OrdemId,token);
                await stock.ApproveProductionAsync(s,actor,company,branch,input.ApontamentoId,quantity,reason,token);
                await OutboxAsync(s,company,branch,input.OrdemId,"QualidadeAprovada",id,token);
            },ct);
    }
    private static async Task AuthorizeReportAsync(DbSession s,Guid company,Guid branch,Guid order,Guid report,CancellationToken ct)
    {
        if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.apontamentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND ordem_id=@Order AND id=@Report)",new {Company=company,Branch=branch,Order=order,Report=report},s.Transaction,cancellationToken:ct)))throw new AccessDeniedException();
    }
    public Task<Guid> CloseAsync(ClaimsPrincipal actor,Guid company,Guid branch,CloseOrderInput input,CancellationToken ct)
    {
        var reason=ProductionRules.Text(input.Motivo,300,"motivo do encerramento/cancelamento");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.Cancelar,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.ordem.encerrar",input.OperationId,hash,
            async(s,t)=>{
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Order)",new {Company=company,Branch=branch,Order=input.OrdemId},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();
            },async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);
                if(order.Estado is "X" or "F")throw new CatalogValidationException("A ordem já está encerrada/cancelada.");
                await stock.ReleaseOrderAsync(s,actor,company,branch,order.Id,null,reason,token);
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.ordem_encerramentos(id,empresa_id,estabelecimento_id,ordem_id,cancelar,motivo,usuario_id) VALUES(@Id,@Company,@Branch,@Order,@Cancel,@Reason,@Actor)",new {Id=id,Company=company,Branch=branch,Order=order.Id,Cancel=input.Cancelar,Reason=reason,Actor=AccessService.ActorId(actor)},s.Transaction,cancellationToken:token));
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordens SET estado=@State,versao=versao+1 WHERE empresa_id=@Company AND id=@Order",new {Company=company,Order=order.Id,State=input.Cancelar?"X":"F"},s.Transaction,cancellationToken:token));
                await OutboxAsync(s,company,branch,order.Id,input.Cancelar?"OrdemCancelada":"OrdemEncerrada",id,token);
            },ct);
    }
}

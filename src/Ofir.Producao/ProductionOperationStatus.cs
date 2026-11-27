using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionOrderService
{
    public Task<OperationReceipt?> StatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,Guid key,Guid? order,Guid? related,CancellationToken ct)
    {
        if(kind=="producao.demanda.liberar")return DemandStatusAsync(actor,company,branch,key,order,ct);
        var (permission,types)=kind switch
        {
            "producao.ordem.liberar"=>("producao.gerir",new[]{"OrdemLiberada"}),
            "producao.etapa.iniciar"=>("producao.apontar",new[]{"FaseIniciada","FaseSemSaldoConcluida"}),
            "producao.apontar"=>("producao.apontar",new[]{"FaseApontada","ProducaoConfirmada"}),
            "producao.empenhar"=>("producao.gerir",new[]{"MateriaisEmpenhados"}),
            "producao.empenho.liberar"=>("producao.gerir",new[]{"EmpenhosLiberados"}),
            "producao.estornar"=>("producao.estornar",new[]{"ApontamentoEstornado"}),
            "producao.qualidade.aprovar"=>("estoque.qualidade",new[]{"QualidadeAprovada"}),
            "producao.ordem.encerrar"=>("producao.gerir",new[]{"OrdemEncerrada","OrdemCancelada"}),
            _=>throw new CatalogValidationException("Tipo de operação inválido.")
        };
        return transactions.ReadConfirmedAsync(actor,company,branch,[permission],kind,key,async(s,token)=>
        {
            if(kind=="producao.ordem.liberar")return;
            if(order is null)throw new CatalogValidationException("Informe a ordem da operação.");
            if(kind is "producao.apontar" or "producao.etapa.iniciar" or "producao.empenhar" or "producao.empenho.liberar")
            {
                if(related is null)throw new CatalogValidationException("Informe a etapa da operação.");
                if(kind is "producao.empenhar" or "producao.empenho.liberar")await AuthorizeOrderStepAsync(s,company,branch,order.Value,related.Value,token);
                else await AuthorizeStepAsync(s,actor,company,branch,order.Value,related.Value,token);
            }
            else if(kind is "producao.estornar" or "producao.qualidade.aprovar")
            {
                if(related is null)throw new CatalogValidationException("Informe o apontamento da operação.");
                await AuthorizeReportAsync(s,company,branch,order.Value,related.Value,token);
            }
            else if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Order)",new{Company=company,Branch=branch,Order=order},s.Transaction,cancellationToken:token)))throw new AccessDeniedException();
        },async(s,result,token)=>
        {
            var resource=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
                SELECT ordem_id FROM prod.outbox WHERE empresa_id=@Company AND estabelecimento_id=@Branch
                    AND tipo=ANY(@Types) AND dados->>'EventId'=@Result AND (@Order IS NULL OR ordem_id=@Order) LIMIT 1
                """,new{Company=company,Branch=branch,Types=types,Result=result.ToString(),Order=order},s.Transaction,cancellationToken:token));
            return resource??throw new AccessDeniedException();
        },ct);
    }
    private Task<OperationReceipt?> DemandStatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid key,Guid? demand,CancellationToken ct)
        =>transactions.ReadConfirmedAsync(actor,company,branch,["producao.gerir"],"producao.demanda.liberar",key,
            async(s,t)=>{if(demand is not {} id)throw new CatalogValidationException("Informe a demanda.");await PcpService.DemandAsync(s,company,branch,id,false,t);},
            async(s,result,t)=>{
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.demandas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Demand AND ordem_id=@Result)",new{Company=company,Branch=branch,Demand=demand,Result=result},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();return result;
            },ct);
}

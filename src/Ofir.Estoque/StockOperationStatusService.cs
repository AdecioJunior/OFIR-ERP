using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed class StockOperationStatusService(ApplicationTransaction transactions)
{
    public Task<OperationReceipt?> StatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,Guid key,Guid? resource,CancellationToken ct)
    {
        var permission=kind switch
        {
            "estoque.movimento" or "estoque.recebimento"=>"estoque.movimentar",
            "estoque.estornar"=>"estoque.estornar",
            "estoque.reservar" or "estoque.reserva.consumir" or "estoque.reserva.liberar"=>"estoque.reservar",
            "estoque.lote.qualidade"=>"estoque.qualidade",
            "estoque.transferir.expedir"=>"estoque.expedir",
            _ when kind.StartsWith("estoque.transferir.",StringComparison.Ordinal)&&Enum.TryParse<TransferAction>(kind[19..],out var action)&&Enum.IsDefined(action)=>StockTransferService.Permission(action),
            _=>throw new CatalogValidationException("Tipo de operação inválido.")
        };
        var permissions=kind=="estoque.reserva.consumir"?new[]{permission,"estoque.movimentar"}:new[]{permission};
        return transactions.ReadConfirmedAsync(actor,company,branch,permissions,kind,key,async(s,token)=>
        {
            var args=new{Company=company,Branch=branch,Resource=resource,Actor=AccessService.ActorId(actor)};
            string? sql=kind switch
            {
                "estoque.reserva.consumir" or "estoque.reserva.liberar"=>"SELECT EXISTS(SELECT 1 FROM est.reservas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Resource AND titular_id=@Actor)",
                "estoque.estornar"=>"SELECT EXISTS(SELECT 1 FROM est.movimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Resource)",
                "estoque.lote.qualidade"=>"SELECT EXISTS(SELECT 1 FROM est.lotes WHERE empresa_id=@Company AND id=@Resource)",
                _ when kind.StartsWith("estoque.transferir.",StringComparison.Ordinal)&&kind!="estoque.transferir.expedir"=>"SELECT EXISTS(SELECT 1 FROM est.transferencias WHERE empresa_id=@Company AND id=@Resource AND @Branch IN(origem_id,destino_id))",
                _=>null
            };
            if(sql is not null&&(resource is null||!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token))))throw new AccessDeniedException();
        },async(s,result,token)=>
        {
            var args=new{Company=company,Branch=branch,Resource=resource,Result=result,Actor=AccessService.ActorId(actor)};
            var sql=kind switch
            {
                "estoque.movimento"=>"SELECT id FROM est.movimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result",
                "estoque.estornar"=>"SELECT id FROM est.movimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result AND movimento_origem_id=@Resource",
                "estoque.recebimento"=>"SELECT id FROM est.recebimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result",
                "estoque.reservar"=>"SELECT id FROM est.reservas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result AND titular_id=@Actor",
                "estoque.reserva.consumir" or "estoque.reserva.liberar"=>"SELECT r.id FROM est.reserva_eventos e JOIN est.reservas r ON r.empresa_id=e.empresa_id AND r.id=e.reserva_id WHERE e.empresa_id=@Company AND e.estabelecimento_id=@Branch AND e.id=@Result AND r.id=@Resource AND r.titular_id=@Actor",
                "estoque.lote.qualidade"=>"SELECT lote_id FROM est.lote_qualidade_eventos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result AND lote_id=@Resource",
                _=>"SELECT transferencia_id FROM est.transferencia_eventos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Result AND (@Resource IS NULL OR transferencia_id=@Resource)"
            };
            return await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token))??throw new AccessDeniedException();
        },ct);
    }
}

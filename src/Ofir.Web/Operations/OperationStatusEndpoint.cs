using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;

namespace Ofir.Web.Operations;

public static class OperationStatusEndpoint
{
    public static async Task<IResult> Read(Guid empresaId,Guid estabelecimentoId,string kind,Guid key,Guid? resource,Guid? related,HttpContext context,
        StockOperationStatusService stock,ProductionOrderService production,CancellationToken ct)
    {
        context.Response.Headers.CacheControl="no-store";
        var receipt=kind.StartsWith("producao.",StringComparison.Ordinal)
            ?await production.StatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,related,ct)
            :await stock.StatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,ct);
        string? url=null;
        if(receipt is not null)
        {
            var query=$"empresaId={empresaId}&estabelecimentoId={estabelecimentoId}";
            url=kind.StartsWith("producao.",StringComparison.Ordinal)?$"/producao?{query}&id={receipt.ResourceId}":
                kind=="estoque.recebimento"?$"/estoque/recebimentos?{query}&id={receipt.ResourceId}":
                kind.StartsWith("estoque.reserv",StringComparison.Ordinal)?$"/reservas?{query}&id={receipt.ResourceId}":
                kind.StartsWith("estoque.transferir.",StringComparison.Ordinal)?$"/transferencias?{query}&id={receipt.ResourceId}":
                kind=="estoque.lote.qualidade"?$"/cadastros?{query}&kind=Lote&qualidadeId={receipt.ResourceId}":$"/movimento?{query}&id={receipt.ResourceId}";
        }
        return Results.Ok(new{operationId=key,confirmed=receipt is not null,receipt,resultUrl=url});
    }
}

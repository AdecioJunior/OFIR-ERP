using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;
using Ofir.Compras;

namespace Ofir.Web.Operations;

public static class OperationStatusEndpoint
{
    public static async Task<IResult> Read(Guid empresaId,Guid estabelecimentoId,string kind,Guid key,Guid? resource,Guid? related,HttpContext context,
        StockOperationStatusService stock,ProductionOrderService production,PurchaseOrderService purchases,CancellationToken ct)
    {
        context.Response.Headers.CacheControl="no-store";
        OperationReceipt? receipt;
        if(kind=="compras.receber")receipt=await purchases.ReceiptStatusAsync(context.User,empresaId,estabelecimentoId,key,resource??throw new CatalogValidationException("Informe o pedido de compra."),ct);
        else if(kind.StartsWith("compras.cotacao.",StringComparison.Ordinal))receipt=await purchases.QuotationStatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,related,ct);
        else if(kind.StartsWith("compras.requisicao.",StringComparison.Ordinal))receipt=await purchases.RequisitionStatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,ct);
        else if(kind.StartsWith("compras.",StringComparison.Ordinal))receipt=await purchases.OrderStatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,ct);
        else if(kind.StartsWith("producao.",StringComparison.Ordinal))receipt=await production.StatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,related,ct);
        else receipt=await stock.StatusAsync(context.User,empresaId,estabelecimentoId,kind,key,resource,ct);
        string? url=null;
        if(receipt is not null)
        {
            var query=$"empresaId={empresaId}&estabelecimentoId={estabelecimentoId}";
            url=kind.StartsWith("compras.cotacao.",StringComparison.Ordinal)?$"{(kind=="compras.cotacao.escolher"?"/compras":"/compras/cotacoes")}?{query}&id={receipt.ResourceId}":
                kind.StartsWith("compras.requisicao.",StringComparison.Ordinal)?$"{(kind=="compras.requisicao.converter"?"/compras":"/compras/requisicoes")}?{query}&id={receipt.ResourceId}":
                kind.StartsWith("compras.pedido.",StringComparison.Ordinal)?$"/compras?{query}&id={receipt.ResourceId}":kind=="compras.receber"?$"/estoque/recebimentos?{query}&id={receipt.ResourceId}":kind.StartsWith("producao.",StringComparison.Ordinal)?$"/producao?{query}&id={receipt.ResourceId}":
                kind=="estoque.recebimento"?$"/estoque/recebimentos?{query}&id={receipt.ResourceId}":
                kind.StartsWith("estoque.reserv",StringComparison.Ordinal)?$"/reservas?{query}&id={receipt.ResourceId}":
                kind.StartsWith("estoque.transferir.",StringComparison.Ordinal)?$"/transferencias?{query}&id={receipt.ResourceId}":
                kind=="estoque.lote.qualidade"?$"/cadastros?{query}&kind=Lote&qualidadeId={receipt.ResourceId}":$"/movimento?{query}&id={receipt.ResourceId}";
        }
        return Results.Ok(new{operationId=key,confirmed=receipt is not null,receipt,resultUrl=url});
    }
}

using System.Security.Claims;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed record PurchasePrintable(PurchaseApprovedDocument Pedido,DateTime AprovadoUtc,string Assinatura,bool Cancelado,OrganizationIssuer Emitente,DateTime GeradoUtc)
{
    public decimal Total=>Pedido.Itens.Sum(x=>PurchaseRules.Total(x.Quantidade,x.PrecoUnitario));
}

public sealed partial class PurchaseOrderService
{
    public async Task<PurchasePrintable> DocumentAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"compras.consultar",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var s=new DbSession(c,tx);
        var h=await HeaderAsync(s,company,branch,id,false,ct);
        var a=await ReadPurchaseApprovalAsync(s,company,branch,id,ct);
        if(a is null)throw new CatalogValidationException("Este pedido não possui aprovação registrada. O documento está disponível após aprovar um pedido no fluxo atual.");
        var issuer=await OrganizationDocumentDirectory.ForPurchaseAsync(s,actor,company,branch,ct);
        return new(a.Documento,a.InstanteUtc,a.Assinatura,h.Cancelado,issuer,DateTime.UtcNow);
    }
}

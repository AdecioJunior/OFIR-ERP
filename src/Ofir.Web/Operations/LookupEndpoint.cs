using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;
using Ofir.Compras;

namespace Ofir.Web.Operations;

public static class LookupEndpoint
{
    public static async Task<IResult> Read(string kind,Guid empresaId,Guid estabelecimentoId,string scope,int? page,string? text,Guid? parent,Guid? id,bool? active,
        HttpContext context,StockMovementService stock,StockTransferService transfers,PartnerService partners,ProductionCatalogService production,PurchaseOrderService purchases,CancellationToken ct)
    {
        context.Response.Headers.CacheControl="no-store";
        var permission=scope switch{"stock"=>"estoque.consultar","catalog"=>"cadastros.consultar","production"=>"producao.consultar","purchases"=>"compras.consultar","requisitions"=>"compras.requisicoes.consultar",_=>throw new AccessDeniedException()};
        if(scope=="requisitions" && kind!="product")throw new AccessDeniedException();
        if(scope=="purchases" && kind is not ("product" or "supplier" or "purchase-requisition"))throw new AccessDeniedException();
        var search=new LookupSearch(page??1,text,parent,id,active??false);
        LookupPage result;
        if(kind=="purchase-requisition"){
            if(scope!="purchases")throw new AccessDeniedException();
            result=await purchases.RequisitionChoicesAsync(context.User,empresaId,estabelecimentoId,search,ct);
        }
        else if(kind is "target-branch" or "target-depot" or "target-address")
        {
            if(scope!="stock")throw new AccessDeniedException();
            result=await transfers.LookupDestinationAsync(context.User,empresaId,estabelecimentoId,kind,search,ct);
        }
        else if(kind is "phase" or "station" or "person" or "plan" or "pcp-plan")
        {
            if(scope!="production")throw new AccessDeniedException();
            result=await production.LookupAsync(context.User,empresaId,estabelecimentoId,kind,search,ct);
        }
        else if(kind is "supplier" or "manufacturer")
            result=await partners.LookupAsync(context.User,empresaId,estabelecimentoId,kind=="supplier"?PartnerRole.Fornecedor:PartnerRole.Fabricante,permission,search,ct);
        else result=await stock.LookupAsync(context.User,empresaId,estabelecimentoId,kind,permission,search,ct);
        return Results.Ok(result);
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Compras;
using Ofir.Infrastructure;
using Ofir.Web.Documents;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class CompraDocumentoModel(PurchaseOrderService orders):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid Id{get;set;}
    public PurchasePrintable Document{get;private set;}=null!;
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["id"]=Id.ToString()};
    public Task<IActionResult> OnGetAsync(CancellationToken ct)=>Load(false,ct);
    public Task<IActionResult> OnGetPdfAsync(CancellationToken ct)=>Load(true,ct);
    private async Task<IActionResult> Load(bool pdf,CancellationToken ct)
    {
        Response.Headers.CacheControl="no-store, private";Response.Headers.Pragma="no-cache";
        Response.Headers["X-Content-Type-Options"]="nosniff";
        if(!ModelState.IsValid||Id==Guid.Empty)return BadRequest();
        try{
            Document=await orders.DocumentAsync(User,EmpresaId,EstabelecimentoId,Id,ct);
            return pdf?File(PurchasePdf.Render(Document),"application/pdf",$"Pedido-de-compra-{Document.Pedido.Numero:000000}.pdf"):Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return new ObjectResult(e.Message){StatusCode=StatusCodes.Status409Conflict};}
    }
}

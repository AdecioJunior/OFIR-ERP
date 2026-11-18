using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class InicioModel(AccessService access,ProductionOrderService production) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid? EmpresaId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? EstabelecimentoId { get; set; }
    public AccessScope Scope { get; private set; } = null!;
    public Guid ActorId=>AccessService.ActorId(User);
    public IReadOnlyList<ProductionDashboardRow> Production {get;private set;}=[];
    public IReadOnlyList<ProductionDashboardRow> MyPhases {get;private set;}=[];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(AccessService.MustChangePassword(User)) return LocalRedirect("/conta/senha");
        if(!ModelState.IsValid) return BadRequest();
        var scopes=await access.ListScopesAsync(User,ct);
        if(EmpresaId is null && EstabelecimentoId is null)
        {
            if(scopes.Count==1) return RedirectToPage(new {scopes[0].EmpresaId,scopes[0].EstabelecimentoId});
            return RedirectToPage("/Acesso");
        }
        var selected=scopes.SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(selected is null) return Forbid();
        Scope=selected;
        if(Scope.CanConsultProduction)
        {
            try
            {
                Production=await production.DashboardAsync(User,Scope.EmpresaId,Scope.EstabelecimentoId,false,ct);
                MyPhases=await production.DashboardAsync(User,Scope.EmpresaId,Scope.EstabelecimentoId,true,ct);
            }
            catch(AccessDeniedException){return Forbid();}
        }
        return Page();
    }
}

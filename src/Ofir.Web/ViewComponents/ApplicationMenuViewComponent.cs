using Microsoft.AspNetCore.Mvc;
using Ofir.Infrastructure;

namespace Ofir.Web.ViewComponents;

public sealed record ApplicationMenuModel(AccessScope? Scope, string Page, string Kind, bool MustChangePassword)
{
    public string? Current(string page,string? kind=null) => Page.Equals(page,StringComparison.OrdinalIgnoreCase)
        && (kind is null || Kind.Equals(kind,StringComparison.OrdinalIgnoreCase)) ? "page" : null;
}

public sealed class ApplicationMenuViewComponent(AccessService access) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        AccessScope? scope=null;
        var pending=AccessService.MustChangePassword(HttpContext.User);
        if(!pending && Guid.TryParse(Request.Query["empresaId"],out var company)
            && Guid.TryParse(Request.Query["estabelecimentoId"],out var branch))
        {
            var scopes=await access.ListScopesAsync(HttpContext.User,HttpContext.RequestAborted);
            scope=scopes.SingleOrDefault(s=>s.EmpresaId==company && s.EstabelecimentoId==branch);
        }
        return View(new ApplicationMenuModel(scope,ViewContext.RouteData.Values["page"]?.ToString()??"",
            Request.Query["kind"].FirstOrDefault()??Request.Query["tipo"].FirstOrDefault()??"Unidade",pending));
    }
}

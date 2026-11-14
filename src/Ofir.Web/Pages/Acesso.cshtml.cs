using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class AcessoModel(AccessService access) : PageModel
{
    public IReadOnlyList<AccessScope> Scopes { get; private set; } = [];
    public bool Verified { get; private set; }
    public async Task OnGetAsync(CancellationToken cancellationToken) => Scopes = await access.ListScopesAsync(User, cancellationToken);
    public async Task<IActionResult> OnPostVerificarAsync(Guid empresaId, Guid estabelecimentoId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await access.RequireAsync(User, empresaId, estabelecimentoId, "cadastros.consultar", cancellationToken); }
        catch (AccessDeniedException) { return Forbid(); }
        Verified = true;
        Scopes = await access.ListScopesAsync(User, cancellationToken);
        return Page();
    }
    public async Task<IActionResult> OnPostSairAsync()
    {
        await HttpContext.SignOutAsync("Cookies");
        return LocalRedirect("/conta/entrar");
    }
}

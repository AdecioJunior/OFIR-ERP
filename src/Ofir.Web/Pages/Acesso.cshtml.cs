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
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (AccessService.MustChangePassword(User)) return LocalRedirect("/conta/senha");
        Scopes = await access.ListScopesAsync(User, cancellationToken);
        return Page();
    }
    public async Task<IActionResult> OnPostSairAsync()
    {
        await HttpContext.SignOutAsync("Cookies");
        return LocalRedirect("/conta/entrar");
    }
}

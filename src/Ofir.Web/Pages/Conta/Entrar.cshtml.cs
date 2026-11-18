using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages.Conta;

[AllowAnonymous]
public sealed class EntrarModel(AccessService access) : PageModel
{
    [BindProperty, Required, StringLength(80)] public string Login { get; set; } = "";
    [BindProperty, Required, StringLength(256)] public string Password { get; set; } = "";
    [BindProperty(SupportsGet=true)] public string? ReturnUrl {get;set;}
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        var principal = await access.LoginAsync(Login, Password, cancellationToken);
        if (principal is null) { ModelState.AddModelError("", "Usuário ou senha inválidos, ou acesso temporariamente bloqueado."); return Page(); }
        await HttpContext.SignInAsync("Cookies", principal, new AuthenticationProperties { IsPersistent = false });
        return LocalRedirect(AccessService.MustChangePassword(principal) ? "/conta/senha" : Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/");
    }
}

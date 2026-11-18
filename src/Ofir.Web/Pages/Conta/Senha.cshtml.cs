using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages.Conta;

[Authorize]
public sealed class SenhaModel(AccessService access) : PageModel
{
    [BindProperty, Required, StringLength(256)] public string CurrentPassword { get; set; } = "";
    [BindProperty, Required, StringLength(256, MinimumLength=12)] public string NewPassword { get; set; } = "";
    [BindProperty, Required, Compare(nameof(NewPassword))] public string Confirmation { get; set; } = "";
    public bool RequiredChange => AccessService.MustChangePassword(User);
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        // Senhas nunca retornam no HTML, inclusive em erros de validação.
        if (!ModelState.IsValid) return InvalidForm();
        try { await access.ChangePasswordAsync(User,CurrentPassword,NewPassword,ct); }
        catch (CatalogValidationException e) { ModelState.AddModelError("",e.Message); return InvalidForm(); }
        catch (AccessDeniedException) { return Forbid(); }
        await HttpContext.SignOutAsync("Cookies");
        return LocalRedirect("/conta/entrar");
    }
    private PageResult InvalidForm()
    {
        ModelState.Clear();
        CurrentPassword=NewPassword=Confirmation="";
        ModelState.AddModelError("","Não foi possível alterar a senha. Confira a senha atual, o bloqueio por tentativas e a confirmação. Use uma nova senha de 12 a 256 caracteres.");
        return Page();
    }
}

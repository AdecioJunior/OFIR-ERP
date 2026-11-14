using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class OrganizacaoModel(OrganizationService organization) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId {get;set;}
    public OrganizationData? Data {get;private set;}
    [TempData] public string? Message {get;set;}
    public async Task<IActionResult> OnGetAsync(CancellationToken ct){try{Data=await organization.GetAsync(User,EmpresaId,EstabelecimentoId,ct);return Page();}catch(AccessDeniedException){return Forbid();}}
    public Task<IActionResult> OnPostCompanyAsync(string code,string name,long version,CancellationToken ct) => Save(()=>organization.SaveCompanyAsync(User,EmpresaId,EstabelecimentoId,code??"",name??"",version,ct));
    public Task<IActionResult> OnPostBranchAsync(Guid? id,string code,string name,bool active,long version,bool grantMyAccess,CancellationToken ct) => Save(()=>organization.SaveBranchAsync(User,EmpresaId,EstabelecimentoId,id,code??"",name??"",active,version,grantMyAccess,ct));
    private async Task<IActionResult> Save(Func<Task<Guid>> operation)
    {
        if(!ModelState.IsValid)return BadRequest();
        try {await operation();Message="Cadastro salvo.";}
        catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){Message=e.Message;}
        catch(CatalogConflictException){Message="Registro alterado por outra operação ou ação não permitida. Atualize a tela.";}
        catch(PostgresException e)when(e.SqlState==PostgresErrorCodes.UniqueViolation){Message="Já existe um cadastro com esse código.";}
        return RedirectToPage(new {EmpresaId,EstabelecimentoId});
    }
}

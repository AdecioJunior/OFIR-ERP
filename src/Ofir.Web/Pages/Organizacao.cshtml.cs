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
    [BindProperty(SupportsGet=true)] public bool ConfigurarEmpresa {get;set;}
    [BindProperty(SupportsGet=true)] public bool NovaFilial {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? EditId {get;set;}
    [BindProperty] public Guid? Id {get;set;}
    [BindProperty] public string Code {get;set;}="";
    [BindProperty] public string Name {get;set;}="";
    [BindProperty] public long Version {get;set;}
    [BindProperty] public bool Active {get;set;}=true;
    [BindProperty] public bool GrantMyAccess {get;set;}
    [BindProperty] public bool GrantMyAdministration {get;set;}
    [BindProperty] public CompanyDocumentInput CompanyDetails {get;set;}=new();
    [BindProperty] public BranchDocumentInput BranchDetails {get;set;}=new();
    public BranchRow? EditingBranch=>Data?.Branches.SingleOrDefault(b=>b.Id==EditId);
    public OrganizationData? Data {get;private set;}
    [TempData] public string? Message {get;set;}
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString()};
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || (ConfigurarEmpresa?1:0)+(NovaFilial?1:0)+(EditId.HasValue?1:0)>1)return BadRequest();
        try{
            Data=await organization.GetAsync(User,EmpresaId,EstabelecimentoId,ct);
            if(EditId.HasValue && EditingBranch is null)return NotFound();
            if(ConfigurarEmpresa){Code=Data.Company.Codigo;Name=Data.Company.Nome;Version=Data.Company.Versao;CompanyDetails=new(Data.Company.NomeFantasia);}
            else if(EditingBranch is {} b){Id=b.Id;Code=b.Codigo;Name=b.Nome;Version=b.Versao;Active=b.Ativo;BranchDetails=b.DocumentData;}
            return Page();
        }catch(AccessDeniedException){return Forbid();}
    }
    public Task<IActionResult> OnPostCompanyAsync(CancellationToken ct)
    {
        ConfigurarEmpresa=true;NovaFilial=false;EditId=null;
        return Save(()=>organization.SaveCompanyAsync(User,EmpresaId,EstabelecimentoId,Code??"",Name??"",Version,ct,CompanyDetails),ct);
    }
    public Task<IActionResult> OnPostBranchAsync(CancellationToken ct)
    {
        ConfigurarEmpresa=false;EditId=Id;NovaFilial=!Id.HasValue;
        return Save(()=>organization.SaveBranchAsync(User,EmpresaId,EstabelecimentoId,Id,Code??"",Name??"",Active,Version,GrantMyAccess,ct,GrantMyAdministration,BranchDetails),ct);
    }
    private async Task<IActionResult> Save(Func<Task<Guid>> operation,CancellationToken ct)
    {
        try{
            Data=await organization.GetAsync(User,EmpresaId,EstabelecimentoId,ct);
            if(ModelState.IsValid){await operation();Message="Cadastro salvo.";return RedirectToPage(Routes);}
        }catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Registro alterado por outra operação ou ação não permitida. Volte à consulta e atualize a tela.");}
        catch(PostgresException e)when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Já existe uma unidade com esse código ou CNPJ nesta empresa.");}
        return Page();
    }
}

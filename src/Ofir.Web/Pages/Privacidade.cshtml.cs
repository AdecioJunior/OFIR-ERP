using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class PrivacidadeModel(PrivacyPolicyService policies):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public string? Categoria{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public IReadOnlyList<PrivacyPolicy> Rows{get;private set;}=[];
    public IReadOnlyList<PrivacyPolicyHistory> History{get;private set;}=[];
    public bool MoreHistory{get;private set;}
    public string CategoryName=>PrivacyPolicyService.Categories.Single(c=>c.Code==Categoria).Name;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || Categoria is not null && !PrivacyPolicyService.Categories.Any(c=>c.Code==Categoria))return BadRequest();
        try
        {
            await Load(ct);
            if(Rows.SingleOrDefault(p=>p.Category==Categoria) is {} row)Input=new(){Version=row.Version,Purpose=row.Purpose,Basis=row.Basis,StartEvent=row.StartEvent,
                Days=row.Days,Criterion=row.Criterion,Disposition=row.Disposition,ClientReference=row.ClientReference,Validated=row.Validated};
            return Page();
        }
        catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        if(Categoria is null || !PrivacyPolicyService.Categories.Any(c=>c.Code==Categoria))return BadRequest();
        try
        {
            if(ModelState.IsValid)
            {
                await policies.SaveAsync(User,EmpresaId,EstabelecimentoId,new(Categoria,Input.Version,Input.Purpose??"",Input.Basis??"",Input.StartEvent??"",Input.Days,Input.Criterion??"",Input.Disposition,Input.ClientReference??"",Input.Validated),ct);
                Message=Input.Validated?"Definição confirmada e registrada no histórico. Nenhum dado foi eliminado.":"Rascunho salvo. A definição ainda precisa ser acordada com o cliente.";
                return RedirectToPage(new{EmpresaId,EstabelecimentoId});
            }
        }
        catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Esta definição foi alterada. Reabra a categoria e confira a versão atual antes de salvar.");}
        try{await Load(ct);return Page();}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    private async Task Load(CancellationToken ct)
    {
        Rows=await policies.ListAsync(User,EmpresaId,EstabelecimentoId,ct);
        if(Categoria is not null){var history=await policies.HistoryAsync(User,EmpresaId,EstabelecimentoId,Categoria,Pagina,ct);History=history.Take(20).ToArray();MoreHistory=history.Count>20;}
    }
    public sealed class Entry
    {
        public long Version{get;set;}
        [StringLength(500)]public string? Purpose{get;set;}
        [StringLength(500)]public string? Basis{get;set;}
        [StringLength(300)]public string? StartEvent{get;set;}
        [Range(1,int.MaxValue)]public int? Days{get;set;}
        [StringLength(500)]public string? Criterion{get;set;}
        public string Disposition{get;set;}="AVALIAR";
        [StringLength(300)]public string? ClientReference{get;set;}
        public bool Validated{get;set;}
    }
}

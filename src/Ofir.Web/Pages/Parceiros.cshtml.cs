using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class ParceirosModel(PartnerService partners,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId {get;set;}
    [BindProperty(SupportsGet=true)] public bool Novo {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? EditId {get;set;}
    [BindProperty(SupportsGet=true)] public string? Busca {get;set;}
    [BindProperty(SupportsGet=true)] public string? Papel {get;set;}
    [BindProperty(SupportsGet=true)] public int Pagina {get;set;}=1;
    [BindProperty] public Entry Input {get;set;}=new();
    [TempData] public string? Message {get;set;}
    public PartnerPage Rows {get;private set;}=new([],false,1);
    public AccessScope Scope {get;private set;}=null!;
    public bool CanManage {get;private set;}
    public bool ShowForm=>Novo || EditId.HasValue;
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try {
            await Load(ct);
            if(ShowForm && !CanManage)return Forbid();
            if(EditId.HasValue) {
                var p=await partners.GetAsync(User,EmpresaId,EstabelecimentoId,EditId.Value,ct);if(p is null)return NotFound();
                Input=new(){Id=p.Id,Codigo=p.Codigo,Nome=p.Nome,NomeFantasia=p.NomeFantasia,Fornecedor=p.Fornecedor,Fabricante=p.Fabricante,Versao=p.Versao,TipoPessoa=p.TipoPessoa,Documento=p.Documento};
            }
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        Novo=!Input.Id.HasValue;EditId=Input.Id;
        try {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"cadastros.gerir",ct);
            if(ModelState.IsValid) {
                await partners.SaveAsync(User,EmpresaId,EstabelecimentoId,new(Input.Id,Input.Codigo,Input.Nome,Input.NomeFantasia,Input.Fornecedor,Input.Fabricante,Input.Versao,Input.TipoPessoa,Input.Documento),ct);
                Message="Parceiro salvo. O cadastro é compartilhado pela empresa.";return RedirectToPage(new {EmpresaId,EstabelecimentoId});
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","O parceiro foi alterado. Reabra o cadastro para conferir os dados atuais.");}
        catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Já existe um parceiro com esse código na empresa.");}
        try{await Load(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostStatusAsync(Guid id,long version,bool active,CancellationToken ct)
    {
        string[] fields=[nameof(EmpresaId),nameof(EstabelecimentoId),"id","version","active"];
        if(id==Guid.Empty || version<1 || ModelState.Where(p=>fields.Contains(p.Key,StringComparer.OrdinalIgnoreCase)).Any(p=>p.Value?.Errors.Count>0))return BadRequest();
        try{await partners.SetActiveAsync(User,EmpresaId,EstabelecimentoId,id,version,active,ct);Message="Situação atualizada. Vínculos existentes foram preservados.";}
        catch(AccessDeniedException){return Forbid();}catch(CatalogConflictException){Message="O parceiro foi alterado. Atualize a consulta antes de tentar novamente.";}
        return RedirectToPage(new {EmpresaId,EstabelecimentoId,Busca,Papel,Pagina});
    }
    private async Task Load(CancellationToken ct)
    {
        Rows=await partners.ListAsync(User,EmpresaId,EstabelecimentoId,Busca,Papel,Pagina,ct);
        Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        try{await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"cadastros.gerir",ct);CanManage=true;}catch(AccessDeniedException){CanManage=false;}
    }
    public sealed class Entry
    {
        public Guid? Id {get;set;}
        [StringLength(1)] public string? TipoPessoa {get;set;}
        [StringLength(25)] public string? Documento {get;set;}
        [Required,StringLength(20)] public string Codigo {get;set;}="";
        [Required,StringLength(150)] public string Nome {get;set;}="";
        [StringLength(150)] public string? NomeFantasia {get;set;}
        public bool Fornecedor {get;set;}=true;
        public bool Fabricante {get;set;}
        public long Versao {get;set;}
    }
}

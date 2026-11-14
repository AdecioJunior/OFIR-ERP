using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class CadastrosModel(StockCatalogService catalog,AccessService access) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId {get;set;}
    [BindProperty(SupportsGet=true),EnumDataType(typeof(CatalogKind))] public CatalogKind Kind {get;set;}
    [BindProperty] public EntryInput Input {get;set;}=new();
    [TempData] public string? Message {get;set;}
    public IReadOnlyList<CatalogRow> Rows {get;private set;}=[];
    public IReadOnlyList<CatalogRow> Parents {get;private set;}=[];
    public AccessScope? Scope {get;private set;}
    public bool CanManage {get;private set;}
    public string Heading => Label(Kind);
    public bool HasParent => Kind is CatalogKind.Produto or CatalogKind.Endereco or CatalogKind.Lote;
    public string ParentLabel => Kind switch { CatalogKind.Produto=>"Unidade de medida",CatalogKind.Endereco=>"Depósito",_=>"Produto" };
    public static string Label(CatalogKind kind)=>kind switch {CatalogKind.Unidade=>"Unidades de medida",CatalogKind.Produto=>"Produtos",CatalogKind.Deposito=>"Depósitos",CatalogKind.Endereco=>"Endereços",_=>"Lotes"};

    public async Task<IActionResult> OnGetAsync(Guid? editId,CancellationToken ct)
    {
        if(!ModelState.IsValid || !Enum.IsDefined(Kind)) return BadRequest();
        try {
            await Load(ct);
            if(editId.HasValue) {
                var row=Rows.SingleOrDefault(r=>r.Id==editId);
                if(row is null || row.Padrao) return NotFound();
                Input=new(){Id=row.Id,Codigo=row.Codigo,Nome=row.Nome,ParentId=row.ParentId,Controlado=row.Controlado,Versao=row.Versao};
            }
            return Page();
        } catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        if(!Enum.IsDefined(Kind)) return BadRequest();
        try {
            if(ModelState.IsValid) {
                await catalog.SaveAsync(User,EmpresaId,EstabelecimentoId,Kind,new(Input.Id,Input.Codigo,Input.Nome,Input.ParentId,Input.Controlado,Input.Versao),ct);
                Message="Cadastro salvo.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Kind});
            }
        }catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Registro alterado por outra operação ou vínculo estrutural modificado. Reabra o cadastro para editar.");}
        catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Já existe um cadastro com esse código neste contexto.");}
        try {await Load(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostStatusAsync(Guid id,long version,bool active,CancellationToken ct)
    {
        string[] actionFields=[nameof(EmpresaId),nameof(EstabelecimentoId),nameof(Kind),"id","version","active"];
        if(!Enum.IsDefined(Kind) || id==Guid.Empty || version<1 || ModelState.Where(p=>actionFields.Contains(p.Key,StringComparer.OrdinalIgnoreCase)).Any(p=>p.Value?.Errors.Count>0))return BadRequest();
        try {await catalog.SetActiveAsync(User,EmpresaId,EstabelecimentoId,Kind,id,version,active,ct);Message="Situação atualizada; histórico preservado.";}
        catch(AccessDeniedException){return Forbid();}
        catch(CatalogConflictException){Message="Não foi possível alterar a situação. O registro pode ter mudado ou ser um padrão protegido.";}
        return RedirectToPage(new {EmpresaId,EstabelecimentoId,Kind});
    }
    private async Task Load(CancellationToken ct)
    {
        Rows=await catalog.ListAsync(User,EmpresaId,EstabelecimentoId,Kind,ct);
        Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        try {await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"cadastros.gerir",ct);CanManage=true;}catch(AccessDeniedException){CanManage=false;}
        if(HasParent) {
            var parentKind=Kind switch {CatalogKind.Produto=>CatalogKind.Unidade,CatalogKind.Endereco=>CatalogKind.Deposito,_=>CatalogKind.Produto};
            Parents=await catalog.ListAsync(User,EmpresaId,EstabelecimentoId,parentKind,ct);
        }
    }
    public sealed class EntryInput
    {
        public Guid? Id {get;set;}
        [Required(ErrorMessage="Informe o código."),StringLength(20)] public string Codigo {get;set;}="";
        [Required(ErrorMessage="Informe o nome."),StringLength(120)] public string Nome {get;set;}="";
        public Guid? ParentId {get;set;}
        public bool Controlado {get;set;}
        public long Versao {get;set;}
    }
}

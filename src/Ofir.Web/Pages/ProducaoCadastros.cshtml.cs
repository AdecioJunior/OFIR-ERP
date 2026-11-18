using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Pages;
[Authorize]
public sealed class ProducaoCadastrosModel(ProductionCatalogService catalog,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public string Tipo{get;set;}="Fase";
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? EditId{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    public bool HasMore{get;private set;}
    public Dictionary<string,string> PageValues(int page)=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["tipo"]=Tipo,["pagina"]=page.ToString(),["busca"]=Busca??""};
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public IReadOnlyList<PhaseRow> Phases{get;private set;}=[];
    public IReadOnlyList<StationRow> Stations{get;private set;}=[];
    public string Title=>Tipo=="Fase"?"Fases de produção":"Postos de trabalho";
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || Tipo is not ("Fase" or "Posto") || Novo && EditId.HasValue)return BadRequest();
        try{
            await LoadAsync(ct);if(Novo || EditId.HasValue)await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
            if(EditId is {} id){
                if(Tipo=="Fase"){var r=Phases.SingleOrDefault(r=>r.Id==id);if(r is null)return NotFound();Input=new(){Codigo=r.Codigo,Nome=r.Nome,Ativo=r.Ativo,Versao=r.Versao,ExigeConsumo=r.ExigeConsumo,ControlaQuantidades=r.ControlaQuantidades,GeraEntrada=r.GeraEntrada,ExigeQualidade=r.ExigeQualidade};}
                else{var r=Stations.SingleOrDefault(r=>r.Id==id);if(r is null)return NotFound();Input=new(){Codigo=r.Codigo,Nome=r.Nome,Ativo=r.Ativo,Versao=r.Versao,Fases=r.Fases};}
            }
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        if(Tipo is not ("Fase" or "Posto"))return BadRequest();
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
            if(ModelState.IsValid){
                if(Tipo=="Fase")await catalog.SavePhaseAsync(User,EmpresaId,EstabelecimentoId,EditId,Input.Codigo,Input.Nome,Input.Ativo,Input.Versao,ct,new(Input.ExigeConsumo,Input.ControlaQuantidades,Input.GeraEntrada,Input.ExigeQualidade));
                else await catalog.SaveStationAsync(User,EmpresaId,EstabelecimentoId,EditId,Input.Codigo,Input.Nome,Input.Ativo,Input.Versao,Input.Fases,ct);
                Message="Cadastro de produção salvo.";return RedirectToPage(new {EmpresaId,EstabelecimentoId,Tipo});
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Cadastro alterado por outra operação. Atualize a consulta.");}catch(PostgresException e)when(e.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation){ModelState.AddModelError("","Confira código duplicado ou vínculos de fases já usados em roteiros.");}
        Novo=!EditId.HasValue;await LoadAsync(ct);return Page();
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        var search=EditId.HasValue?new ProductionSearch(Id:EditId):new ProductionSearch(Pagina,Busca);
        if(Tipo=="Fase"){var rows=await catalog.PhasesAsync(User,EmpresaId,EstabelecimentoId,ct,search);HasMore=rows.Count>50;Phases=rows.Take(50).ToArray();}
        else{var rows=await catalog.StationsAsync(User,EmpresaId,EstabelecimentoId,ct,search);HasMore=rows.Count>50;Stations=rows.Take(50).ToArray();if(Novo || EditId.HasValue)Phases=await catalog.PhasesAsync(User,EmpresaId,EstabelecimentoId,ct,new(Selected:Input.Fases.Concat(Stations.SelectMany(s=>s.Fases)).Distinct().ToArray()));}
    }
    public sealed class Entry{public string Codigo{get;set;}="";public string Nome{get;set;}="";public bool Ativo{get;set;}=true;public long Versao{get;set;}public Guid[] Fases{get;set;}=[];public bool ExigeConsumo{get;set;}public bool ControlaQuantidades{get;set;}=true;public bool GeraEntrada{get;set;}public bool ExigeQualidade{get;set;}}
}

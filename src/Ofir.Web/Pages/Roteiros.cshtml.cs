using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Estoque;
using Ofir.Web.ModelBinding;

namespace Ofir.Web.Pages;
[Authorize]
public sealed class RoteirosModel(ProductionCatalogService catalog,StockMovementService stock,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty(SupportsGet=true)]public bool Editar{get;set;}
    [BindProperty(SupportsGet=true)]public bool Copiar{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    public bool HasMore{get;private set;}
    public Dictionary<string,string> PageValues(int page)=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["pagina"]=page.ToString(),["busca"]=Busca??""};
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public StockOptions Options{get;private set;}=new([],[],[],[]);
    public IReadOnlyList<PhaseRow> Phases{get;private set;}=[];
    public IReadOnlyList<StationRow> Stations{get;private set;}=[];
    public IReadOnlyList<ProductionOption> People{get;private set;}=[];
    public IReadOnlyList<PlanRow> Rows{get;private set;}=[];
    public PlanDetail? Detail{get;private set;}
    public bool Editor=>Novo || Editar || Copiar;
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || (Editar || Copiar) && !Id.HasValue || Novo && Id.HasValue)return BadRequest();
        try{
            await LoadAsync(ct);if(Id.HasValue && Detail is null)return NotFound();
            if(Editor){await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
                if(Detail is {} d){if(Editar && d.Plan.Situacao!="D")return BadRequest();Input=new(){ProdutoId=d.Plan.ProdutoId,Descricao=d.Plan.Descricao,Versao=d.Plan.Versao,Components=d.Components.Select(c=>new ComponentEntry{ProdutoId=c.ProdutoId,PorUnidade=c.PorUnidade,Sequencia=c.Sequencia}).ToList(),Steps=d.Steps.Select(e=>new StepEntry{Sequencia=e.Sequencia,FaseId=e.FaseId,PostoId=e.PostoId,ResponsavelId=e.ResponsavelId}).ToList()};}
            }
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
            if(ModelState.IsValid){var id=await catalog.SavePlanAsync(User,EmpresaId,EstabelecimentoId,new(Editar?Id:null,Input.ProdutoId,Input.Descricao,Input.Versao,Input.Components.Select(c=>new ComponentInput(c.ProdutoId,c.PorUnidade,c.Sequencia)).ToArray(),Input.Steps.Select(e=>new StepInput(e.Sequencia,e.FaseId,e.PostoId,e.ResponsavelId)).ToArray()),ct,usePhaseSettings:true);Message="Rascunho do roteiro salvo. Confira e libere a versão antes de criar uma ordem.";return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id=id});}
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Versão alterada ou já liberada. Atualize a consulta.");}catch(PostgresException e)when(e.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation){ModelState.AddModelError("","Confira os vínculos dos itens/etapas e a versão do roteiro.");}
        Novo=!Editar && !Copiar;await LoadAsync(ct);return Page();
    }
    public async Task<IActionResult> OnPostPublishAsync(long version,CancellationToken ct)
    {
        if(Id is null)return BadRequest();try{await catalog.PublishAsync(User,EmpresaId,EstabelecimentoId,Id.Value,version,ct);Message="Versão liberada. Alterações futuras exigem uma nova versão.";}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){Message=e.Message;}catch(CatalogConflictException){Message="Roteiro alterado. Atualize a consulta.";}return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id});
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Id is {} id)Detail=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,id,ct);
        if(!Editor && !Id.HasValue){var rows=await catalog.PlansAsync(User,EmpresaId,EstabelecimentoId,ct,new(Pagina,Busca));HasMore=rows.Count>50;Rows=rows.Take(50).ToArray();}
        if(Editor){
            Options=await stock.OptionsForProductionAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.Components.Select(c=>(Guid?)c.ProdutoId).Concat(Detail?.Components.Select(c=>(Guid?)c.ProdutoId)??[]).Append(Input.ProdutoId).Append(Detail?.Plan.ProdutoId)));
            Phases=await catalog.PhasesAsync(User,EmpresaId,EstabelecimentoId,ct,new(Selected:Input.Steps.Select(s=>s.FaseId).Concat(Detail?.Steps.Select(s=>s.FaseId)??[]).Distinct().ToArray()));
            Stations=await catalog.StationsAsync(User,EmpresaId,EstabelecimentoId,ct,new(Selected:Input.Steps.Select(s=>s.PostoId).Concat(Detail?.Steps.Select(s=>s.PostoId)??[]).Distinct().ToArray()));
            People=await catalog.PeopleAsync(User,EmpresaId,EstabelecimentoId,ct,new(Selected:Input.Steps.Select(s=>s.ResponsavelId).Concat(Detail?.Steps.Select(s=>s.ResponsavelId)??[]).Distinct().ToArray()));
        }
    }
    public sealed class Entry{public Guid ProdutoId{get;set;}public string Descricao{get;set;}="";public long Versao{get;set;}public List<ComponentEntry> Components{get;set;}=[new()];public List<StepEntry> Steps{get;set;}=[new(){Sequencia=10}];}
    public sealed class ComponentEntry{public Guid ProdutoId{get;set;}public int Sequencia{get;set;}[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal PorUnidade{get;set;}}
    public sealed class StepEntry{public int Sequencia{get;set;}public Guid FaseId{get;set;}public Guid PostoId{get;set;}public Guid ResponsavelId{get;set;}}
}

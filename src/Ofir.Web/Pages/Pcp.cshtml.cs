using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Estoque;
using Ofir.Web.ModelBinding;
using Dapper;

namespace Ofir.Web.Pages;
[Authorize]
public sealed class PcpModel(PcpService pcp,ProductionCatalogService catalog,ProductionOrderService orders,StockMovementService stock,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public string? Acao{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? RoteiroId{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public Guid? ProdutoFiltro{get;set;}
    [BindProperty(SupportsGet=true)]public DateTime? De{get;set;}
    [BindProperty(SupportsGet=true)]public DateTime? Ate{get;set;}
    [BindProperty(SupportsGet=true)]public int? Prioridade{get;set;}
    [BindProperty(SupportsGet=true)]public string? Situacao{get;set;}
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    [BindProperty]public Entry Input{get;set;}=new();
    [BindProperty]public Guid[] Selecionadas{get;set;}=[];
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public IReadOnlyList<DemandRow> Rows{get;private set;}=[];
    public DemandRow? Demand{get;private set;}
    public PlanDetail? Plan{get;private set;}
    public IReadOnlyList<PlanRow> Plans{get;private set;}=[];
    public StockOptions Options{get;private set;}=new([],[],[],[]);
    public ScheduleRow? Schedule{get;private set;}
    public OrderDetail? Order{get;private set;}
    public PcpSimulation? Simulation{get;private set;}
    public PcpMaterials? Materials{get;private set;}
    public IReadOnlyList<PlanningSetupRow> PlanningSetup{get;private set;}=[];
    public bool More{get;private set;}
    public bool Uncertain{get;private set;}
    public string LastCommand{get;private set;}="";
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString()};
    public Dictionary<string,string> ListRoutes=>new(Route()){["id"]="",["acao"]="",["roteiroId"]=""};
    public Dictionary<string,string> Route(string? action=null,Guid? id=null,int? page=null)=>new(Routes){["acao"]=action??"",["id"]=(id??Id)?.ToString()??"",["roteiroId"]=RoteiroId?.ToString()??"",["pagina"]=(page??Pagina).ToString(),["produtoFiltro"]=ProdutoFiltro?.ToString()??"",["de"]=De?.ToString("yyyy-MM-dd")??"",["ate"]=Ate?.ToString("yyyy-MM-dd")??"",["prioridade"]=Prioridade?.ToString()??"",["situacao"]=Situacao??"",["busca"]=Busca??""};
    public static string State(string state)=>state switch{"A"=>"Aberta","X"=>"Cancelada",_=>"Vinculada à OP"};
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || Acao is not (null or "Nova" or "Editar" or "Planejar" or "Liberar" or "Carga") || Acao=="Nova" && Id.HasValue || Acao is "Editar" or "Planejar" or "Liberar" && !Id.HasValue)return BadRequest();
        try{
            await LoadAsync(ct);Input.OperationId=Guid.NewGuid();
            if(Demand is {} d){Input.Reference=d.Referencia;Input.ProdutoId=d.ProdutoId;Input.Quantity=d.Quantidade;Input.Desejada=DateOnly.FromDateTime(d.Desejada);Input.Priority=d.Prioridade;Input.Version=d.Versao;Input.ScheduleVersion=Schedule?.Revisao??0;Input.ScheduleId=Schedule?.Id??Guid.Empty;
                if(Acao=="Planejar" && Plan is not null)Input.Stages=Plan.Steps.Select(x=>new StageEntry{Sequence=x.Sequencia,Day=Schedule?.Snapshot.Etapas.SingleOrDefault(s=>s.Sequencia==x.Sequencia)?.Dia??Input.Desejada}).ToList();
            }
            if(Acao=="Carga")Simulation=await pcp.SimulateAsync(User,EmpresaId,EstabelecimentoId,[],ct);
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return BadRequest(e.Message);}
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(x=>x.EmpresaId==EmpresaId && x.EstabelecimentoId==EstabelecimentoId);
        if(Acao is "Nova" or "Editar" or "Planejar" or "Liberar")await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
        if(Id is {} id){Demand=(await pcp.DemandsAsync(User,EmpresaId,EstabelecimentoId,new(Id:id),ct)).SingleOrDefault()??throw new AccessDeniedException();Schedule=await pcp.ScheduleAsync(User,EmpresaId,EstabelecimentoId,id,ct);
            if(Demand.OrdemId is {} order)Order=await orders.DetailsAsync(User,EmpresaId,EstabelecimentoId,order,ct);
        }
        if(Acao is "Nova" or "Editar" or "Liberar")Options=await stock.OptionsForProductionAsync(User,EmpresaId,EstabelecimentoId,ct,new Guid?[]{Input.ProdutoId,Demand?.ProdutoId,Input.DepositoId,Input.LoteId,Input.EnderecoId}.Where(x=>x.HasValue).Select(x=>x!.Value).ToArray());
        if(Acao=="Planejar"){
            var plan=RoteiroId??Schedule?.RoteiroId;if(plan is {} p)Plan=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,p,ct);
            if(Plan is not null)PlanningSetup=await pcp.PlanningSetupAsync(User,EmpresaId,EstabelecimentoId,Plan.Plan.Id,ct);
            var plans=await catalog.PlansAsync(User,EmpresaId,EstabelecimentoId,ct,new(PublishedOnly:true,Product:Demand?.ProdutoId,ConfiguredOnly:true));More=plans.Count>50;Plans=plans.Take(50).Where(x=>x.ProdutoId==Demand?.ProdutoId && x.ModeloConsumo==3).ToArray();
        }
        if(Id is null && Acao is not ("Nova" or "Carga")){var rows=await pcp.DemandsAsync(User,EmpresaId,EstabelecimentoId,new(Pagina,ProdutoFiltro,De,Ate,Prioridade,Situacao),ct);More=rows.Count>50;Rows=rows.Take(50).ToArray();}
    }
    public async Task<IActionResult> OnGetPlanningSetupAsync(CancellationToken ct)
    {
        Response.Headers.CacheControl="no-store";
        if(!ModelState.IsValid || Acao!="Planejar" || Id is null || RoteiroId is null)return BadRequest();
        try{await LoadAsync(ct);if(Plan is null)return NotFound();return Partial("_PcpPlanningSetup",this);}
        catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostAsync(string command,CancellationToken ct)
    {
        LastCommand=command;
        try{
            await LoadAsync(ct);if(!ModelState.IsValid)return Page();
            switch(command){
                case "Salvar":
                    Id=await pcp.SaveDemandAsync(User,EmpresaId,EstabelecimentoId,new(Id,Input.Reference,Input.ProdutoId,Input.Quantity,Input.Desejada,Input.Priority,Input.Version),ct,Input.OperationId);break;
                case "Cancelar" when Id is {} id:await pcp.CancelDemandAsync(User,EmpresaId,EstabelecimentoId,id,Input.Version,ct);break;
                case "Programar":
                    await pcp.SaveScheduleAsync(User,EmpresaId,EstabelecimentoId,Selection(),Input.ScheduleVersion,ct);break;
                case "Simular":Simulation=await pcp.SimulateAsync(User,EmpresaId,EstabelecimentoId,[Selection()],ct);return Page();
                case "SimularSelecao":Simulation=await pcp.SimulateAsync(User,EmpresaId,EstabelecimentoId,await SavedSelectionAsync(ct),ct);return Page();
                case "Materiais":
                    var selected=Id.HasValue?new[]{Selection()}:await SavedSelectionAsync(ct);Materials=await pcp.MaterialsAsync(User,EmpresaId,EstabelecimentoId,selected,ct);return Page();
                case "Liberar" when Demand is {} demand && Schedule is {} schedule:
                    var order=await orders.ReleaseDemandAsync(User,EmpresaId,EstabelecimentoId,new(demand.Id,Input.Version,Input.ScheduleId,new(Input.OperationId,schedule.RoteiroId,Input.Reference,Input.Quantity,Input.DepositoId,Input.EnderecoId,Input.LoteId)),ct);
                    TempData["StockCompletedOperation"]=Input.OperationId.ToString();return RedirectToPage("/Producao",new {EmpresaId,EstabelecimentoId,Id=order});
                default:return BadRequest();
            }
            TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Operação de PCP confirmada.";return RedirectToPage(Route());
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Registro alterado ou já vinculado. Atualize a consulta e confira antes de repetir.");}catch(IdempotencyConflictException){ModelState.AddModelError("","Chave já utilizada com outros dados. Confira a OP antes de iniciar outra operação.");}catch(StockInsufficientException){ModelState.AddModelError("","Material insuficiente. OP, vínculo e empenhos desta tentativa foram desfeitos. Confira novamente os materiais antes de repetir com a mesma chave.");}catch(PostgresException e)when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Referência de OP já usada. Confira as ordens existentes.");}catch(Exception e)when(e is NpgsqlException or TimeoutException){Uncertain=true;ModelState.AddModelError("","Resultado incerto. Preserve os dados e a chave; use Conferir resultado antes de reenviar.");}
        if(Uncertain)ViewData["OperationUncertain"]=true;
        return Page();
    }
    public async Task<IActionResult> OnPostStatusAsync(CancellationToken ct)
    {
        try{
            var tx=HttpContext.RequestServices.GetRequiredService<ApplicationTransaction>();
            var receipt=await tx.ReadConfirmedAsync(User,EmpresaId,EstabelecimentoId,["producao.gerir"],"producao.demanda.liberar",Input.OperationId,
                async(s,t)=>{await PcpServiceAuthorization(s,t);},async(s,id,t)=>{
                    if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.demandas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Demand AND ordem_id=@Order)",new{Company=EmpresaId,Branch=EstabelecimentoId,Demand=Id,Order=id},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();return id;
                },ct);
            if(receipt is not null){TempData["StockCompletedOperation"]=Input.OperationId.ToString();return RedirectToPage("/Producao",new {EmpresaId,EstabelecimentoId,Id=receipt.ResourceId});}
            ModelState.AddModelError("","Nenhuma confirmação encontrada. Confira os dados antes de reenviar com a mesma chave.");await LoadAsync(ct);return Page();
        }catch(AccessDeniedException){return Forbid();}
    }
    private async Task PcpServiceAuthorization(DbSession session,CancellationToken ct){if(!Id.HasValue || !await session.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.demandas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id)",new{Company=EmpresaId,Branch=EstabelecimentoId,Id},session.Transaction,cancellationToken:ct)))throw new AccessDeniedException();}
    private ScheduleInput Selection()
    {
        if(Demand is null)throw new CatalogValidationException("Selecione uma demanda.");
        if(Acao=="Liberar" && Schedule is {} saved)return new(Demand.Id,Input.Version,saved.RoteiroId,saved.Snapshot.Etapas.Select(x=>new StageDay(x.Sequencia,x.Dia)).ToArray());
        return new(Demand.Id,Input.Version,Plan?.Plan.Id??Guid.Empty,Input.Stages.Select(x=>new StageDay(x.Sequence,x.Day)).ToArray());
    }
    private async Task<ScheduleInput[]> SavedSelectionAsync(CancellationToken ct)
    {
        if(Selecionadas.Length is <1 or >100 || Selecionadas.Distinct().Count()!=Selecionadas.Length)throw new CatalogValidationException("Selecione até 100 demandas distintas com preparação salva.");
        var result=new List<ScheduleInput>();foreach(var id in Selecionadas){var d=(await pcp.DemandsAsync(User,EmpresaId,EstabelecimentoId,new(Id:id),ct)).SingleOrDefault()??throw new AccessDeniedException();var p=await pcp.ScheduleAsync(User,EmpresaId,EstabelecimentoId,id,ct)??throw new CatalogValidationException("Prepare e salve o plano das demandas selecionadas.");result.Add(new(id,d.Versao,p.RoteiroId,p.Snapshot.Etapas.Select(x=>new StageDay(x.Sequencia,x.Dia)).ToArray()));}return result.ToArray();
    }
    public sealed class Entry
    {
        public Guid OperationId{get;set;}public long Version{get;set;}public string Reference{get;set;}="";public Guid ProdutoId{get;set;}
        [ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantity{get;set;}
        public DateOnly Desejada{get;set;}=DateOnly.FromDateTime(DateTime.Today);public int Priority{get;set;}=3;
        public long ScheduleVersion{get;set;}public Guid ScheduleId{get;set;}public List<StageEntry> Stages{get;set;}=[];
        public Guid DepositoId{get;set;}public Guid? EnderecoId{get;set;}public Guid? LoteId{get;set;}
    }
    public sealed class StageEntry{public int Sequence{get;set;}public DateOnly Day{get;set;}}
}

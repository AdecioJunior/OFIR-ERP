using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Web.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace Ofir.Web.Pages;
[Authorize]
public sealed class ProducaoModel(ProductionOrderService orders,ProductionCatalogService catalog,StockMovementService stock,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? EtapaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? ApontamentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? RoteiroId{get;set;}
    [BindProperty(SupportsGet=true)]public string? Acao{get;set;}
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty(SupportsGet=true)]public string? BuscaRoteiro{get;set;}
    [BindProperty(SupportsGet=true)]public int PaginaRoteiro{get;set;}=1;
    public bool MorePlans{get;private set;}
    public Dictionary<string,string> PlanPageValues(int page)=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["novo"]="true",["paginaRoteiro"]=page.ToString(),["buscaRoteiro"]=BuscaRoteiro??""};
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public Guid ActorId=>AccessService.ActorId(User);
    public IReadOnlyList<ProductionOrder> Rows{get;private set;}=[];
    public IReadOnlyList<PlanRow> Plans{get;private set;}=[];
    public IReadOnlyList<ProductionOption> People{get;private set;}=[];
    public StockOptions Options{get;private set;}=new([],[],[],[]);
    public OrderDetail? Detail{get;private set;}
    public PlanDetail? Plan{get;private set;}
    public ProductionMaterialReview? MaterialReview{get;private set;}

    public bool Uncertain{get;private set;}
    public OrderStep? Step=>Detail?.Steps.SingleOrDefault(e=>e.Id==EtapaId);
    public IReadOnlyList<PlanComponent> PhaseComponents=>Detail?.Components.Where(c=>c.Sequencia==Step?.Sequencia).ToArray()??[];
    public bool CanApproveQuality{get;private set;}
    public bool Open=>Detail?.Order.Estado is "L" or "E";
    public static string State(string state)=>state switch{"C"=>"Concluída","E"=>"Em andamento","X"=>"Cancelada","F"=>"Encerrada",_=>"Liberada"};
    public bool Final=>Step is not null && Step==Detail!.Steps.Last();
    public bool Basic=>Step is {} step && BasicPhase(step);
    public bool BasicPhase(OrderStep step)=>Detail?.Order.ModeloConsumo==3 && !step.ExigeConsumo && !step.ControlaQuantidades && !step.GeraEntrada && !step.ExigeQualidade;
    public string ExecutionLabel(OrderStep step)=>step.Estado=="P"?"Iniciar fase":BasicPhase(step)?"Concluir fase":"Apontar quantidade";
    public bool OptionalObservations=>Acao is "Apontar" or "Iniciar";
    public string Title=>Novo?"Nova ordem de produção":Acao switch{"Iniciar"=>"Iniciar fase","Apontar"=>Basic?"Concluir fase":"Apontar produção","Estornar"=>"Estornar apontamento","Responsavel"=>"Alterar responsável","Empenhar"=>"Empenhar materiais","Liberar"=>"Liberar empenhos","Qualidade"=>"Aprovar produto produzido","Encerrar"=>"Encerrar ordem","Cancelar"=>"Cancelar ordem",_=>Id.HasValue?"Detalhes da ordem":"Ordens de produção"};
    private bool ValidAction=>Acao is null or "Iniciar" or "Apontar" or "Estornar" or "Responsavel" or "Empenhar" or "Liberar" or "Qualidade" or "Encerrar" or "Cancelar";
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || !ValidAction || Novo && Id.HasValue || Acao is not null && !Id.HasValue)return BadRequest();
        try{
            if(!await LoadAsync(ct))return NotFound();
            if(Novo || Acao is not null){await RequireActionAsync(ct);Input.OperationId=Guid.NewGuid();}
            if(Novo && Plan is not null)Input.RoteiroId=Plan.Plan.Id;
            if(Acao is "Apontar" or "Empenhar" && Step is not null) {
                Input.Quantity=Basic?0:Step.Meta-Step.Apontada;
                Input.Materials=PhaseComponents.Select(c=>{
                    var commitments=Detail!.Commitments?.Where(r=>r.EtapaId==Step.Id && r.ProdutoId==c.ProdutoId && r.Aberta>0).ToList()??[];
                    var position=commitments.FirstOrDefault();
                    var consumed=Detail.Consumption?.SingleOrDefault(r=>r.Sequencia==Step.Sequencia && r.ProdutoId==c.ProdutoId)?.Realizado??0;
                    return new MaterialEntry{ProdutoId=c.ProdutoId,Quantidade=Acao=="Empenhar"?Math.Max(0,c.PorUnidade*Detail.Order.Quantidade-consumed-commitments.Sum(r=>r.Aberta)):c.PorUnidade*Input.Quantity,DepositoId=position?.DepositoId??Guid.Empty,LoteId=position?.LoteId,EnderecoId=position?.EnderecoId};
                }).ToList();
            }
            if(Acao=="Qualidade")Input.Quantity=Detail!.Quality?.SingleOrDefault(q=>q.ApontamentoId==ApontamentoId)?.Pendente??0;
            if(Acao=="Responsavel" && Step is not null){Input.PersonId=Step.ResponsavelId;Input.Version=Step.Versao;}
            if(Novo && Plan is not null || Acao is "Apontar" or "Empenhar")Options=await stock.OptionsForProductionAsync(User,EmpresaId,EstabelecimentoId,ct,SelectedStock());
            if(Acao=="Responsavel")People=await catalog.PeopleAsync(User,EmpresaId,EstabelecimentoId,ct,new(Selected:[Input.PersonId]));
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnGetMaterialStockAsync(Guid material,int stockPage=1,CancellationToken ct=default)
    {
        if(!Novo || RoteiroId is null || material==Guid.Empty || !ModelState.IsValid)return BadRequest();
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
            var plan=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,RoteiroId.Value,ct);
            if(plan is null || plan.Plan.Situacao!="L" || !plan.Components.Any(c=>c.ProdutoId==material))return NotFound();
            var positions=await stock.PositionsAsync(User,EmpresaId,EstabelecimentoId,new(ProdutoId:material,Page:stockPage),ct);
            var scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
            var item=plan.Components.First(c=>c.ProdutoId==material);
            var returnUrl=Url.Page("/Producao",new {EmpresaId,EstabelecimentoId,novo=true,RoteiroId});
            Response.Headers.CacheControl="no-store";
            return new JsonResult(new {product=item.Produto,unit=item.Unidade,page=positions.Page,hasMore=positions.HasMore,
                stockUrl=Url.Page("/Estoque",new {EmpresaId,EstabelecimentoId,Produto=material,ReturnUrl=returnUrl}),
                entryUrl=scope.CanMoveStock?Url.Page("/Recebimentos",new {EmpresaId,EstabelecimentoId,Produto=material,Novo=true,ReturnUrl=returnUrl}):null,
                positions=positions.Rows.Select(r=>new {depot=r.Deposito,lot=r.Lote,address=r.Endereco,quality=LotQuality.Label(r.Qualidade),usable=r.Apto,physical=r.Fisico.ToString("0.######",System.Globalization.CultureInfo.GetCultureInfo("pt-BR")),reserved=r.Reservado.ToString("0.######",System.Globalization.CultureInfo.GetCultureInfo("pt-BR")),blocked=r.Bloqueado.ToString("0.######",System.Globalization.CultureInfo.GetCultureInfo("pt-BR")),available=r.Disponivel.ToString("0.######",System.Globalization.CultureInfo.GetCultureInfo("pt-BR")),unit=r.Unidade})});
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostReviewMaterialsAsync(CancellationToken ct)
    {
        if(!Novo || Acao is not null)return BadRequest();
        try{
            await RequireActionAsync(ct);
            // Esta consulta só precisa da quantidade; destino/referência serão exigidos na liberação.
            foreach(var entry in ModelState.Where(e=>e.Key!="Input.Quantity"))entry.Value?.Errors.Clear();
            if(Input.Quantity<=0 && (ModelState["Input.Quantity"]?.Errors.Count??0)==0)ModelState.AddModelError("Input.Quantity","Informe a quantidade que pretende produzir para conferir os materiais.");
            if(!await LoadAsync(ct))return NotFound();
            if(Request.Headers["X-Requested-With"]=="XMLHttpRequest") {
                if(MaterialReview is null)return Ofir.Web.Operations.HttpProblems.InvalidInput(HttpContext,"Informe uma quantidade válida para conferir os materiais.");
                Response.Headers.CacheControl="no-store";
                return Partial("_ProductionMaterialReview",this);
            }
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){if(Request.Headers["X-Requested-With"]=="XMLHttpRequest")return Ofir.Web.Operations.HttpProblems.InvalidInput(HttpContext,e.Message);ModelState.AddModelError("Input.Quantity",e.Message);return Page();}
    }
    public async Task<IActionResult> OnPostConfirmAsync(CancellationToken ct)
    {
        if(!ValidAction || !Novo && Acao is null)return BadRequest();
        try{
            await RequireActionAsync(ct);
            if(Acao=="Apontar" && !await LoadAsync(ct))return NotFound();
            if(!Novo && !OptionalObservations && string.IsNullOrWhiteSpace(Input.Reason))ModelState.AddModelError("Input.Reason","Informe o motivo operacional.");
            if(ModelState.IsValid){
                if(Novo){var plan=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,Input.RoteiroId,ct);if(plan?.Plan.ModeloConsumo!=3)throw new CatalogValidationException("Configure as fases e libere uma nova versão do roteiro para criar a ordem.");Id=await orders.CreateAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Input.RoteiroId,Input.Reference,Input.Quantity,Input.DepositoId,Input.EnderecoId,Input.LoteId),ct);}
                else if(Id is {} order){
                    switch(Acao){
                        case "Iniciar" when EtapaId is {} step:await orders.StartAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,step,Input.Reason??""),ct);break;
                        case "Apontar" when EtapaId is {} step:
                            if(Basic && Input.Quantity==0 && Input.Perdas==0 && Input.Materials.Count==0 && !Input.LiberarRestante && string.IsNullOrWhiteSpace(Input.MotivoPerda))await orders.CompletePhaseAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,step,Input.Reason??""),ct);
                            else await orders.ReportAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,step,Input.Quantity,Input.Reason??"",Input.Materials.Select(m=>new MaterialInput(m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId,m.Quantidade)).ToArray(),Input.LiberarRestante,Input.Perdas,Input.MotivoPerda??""),ct);break;
                        case "Empenhar" when EtapaId is {} step:await orders.ReserveAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,step,Input.Reason??"",Input.Materials.Select(m=>new MaterialInput(m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId,m.Quantidade)).ToArray()),ct);break;
                        case "Liberar" when EtapaId is {} step:await orders.ReleaseAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,step,Input.Reason??""),ct);break;
                        case "Estornar" when ApontamentoId is {} report:await orders.ReverseAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,report,Input.Reason??""),ct);break;
                        case "Qualidade" when ApontamentoId is {} report:await orders.ApproveQualityAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,report,Input.Quantity,Input.Reason??""),ct);break;
                        case "Encerrar":case "Cancelar":await orders.CloseAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,order,Acao=="Cancelar",Input.Reason??""),ct);break;
                        case "Responsavel" when EtapaId is {} step:await orders.AssignAsync(User,EmpresaId,EstabelecimentoId,order,step,Input.PersonId,Input.Version,ct);break;
                        default:return BadRequest();
                    }
                }else return BadRequest();
                if(Acao!="Responsavel")TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Operação de produção confirmada. Confira o andamento e os efeitos registrados.";return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id});
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Etapa alterada por outra operação. Atualize os detalhes.");}catch(StockInsufficientException){ModelState.AddModelError("",Novo?"A ordem não foi liberada porque não foi possível reservar todos os materiais. Confira abaixo o saldo de cada material e a quantidade que falta. Nenhum estoque foi reservado por esta tentativa.":"Saldo disponível insuficiente em uma das posições. Nada desta confirmação foi gravado.");}catch(IdempotencyConflictException){ModelState.AddModelError("","A chave já foi confirmada com outros dados. Confira o histórico antes de iniciar outra operação.");}catch(PostgresException e)when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","A referência da ordem já existe nesta unidade. Confira a consulta.");}catch(Exception e)when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{return await LoadAsync(ct)?Page():NotFound();}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("Input.Quantity",e.Message);return Page();}
    }
    private Task RequireActionAsync(CancellationToken ct)=>access.RequireAsync(User,EmpresaId,EstabelecimentoId,Novo || Acao is "Responsavel" or "Empenhar" or "Liberar" or "Encerrar" or "Cancelar"?"producao.gerir":Acao=="Estornar"?"producao.estornar":Acao=="Qualidade"?"estoque.qualidade":"producao.apontar",ct);
    private Guid[] SelectedStock()=>Ofir.Web.Operations.LookupState.Ids(Input.Materials.SelectMany(m=>new Guid?[]{m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId}).Concat(Plan?.Components.Select(c=>(Guid?)c.ProdutoId)??[]).Append(Plan?.Plan.ProdutoId).Append(Input.DepositoId).Append(Input.LoteId).Append(Input.EnderecoId));
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Novo){var plan=RoteiroId??(Input.RoteiroId==Guid.Empty?null:(Guid?)Input.RoteiroId);if(plan is {} selected){Plan=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,selected,ct);if(Plan is null)return false;}else{var plans=await catalog.PlansAsync(User,EmpresaId,EstabelecimentoId,ct,new(PaginaRoteiro,BuscaRoteiro,PublishedOnly:true));MorePlans=plans.Count>50;Plans=plans.Take(50).ToArray();}Options=await stock.OptionsForProductionAsync(User,EmpresaId,EstabelecimentoId,ct,SelectedStock());if(Plan?.Plan.ModeloConsumo==3 && Input.Quantity>0 && !(ModelState["Input.Quantity"]?.Errors.Count>0))MaterialReview=await orders.ReviewMaterialsAsync(User,EmpresaId,EstabelecimentoId,Plan.Plan.Id,Input.Quantity,ct);}
        else if(Id is {} id){Detail=await orders.DetailsAsync(User,EmpresaId,EstabelecimentoId,id,ct);if(Detail is null)return false;try{await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.qualidade",ct);CanApproveQuality=true;}catch(AccessDeniedException){}if(Acao is "Iniciar" or "Apontar" or "Responsavel" or "Empenhar" or "Liberar" && Step is null)return false;if(Acao is "Apontar" or "Empenhar")Options=await stock.OptionsForProductionAsync(User,EmpresaId,EstabelecimentoId,ct,SelectedStock());if(Acao=="Responsavel")People=await catalog.PeopleAsync(User,EmpresaId,EstabelecimentoId,ct);}
        else Rows=await orders.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,ct);
        return true;
    }
    public sealed class Entry{public Guid OperationId{get;set;}[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantity{get;set;}[StringLength(300)]public string? Reason{get;set;}public Guid RoteiroId{get;set;}public string Reference{get;set;}="";public Guid DepositoId{get;set;}public Guid? LoteId{get;set;}public Guid? EnderecoId{get;set;}public Guid PersonId{get;set;}public long Version{get;set;}[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Perdas{get;set;}[StringLength(300)]public string? MotivoPerda{get;set;}public bool LiberarRestante{get;set;}public List<MaterialEntry> Materials{get;set;}=[];}
    public sealed class MaterialEntry{[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantidade{get;set;}public Guid ProdutoId{get;set;}public Guid DepositoId{get;set;}public Guid? LoteId{get;set;}public Guid? EnderecoId{get;set;}}
}

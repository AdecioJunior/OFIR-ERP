using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class RequisicoesModel(PurchaseOrderService orders,StockMovementService stock,PartnerService partners,AccessService access,ProductionCatalogService catalog,ProductionOrderService production):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public string? Acao{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public int HistoricoPagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    [BindProperty(SupportsGet=true)]public string? Situacao{get;set;}
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public RequisitionDetail? Detail{get;private set;}
    public RequisitionPage Rows{get;private set;}=new([],false,1);
    public IReadOnlyList<PartnerRow> Suppliers{get;private set;}=[];
    public IReadOnlyList<StockProductOption> Products{get;private set;}=[];
    public bool Uncertain{get;private set;}
    public bool CanConvert=>Scope.CanManagePurchases&&Scope.CanConsultPurchases;
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString()};
    public Dictionary<string,string> Route(string? action=null,Guid? id=null,int? page=null,int? historyPage=null)=>new(Routes){["id"]=(id??Id)?.ToString()??"",["acao"]=action??"",["pagina"]=(page??Pagina).ToString(),["historicoPagina"]=(historyPage??HistoricoPagina).ToString(),["busca"]=Busca??"",["situacao"]=Situacao??""};
    public Dictionary<string,string> ListRoute=>new(Route()){["id"]="",["acao"]="",["historicoPagina"]="1"};
    public string Title=>Acao switch{"Nova"=>"Nova requisição de compra","Editar"=>"Editar requisição","Cancelar"=>"Cancelar requisição","Converter"=>"Gerar pedido de compra",_=>Id.HasValue?"Requisição de compra":"Requisições de compra"};
    private bool ValidRoute=>Pagina is >=1 and <=100000 && HistoricoPagina is >=1 and <=100000
        && Busca?.Length is not >150 && (Situacao is null or "" or "Aberta" or "Cancelada" or "Convertida")
        && (Acao is null or "Nova" or "Editar" or "Cancelar" or "Converter")
        && (Acao!="Nova"||!Id.HasValue) && (Acao is not ("Editar" or "Cancelar" or "Converter")||Id.HasValue);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid||!ValidRoute)return BadRequest();
        try{
            await LoadAsync(ct);Input.OperationId=Guid.NewGuid();
            if(Detail is {} closed&&!closed.Requisicao.Aberta&&Acao is "Editar" or "Cancelar" or "Converter"){
                Message="Esta requisição já foi encerrada. Consulte seu histórico e o pedido vinculado.";return RedirectToPage(Route());
            }
            if(Detail is {} d){Input.Reference=d.Requisicao.Referencia;Input.Necessaria=DateOnly.FromDateTime(d.Requisicao.Necessaria);Input.Prevista=Input.Necessaria;Input.Reason=Acao=="Cancelar"?"":d.Requisicao.Justificativa;Input.Version=d.Requisicao.Versao;Input.Items=d.Itens.Select(x=>new ComprasModel.Item{Id=x.Id,ProdutoId=x.ProdutoId,Quantidade=x.Quantidade}).ToList();}
            if(Acao=="Nova")Input.Items=[new()];
            await ChoicesAsync(ct);return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return BadRequest(e.Message);}
    }
    public async Task<IActionResult> OnPostFromAssistantAsync(Guid roteiroId,string? quantidade,CancellationToken ct)
    {
        Response.Headers.CacheControl="no-store, private";
        try
        {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.requisicoes.consultar",ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.requisicoes.gerir",ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
            if(!ModelState.IsValid||!ValidRoute||Acao!="Nova"||Id.HasValue||roteiroId==Guid.Empty
                ||!decimal.TryParse(quantidade,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var requested))return BadRequest();
            await LoadAsync(ct);
            var detail=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,roteiroId,ct);
            if(detail is null)throw new AccessDeniedException();
            // Recalcular no servidor: números e materiais do navegador não compõem a requisição.
            var review=await production.ReviewMaterialsAsync(User,EmpresaId,EstabelecimentoId,roteiroId,requested,ct);
            var missing=review.Materials.Where(m=>m.Falta>0).ToArray();
            if(missing.Length==0)
            {
                Message="A disponibilidade foi atualizada e não há materiais em falta para essa quantidade. Nenhuma requisição foi criada.";
                return RedirectToPage("/Estoque",new {EmpresaId,EstabelecimentoId});
            }
            if(missing.Length>100)throw new CatalogValidationException("Prepare requisições com até cem materiais por vez.");
            var code=detail.Plan.Produto.Split(" — ",2,StringSplitOptions.None)[0];
            var number=review.Quantidade.ToString("0.######",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
            var reference=$"Materiais {code} · {number} {detail.Plan.Unidade}";
            Input=new Entry
            {
                OperationId=Guid.NewGuid(),Reference=reference.Length>80?reference[..80]:reference,
                Reason=$"Materiais para produzir {number} {detail.Plan.Unidade} de {code}, conforme ficha v{detail.Plan.Numero}.",
                Items=missing.Select(m=>new ComprasModel.Item{ProdutoId=m.ProdutoId,Quantidade=m.Falta}).ToList()
            };
            ModelState.Clear();
            await ChoicesAsync(ct);
            Message="Conferência atualizada. Revise os materiais e o prazo; a requisição será registrada somente ao salvar.";
            return Page();
        }
        catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){return BadRequest(e.Message);}
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.requisicoes.consultar",ct);
        Scope=(await access.ListScopesAsync(User,ct)).Single(x=>x.EmpresaId==EmpresaId&&x.EstabelecimentoId==EstabelecimentoId);
        if(Acao is "Nova" or "Editar" or "Cancelar")await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.requisicoes.gerir",ct);
        if(Acao=="Converter"){
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.gerir",ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.consultar",ct);
        }
        if(Id is {} id)Detail=await orders.RequisitionDetailsAsync(User,EmpresaId,EstabelecimentoId,id,HistoricoPagina,ct);
        else if(Acao is null)Rows=await orders.RequisitionsAsync(User,EmpresaId,EstabelecimentoId,Pagina,Busca,Situacao,ct);
    }
    private async Task ChoicesAsync(CancellationToken ct)
    {
        if(Acao is "Nova" or "Editar")Products=await stock.ProductsForPurchasesAsync(User,EmpresaId,EstabelecimentoId,Input.Items.Select(x=>x.ProdutoId).Where(x=>x!=Guid.Empty).Distinct().ToArray(),ct,"compras.requisicoes.consultar");
        if(Acao=="Converter"){
            Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"compras.consultar",ct,Input.FornecedorId==Guid.Empty?[]:[Input.FornecedorId]);
            Products=Detail!.Itens.Select(x=>new StockProductOption(x.ProdutoId,x.Produto,x.Unidade,false)).DistinctBy(x=>x.Id).ToArray();
        }
    }
    public Task<IActionResult> OnPostRemoveAsync(int item,CancellationToken ct)=>OnPostAsync("Remover",item,ct);
    public async Task<IActionResult> OnPostAsync(string command,int? item,CancellationToken ct)
    {
        if(!ValidRoute||Input.Items.Count>100)return BadRequest();
        try{
            await LoadAsync(ct);
            if(command is "Adicionar" or "Remover"){
                if(Acao is not ("Nova" or "Editar"))return BadRequest();
                ModelState.Clear();
                if(command=="Adicionar"&&Input.Items.Count<100)Input.Items.Add(new());
                else if(command=="Remover"&&item is {} n&&n>=0&&n<Input.Items.Count&&Input.Items.Count>1)Input.Items.RemoveAt(n);
                await ChoicesAsync(ct);return Page();
            }
            if(ModelState.IsValid){
                if(command=="Salvar"&&Acao is "Nova" or "Editar"){
                    Id=await orders.SaveRequisitionAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Id,Input.Version,Input.Reference,Input.Necessaria,Input.Reason,Input.Items.Select(x=>new RequisitionItemInput(x.ProdutoId,x.Quantidade)).ToArray()),ct);
                    Message="Requisição registrada.";
                }else if(command=="Cancelar"&&Acao=="Cancelar"&&Id is {} cancelId){
                    await orders.CancelRequisitionAsync(User,EmpresaId,EstabelecimentoId,cancelId,Input.Version,Input.OperationId,Input.Reason,ct);Message="Requisição cancelada.";
                }else if(command=="Converter"&&Acao=="Converter"&&Id is {} requestId){
                    var order=await orders.ConvertRequisitionAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,requestId,Input.Version,Input.FornecedorId,Input.Prevista,Input.Items.Select(x=>new RequisitionPriceInput(x.Id??Guid.Empty,x.PrecoUnitario)).ToArray()),ct);
                    TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Pedido gerado a partir da requisição.";
                    return RedirectToPage("/Compras",new{empresaId=EmpresaId,estabelecimentoId=EstabelecimentoId,id=order});
                }else return BadRequest();
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();return RedirectToPage(Route());
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Requisição alterada, cancelada ou com pedido já gerado. Atualize a consulta antes de confirmar.");}
        catch(IdempotencyConflictException){ModelState.AddModelError("","Chave já utilizada com outros dados. Confira o resultado antes de iniciar outra operação.");}
        catch(Exception e)when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{await ChoicesAsync(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public sealed class Entry
    {
        public Guid OperationId{get;set;}public long Version{get;set;}public string Reference{get;set;}="";
        public DateOnly Necessaria{get;set;}=DateOnly.FromDateTime(DateTime.Today);public string Reason{get;set;}="";
        public Guid FornecedorId{get;set;}public DateOnly Prevista{get;set;}=DateOnly.FromDateTime(DateTime.Today);
        public List<ComprasModel.Item> Items{get;set;}=[];
    }
}

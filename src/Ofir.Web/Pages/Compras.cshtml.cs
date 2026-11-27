using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Web.ModelBinding;
namespace Ofir.Web.Pages;
[Authorize]
public sealed class ComprasModel(PurchaseOrderService orders,StockMovementService stock,PartnerService partners,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public string? Acao{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public int HistoricoPagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? FornecedorId{get;set;}
    [BindProperty(SupportsGet=true)]public bool? Cancelados{get;set;}
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public PurchaseDetail? Detail{get;private set;}
    public Guid? RequisitionId{get;private set;}
    public Guid? QuotationId{get;private set;}
    public PurchasePage Rows{get;private set;}=new([],false,1);
    public IReadOnlyList<PartnerRow> Suppliers{get;private set;}=[];
    public IReadOnlyList<StockProductOption> Products{get;private set;}=[];
    public bool Uncertain{get;private set;}
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString()};
    public Dictionary<string,string> Route(string? action=null,Guid? id=null,int? page=null,int? history=null)=>new(Routes){["id"]=(id??Id)?.ToString()??"",["acao"]=action??"",["pagina"]=(page??Pagina).ToString(),["historicoPagina"]=(history??HistoricoPagina).ToString(),["busca"]=Busca??"",["fornecedorId"]=FornecedorId?.ToString()??"",["cancelados"]=Cancelados?.ToString()??""};
    public Dictionary<string,string> ListRoute=>new(Route()){["id"]="",["acao"]=""};
    public string Title=>Acao switch{"Nova"=>"Novo pedido de compra","Editar"=>"Editar pedido de compra","Cancelar"=>"Cancelar saldo do pedido","Enviar"=>"Enviar pedido para aprovação","Aprovar"=>"Aprovar pedido de compra","Reprovar"=>"Reprovar pedido de compra","Copiar"=>"Copiar pedido de compra",_=>Id.HasValue?"Pedido de compra":"Pedidos de compra"};
    private bool ValidRoute=>Pagina is >=1 and <=100000&&HistoricoPagina is >=1 and <=100000&&Busca?.Length is not >150
        &&(Acao is null or "Nova" or "Editar" or "Cancelar" or "Enviar" or "Aprovar" or "Reprovar" or "Copiar")
        &&(Acao!="Nova"||!Id.HasValue)&&(Acao is null or "Nova"||Id.HasValue);
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid||!ValidRoute)return BadRequest();
        try{
            await LoadAsync(ct);Input.OperationId=Guid.NewGuid();
            if(Detail is {} current&&(Acao=="Editar"&&!current.Pedido.PodeEditar||Acao=="Enviar"&&(current.Pedido.Cancelado||current.Pedido.Aprovacao is not ("R" or "N"))||Acao is "Aprovar" or "Reprovar"&&(current.Pedido.Cancelado||current.Pedido.Aprovacao!="P"))){Message="Consulte a situação atual do pedido. Pedido aprovado não pode ser alterado; use cancelamento e cópia para corrigir.";return RedirectToPage(Route());}
            if(Detail is {} d){Input.Reference=d.Pedido.Referencia;Input.FornecedorId=d.Pedido.FornecedorId;Input.Prevista=DateOnly.FromDateTime(d.Pedido.Prevista);Input.Version=d.Pedido.Versao;Input.Items=d.Itens.Select(x=>new Item{Id=x.Id,ProdutoId=x.ProdutoId,Quantidade=x.Quantidade,PrecoUnitario=x.PrecoUnitario}).ToList();}
            if(Acao=="Nova")Input.Items=[new()];await ChoicesAsync(ct);return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return BadRequest(e.Message);}
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(x=>x.EmpresaId==EmpresaId&&x.EstabelecimentoId==EstabelecimentoId);
        if(Acao is "Nova" or "Editar" or "Cancelar" or "Enviar" or "Copiar")await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.gerir",ct);
        if(Acao is "Aprovar" or "Reprovar")await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.aprovar",ct);
        if(Id is {} id){Detail=await orders.DetailsAsync(User,EmpresaId,EstabelecimentoId,id,ct,historyPage:HistoricoPagina);if(Scope.CanConsultRequisitions){RequisitionId=await orders.RequisitionOriginAsync(User,EmpresaId,EstabelecimentoId,id,ct);QuotationId=await orders.QuotationOriginAsync(User,EmpresaId,EstabelecimentoId,id,ct);}}
        else if(Acao is null)Rows=await orders.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,Busca,FornecedorId,Cancelados,ct);
    }
    private async Task ChoicesAsync(CancellationToken ct)
    {
        Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"compras.consultar",ct,new Guid?[]{Input.FornecedorId,FornecedorId}.Where(x=>x.HasValue&&x.Value!=Guid.Empty).Select(x=>x!.Value).ToArray());
        if(Acao is "Nova" or "Editar")Products=await stock.ProductsForPurchasesAsync(User,EmpresaId,EstabelecimentoId,Input.Items.Select(x=>x.ProdutoId).Where(x=>x!=Guid.Empty).Distinct().ToArray(),ct);
    }
    public Task<IActionResult> OnPostRemoveAsync(int item,CancellationToken ct)=>OnPostAsync("Remover",item,ct);
    public async Task<IActionResult> OnPostAsync(string command,int? item,CancellationToken ct)
    {
        if(!ValidRoute||Input.Items.Count>100)return BadRequest();
        try{
            await LoadAsync(ct);
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,Acao is "Aprovar" or "Reprovar"?"compras.aprovar":"compras.gerir",ct);
            if(command is "Adicionar" or "Remover"){
                if(Acao is not ("Nova" or "Editar")||Detail is {} locked&&!locked.Pedido.PodeEditar)return BadRequest();
                ModelState.Clear();if(Input.Items.Count>100)return BadRequest();
                if(command=="Adicionar"&&Input.Items.Count<100)Input.Items.Add(new());
                else if(command=="Remover"&&item is {} n&&n>=0&&n<Input.Items.Count&&Input.Items.Count>1)Input.Items.RemoveAt(n);
                await ChoicesAsync(ct);return Page();
            }
            if(ModelState.IsValid){
                if(command=="Salvar"&&Acao is "Nova" or "Editar")Id=await orders.SaveAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Id,Input.Version,Input.Reference,Input.FornecedorId,Input.Prevista,Input.Items.Select(x=>new PurchaseItemInput(x.Id,x.ProdutoId,x.Quantidade,x.PrecoUnitario)).ToArray()),ct);
                else if(command=="Cancelar"&&Acao=="Cancelar"&&Id is {} id)await orders.CancelAsync(User,EmpresaId,EstabelecimentoId,id,Input.Version,Input.OperationId,Input.Reason,ct);
                else if(command=="Enviar"&&Acao=="Enviar"&&Id is {} submit)await orders.SubmitPurchaseAsync(User,EmpresaId,EstabelecimentoId,submit,Input.Version,Input.OperationId,ct);
                else if(command=="Aprovar"&&Acao=="Aprovar"&&Id is {} approve)await orders.DecidePurchaseAsync(User,EmpresaId,EstabelecimentoId,approve,Input.Version,Input.OperationId,true,null,ct);
                else if(command=="Reprovar"&&Acao=="Reprovar"&&Id is {} reject)await orders.DecidePurchaseAsync(User,EmpresaId,EstabelecimentoId,reject,Input.Version,Input.OperationId,false,Input.Reason,ct);
                else if(command=="Copiar"&&Acao=="Copiar"&&Id is {} source){Id=await orders.CopyPurchaseAsync(User,EmpresaId,EstabelecimentoId,source,Input.Version,Input.OperationId,ct);TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Cópia criada como novo rascunho. Confira fornecedor, materiais, quantidades, preços e prazo antes de enviar para aprovação.";return RedirectToPage(Route("Editar"));}
                else return BadRequest();
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Pedido de compra atualizado.";return RedirectToPage(Route());
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Pedido alterado por outra operação ou cancelado. Atualize a consulta antes de salvar.");}catch(IdempotencyConflictException){ModelState.AddModelError("","Chave já utilizada com outros dados. Confira o resultado antes de iniciar outra operação.");}catch(Exception e)when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{await ChoicesAsync(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public sealed class Entry
    {
        public Guid OperationId{get;set;}public long Version{get;set;}public string Reference{get;set;}="";public Guid FornecedorId{get;set;}public DateOnly Prevista{get;set;}=DateOnly.FromDateTime(DateTime.Today);public string Reason{get;set;}="";public List<Item> Items{get;set;}=[];
    }
    public sealed class Item
    {
        public Guid? Id{get;set;}public Guid ProdutoId{get;set;}
        [ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantidade{get;set;}
        [ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal PrecoUnitario{get;set;}
    }
}

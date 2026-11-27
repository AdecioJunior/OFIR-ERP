using Ofir.Compras;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Web.ModelBinding;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class RecebimentosModel(StockReceiptService receipts,StockMovementService stock,AccessService access,PartnerService partners,PurchaseOrderService purchases):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? PedidoCompraId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Produto{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Deposito{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public int HistoricoPagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? ReturnUrl{get;set;}
    [BindProperty]public ReceiptEntry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public StockOptions Options{get;private set;}=new([],[],[],[]);
    public IReadOnlyList<PartnerRow> Suppliers{get;private set;}=[];
    public StockPage<ReceiptRow> Rows{get;private set;}=new([],false,1);
    public ReceiptDetail? Detail{get;private set;}
    public PurchaseDetail? PurchaseOrder{get;private set;}
    public Guid? PurchaseOrigin{get;private set;}
    public PurchaseDetail? OriginOrder{get;private set;}
    public bool Reviewing{get;private set;}
    public bool Uncertain{get;private set;}
    public string Title=>Novo?Reviewing?"Conferir entrada":"Nova entrada de estoque":Id.HasValue?"Detalhes do recebimento":"Recebimentos de materiais";
    public int MaterialCount=>Input.Items.Where(i=>i.ProdutoId!=Guid.Empty).Select(i=>i.ProdutoId).Distinct().Count();
    public IReadOnlyList<ReceiptUnitTotal> UnitTotals=>Input.Items.Where(i=>i.Quantity>0&&i.Quantity<=StockMovementService.MaxQuantity&&decimal.Round(i.Quantity,6)==i.Quantity)
        .Join(Options.Products,i=>i.ProdutoId,p=>p.Id,(i,p)=>new{p.Unidade,i.Quantity})
        .GroupBy(i=>i.Unidade).OrderBy(g=>g.Key,StringComparer.Ordinal)
        .Select(g=>new ReceiptUnitTotal(g.Key,g.Sum(i=>i.Quantity))).ToArray();
    public sealed record ReceiptUnitTotal(string Unit,decimal Quantity);
    public string DetailStatus=>Detail is not {} d?"":d.Items.All(i=>i.Estornada==i.Quantity)?"Estornado":d.Items.Any(i=>i.Estornada>0)?"Parcialmente estornado":"Confirmado";
    public string DetailStatusClass=>DetailStatus switch{"Confirmado"=>"is-confirmed","Estornado"=>"is-reversed",_=>"is-partial"};
    public IReadOnlyList<ReceiptBalanceTotal> DetailTotals=>Detail?.Items.GroupBy(i=>i.Unidade).OrderBy(g=>g.Key,StringComparer.Ordinal)
        .Select(g=>new ReceiptBalanceTotal(g.Key,g.Sum(i=>i.Quantity),g.Sum(i=>i.Estornada),g.Sum(i=>i.Quantity-i.Estornada))).ToArray()??[];
    public IReadOnlyList<OrderRemainingTotal> OriginTotals=>OriginOrder?.Itens.GroupBy(i=>i.Unidade).OrderBy(g=>g.Key,StringComparer.Ordinal)
        .Select(g=>new OrderRemainingTotal(g.Key,g.Sum(i=>i.Pendente),g.Sum(i=>i.Cancelada))).ToArray()??[];
    public sealed record ReceiptBalanceTotal(string Unit,decimal Received,decimal Reversed,decimal Net);
    public sealed record OrderRemainingTotal(string Unit,decimal Pending,decimal Canceled);
    private bool ValidUrl=>ModelState.IsValid && HistoricoPagina is >=1 and <=100000 && !(Novo && Id.HasValue) && (ReturnUrl is null || Url.IsLocalUrl(ReturnUrl));
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ValidUrl)return BadRequest();
        try{
            if(Novo){await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);Input.OperationId=Guid.NewGuid();Input.DepositoId=Deposito??Guid.Empty;Input.Items=[new(){ProdutoId=Produto??Guid.Empty}];                if(PedidoCompraId is {} order){PurchaseOrder=await purchases.DetailsAsync(User,EmpresaId,EstabelecimentoId,order,ct,"compras.receber");if(!PurchaseOrder.Pedido.PodeReceber)throw new CatalogValidationException("O pedido precisa estar aprovado antes de receber materiais.");if(PurchaseOrder.Pedido.Cancelado||PurchaseOrder.Itens.All(x=>x.Pendente==0))throw new CatalogValidationException("Pedido sem saldo disponível para receber.");Input.FornecedorId=PurchaseOrder.Pedido.FornecedorId;Input.Reason=$"Recebimento do pedido de compra {PurchaseOrder.Pedido.Numero:000000}";Input.Items=PurchaseOrder.Itens.Where(x=>x.Pendente>0).Select(x=>new ReceiptItemEntry{PedidoItemId=x.Id,ProdutoId=x.ProdutoId,Quantity=x.Pendente}).ToList();}}
            return await LoadAsync(ct)?Page():NotFound();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    private ReceiptInput Command()=>new(Input.OperationId,Input.DepositoId,Input.FornecedorId,Input.Documento,Input.Reason,Input.Items.Select(i=>new ReceiptItemInput(i.ProdutoId,i.Quantity,i.DepositoId,i.LoteId,i.EnderecoId)).ToArray());
    private PurchaseReceive PurchaseCommand()=>new(PedidoCompraId??throw new CatalogValidationException("Selecione um pedido de compra."),Command(),Input.Items.Select(x=>x.PedidoItemId??Guid.Empty).ToArray());
    public Task<IActionResult> OnPostReviewAsync(CancellationToken ct)=>SubmitAsync(false,ct);
    public Task<IActionResult> OnPostConfirmAsync(CancellationToken ct)=>SubmitAsync(true,ct);
    private async Task<IActionResult> SubmitAsync(bool confirm,CancellationToken ct)
    {
        if(Id.HasValue || Input.Items.Count>StockReceiptService.MaxItems || ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl))return BadRequest();Novo=true;
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);
            if(ModelState.IsValid){
                if(confirm){
                    var id=PedidoCompraId.HasValue?await purchases.ReceiveAsync(User,EmpresaId,EstabelecimentoId,PurchaseCommand(),ct):await receipts.ReceiveAsync(User,EmpresaId,EstabelecimentoId,Command(),ct);
                    TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Recebimento confirmado. Todos os itens foram registrados no estoque.";
                    return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id=id,ReturnUrl});
                }
                if(PedidoCompraId.HasValue)await purchases.ReviewReceiptAsync(User,EmpresaId,EstabelecimentoId,PurchaseCommand(),ct);else await receipts.ReviewAsync(User,EmpresaId,EstabelecimentoId,Command(),ct);Reviewing=true;
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(IdempotencyConflictException){ModelState.AddModelError("","Esta chave já foi confirmada com outros dados. Confira os recebimentos antes de iniciar outra entrada.");}
        catch(Exception e)when(e is NpgsqlException or TimeoutException){
            if(confirm){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
            ModelState.AddModelError("","Não foi possível conferir a entrada agora. O preenchimento foi preservado; tente conferir novamente.");
        }
        try{return await LoadAsync(ct)?Page():NotFound();}catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostEditAsync(CancellationToken ct)
    {
        if(Id.HasValue || Input.Items.Count>StockReceiptService.MaxItems || ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl))return BadRequest();Novo=true;
        try{await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);return await LoadAsync(ct)?Page():NotFound();}catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostAddAsync(CancellationToken ct)=>await ChangeItemsAsync(null,ct);
    public async Task<IActionResult> OnPostRemoveAsync(int item,CancellationToken ct)=>await ChangeItemsAsync(item,ct);
    private async Task<IActionResult> ChangeItemsAsync(int? item,CancellationToken ct)
    {
        if(Id.HasValue || Input.Items.Count>StockReceiptService.MaxItems || ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl))return BadRequest();Novo=true;
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);
            foreach(var value in ModelState.Values)value.Errors.Clear();
            if(item is {} index){if(index<0 || index>=Input.Items.Count)return BadRequest();Input.Items.RemoveAt(index);ModelState.Clear();}
            else if(Input.Items.Count<StockReceiptService.MaxItems){if(PedidoCompraId is {} order){var purchase=await purchases.DetailsAsync(User,EmpresaId,EstabelecimentoId,order,ct,"compras.receber");var line=purchase.Itens.FirstOrDefault(x=>x.Pendente>0);Input.Items.Add(new(){PedidoItemId=line?.Id,ProdutoId=line?.ProdutoId??Guid.Empty});}else Input.Items.Add(new());}
            else ModelState.AddModelError("",$"O recebimento aceita até {StockReceiptService.MaxItems} itens.");
            if(Input.Items.Count==0)Input.Items.Add(new());
            return await LoadAsync(ct)?Page():NotFound();
        }catch(AccessDeniedException){return Forbid();}
    }
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Novo&&PedidoCompraId is {} order)PurchaseOrder=await purchases.DetailsAsync(User,EmpresaId,EstabelecimentoId,order,ct,"compras.receber");
        if(Novo){Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.Items.SelectMany(i=>new Guid?[]{i.ProdutoId,i.DepositoId,i.LoteId,i.EnderecoId}).Append(Input.DepositoId)));Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"estoque.consultar",ct,Ofir.Web.Operations.LookupState.Ids(Input.FornecedorId));}
        else if(Id is {} id){Detail=await receipts.DetailsAsync(User,EmpresaId,EstabelecimentoId,id,ct,HistoricoPagina);if(Detail is null)return false;try{PurchaseOrigin=await purchases.ReceiptOriginAsync(User,EmpresaId,EstabelecimentoId,id,ct);if(PurchaseOrigin is {} orderId)OriginOrder=await purchases.DetailsAsync(User,EmpresaId,EstabelecimentoId,orderId,ct);}catch(AccessDeniedException){PurchaseOrigin=null;OriginOrder=null;}}
        else Rows=await receipts.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,ct);
        return true;
    }
    public sealed class ReceiptEntry
    {
        public Guid OperationId{get;set;}
        public Guid DepositoId{get;set;}
        public Guid? FornecedorId{get;set;}
        [StringLength(120)]public string? Documento{get;set;}
        [Required(ErrorMessage="Informe o motivo da entrada."),StringLength(300)]public string Reason{get;set;}="";
        public List<ReceiptItemEntry> Items{get;set;}=[];
    }
    public sealed class ReceiptItemEntry
    {
        public Guid? PedidoItemId{get;set;}
        public Guid ProdutoId{get;set;}
        public Guid? DepositoId{get;set;}
        public Guid? LoteId{get;set;}
        public Guid? EnderecoId{get;set;}
        [ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantity{get;set;}
    }
}

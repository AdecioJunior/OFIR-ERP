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
public sealed class RecebimentosModel(StockReceiptService receipts,StockMovementService stock,AccessService access,PartnerService partners):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public bool Novo{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Produto{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Deposito{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? ReturnUrl{get;set;}
    [BindProperty]public ReceiptEntry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public StockOptions Options{get;private set;}=new([],[],[],[]);
    public IReadOnlyList<PartnerRow> Suppliers{get;private set;}=[];
    public StockPage<ReceiptRow> Rows{get;private set;}=new([],false,1);
    public ReceiptDetail? Detail{get;private set;}
    public bool Reviewing{get;private set;}
    public bool Uncertain{get;private set;}
    public string Title=>Novo?Reviewing?"Conferir entrada":"Nova entrada":Id.HasValue?"Detalhes do recebimento":"Recebimentos de materiais";
    private bool ValidUrl=>ModelState.IsValid && !(Novo && Id.HasValue) && (ReturnUrl is null || Url.IsLocalUrl(ReturnUrl));
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ValidUrl)return BadRequest();
        try{
            if(Novo){await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);Input.OperationId=Guid.NewGuid();Input.DepositoId=Deposito??Guid.Empty;Input.Items=[new(){ProdutoId=Produto??Guid.Empty}];}
            return await LoadAsync(ct)?Page():NotFound();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    private ReceiptInput Command()=>new(Input.OperationId,Input.DepositoId,Input.FornecedorId,Input.Documento,Input.Reason,Input.Items.Select(i=>new ReceiptItemInput(i.ProdutoId,i.Quantity,i.DepositoId,i.LoteId,i.EnderecoId)).ToArray());
    public Task<IActionResult> OnPostReviewAsync(CancellationToken ct)=>SubmitAsync(false,ct);
    public Task<IActionResult> OnPostConfirmAsync(CancellationToken ct)=>SubmitAsync(true,ct);
    private async Task<IActionResult> SubmitAsync(bool confirm,CancellationToken ct)
    {
        if(Id.HasValue || Input.Items.Count>StockReceiptService.MaxItems || ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl))return BadRequest();Novo=true;
        try{
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);
            if(ModelState.IsValid){
                if(confirm){
                    var id=await receipts.ReceiveAsync(User,EmpresaId,EstabelecimentoId,Command(),ct);
                    TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Recebimento confirmado. Todos os itens foram registrados no estoque.";
                    return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id=id,ReturnUrl});
                }
                await receipts.ReviewAsync(User,EmpresaId,EstabelecimentoId,Command(),ct);Reviewing=true;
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
            else if(Input.Items.Count<StockReceiptService.MaxItems)Input.Items.Add(new());
            else ModelState.AddModelError("",$"O recebimento aceita até {StockReceiptService.MaxItems} itens.");
            if(Input.Items.Count==0)Input.Items.Add(new());
            return await LoadAsync(ct)?Page():NotFound();
        }catch(AccessDeniedException){return Forbid();}
    }
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Novo){Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.Items.SelectMany(i=>new Guid?[]{i.ProdutoId,i.DepositoId,i.LoteId,i.EnderecoId}).Append(Input.DepositoId)));Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"estoque.consultar",ct,Ofir.Web.Operations.LookupState.Ids(Input.FornecedorId));}
        else if(Id is {} id){Detail=await receipts.DetailsAsync(User,EmpresaId,EstabelecimentoId,id,ct);if(Detail is null)return false;}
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
        public Guid ProdutoId{get;set;}
        public Guid? DepositoId{get;set;}
        public Guid? LoteId{get;set;}
        public Guid? EnderecoId{get;set;}
        [ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Quantity{get;set;}
    }
}

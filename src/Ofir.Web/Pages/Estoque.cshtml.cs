using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class EstoqueModel(StockMovementService stock,AccessService access,PartnerService partners) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Deposito { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Produto { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Fornecedor { get; set; }
    [BindProperty(SupportsGet=true)] public int SaldoPagina { get; set; }=1;
    [BindProperty(SupportsGet=true)] public int ExtratoPagina { get; set; }=1;
    [BindProperty(SupportsGet=true)] public bool Nova { get; set; }
    [BindProperty(SupportsGet=true)] public string? ReturnUrl { get; set; }
    [BindProperty] public MovementEntry Input { get; set; }=new();
    [TempData] public string? Message { get; set; }
    public AccessScope? Scope { get; private set; }
    public StockOptions Options { get; private set; }=new([],[],[],[]);
    public IReadOnlyList<PartnerRow> Suppliers {get;private set;}=[];
    public StockPage<StockPositionRow> Positions { get; private set; }=new([],false,1);
    public StockPage<StockMovementRow> Movements { get; private set; }=new([],false,1);
    public bool Uncertain { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl)) return BadRequest();
        try {
            await LoadAsync(ct);
            if(Nova) {
                if(!Scope!.CanMoveStock) return Forbid();
                Input.OperationId=Guid.NewGuid();
                Input.Type=StockMovementType.Entrada;
                Input.ProdutoId=Produto??Guid.Empty;
                Input.DepositoId=Deposito??Guid.Empty;
            }
            return Page();
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException) { return BadRequest(); }
    }

    public async Task<IActionResult> OnPostMoveAsync(CancellationToken ct)
    {
        if(ReturnUrl is not null && !Url.IsLocalUrl(ReturnUrl))return BadRequest();
        Nova=true;
        try {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);
            if(ModelState.IsValid) {
                var id=await stock.MoveAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Input.Type,
                    new(Input.DepositoId,Input.ProdutoId,Input.LoteId,Input.EnderecoId),Input.Quantity,Input.Reason,new(Input.FornecedorId,Input.Documento)),ct);
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();
                Message=$"Movimentação confirmada. Referência: {id}";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Deposito,Produto,Fornecedor,SaldoPagina,ExtratoPagina,ReturnUrl});
            }
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException e) { ModelState.AddModelError("",e.Message); }
        catch(StockInsufficientException) { ModelState.AddModelError("","Saldo disponível insuficiente. Reservas e quantidades bloqueadas não podem ser utilizadas."); }
        catch(IdempotencyConflictException) { ModelState.AddModelError("","Esta operação já foi confirmada com outros dados. Confira o extrato antes de iniciar uma nova movimentação."); }
        catch(Exception e) when(e is NpgsqlException or TimeoutException)
        {
            // Commit pode ter ocorrido: não gerar nova chave nem oferecer edição/reinício automático.
            Uncertain=true;
            ViewData["OperationUncertain"]=true;
            return Page();
        }
        try { await LoadAsync(ct); return Page(); }
        catch(AccessDeniedException) { return Forbid(); }
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);
        Scope=(await access.ListScopesAsync(User,ct)).SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Scope is null) throw new AccessDeniedException();
        Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.ProdutoId,Input.DepositoId,Input.LoteId,Input.EnderecoId,Produto,Deposito));
        Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"estoque.consultar",ct,Ofir.Web.Operations.LookupState.Ids(Input.FornecedorId,Fornecedor));
        if(!Nova) {
            Positions=await stock.PositionsAsync(User,EmpresaId,EstabelecimentoId,new(Deposito,Produto,SaldoPagina),ct);
            Movements=await stock.MovementsAsync(User,EmpresaId,EstabelecimentoId,new(Deposito,Produto,ExtratoPagina,Fornecedor),ct);
        }
    }

    public sealed class MovementEntry
    {
        public Guid OperationId { get; set; }
        [EnumDataType(typeof(StockMovementType))] public StockMovementType Type { get; set; }
        public Guid DepositoId { get; set; }
        public Guid ProdutoId { get; set; }
        public Guid? LoteId { get; set; }
        public Guid? EnderecoId { get; set; }
        [ModelBinder(BinderType=typeof(Ofir.Web.ModelBinding.InvariantQuantityBinder))] public decimal Quantity { get; set; }
        [Required(ErrorMessage="Informe o motivo."),StringLength(300)] public string Reason { get; set; }="";
        public Guid? FornecedorId {get;set;}
        [StringLength(120)] public string? Documento {get;set;}
    }
}

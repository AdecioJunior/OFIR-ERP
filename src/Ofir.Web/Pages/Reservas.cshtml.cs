using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class ReservasModel(StockReservationService reservations,StockMovementService stock,AccessService access) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId { get; set; }
    [BindProperty(SupportsGet=true)] public string? Acao { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Id { get; set; }
    [BindProperty(SupportsGet=true)] public int Pagina { get; set; }=1;
    [BindProperty] public ReserveEntry Input { get; set; }=new();
    [TempData] public string? Message { get; set; }
    public AccessScope? Scope { get; private set; }
    public StockOptions Options { get; private set; }=new([],[],[],[]);
    public StockReservationRow? Reservation { get; private set; }
    public StockPage<StockReservationRow> Rows { get; private set; }=new([],false,1);
    public bool Uncertain { get; private set; }
    public string Title=>Acao switch {"reservar"=>"Nova reserva","liberar"=>"Liberar reserva","consumir"=>"Consumir reserva",_=>"Minhas reservas"};
    private bool ValidAction=>Acao is "reservar" or "liberar" or "consumir";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || (Acao is not null && !ValidAction)) return BadRequest();
        try {
            if(Acao is not null) await RequireActionAsync(ct);
            if(!await LoadAsync(ct)) return NotFound();
            if(Acao is not null) Input.OperationId=Guid.NewGuid();
            return Page();
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException) { return BadRequest(); }
    }

    public async Task<IActionResult> OnPostConfirmAsync(CancellationToken ct)
    {
        if(!ValidAction) return BadRequest();
        try {
            await RequireActionAsync(ct);
            if(ModelState.IsValid) {
                if(Acao=="reservar") await reservations.ReserveAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,
                    new(Input.DepositoId,Input.ProdutoId,Input.LoteId,Input.EnderecoId),Input.Quantity,Input.Reference??"",Input.Reason),ct);
                else {
                    if(Id is null) return BadRequest();
                    var command=new ReservationActionInput(Input.OperationId,Id.Value,Input.Quantity,Input.Reason);
                    if(Acao=="consumir") await reservations.ConsumeAsync(User,EmpresaId,EstabelecimentoId,command,ct);
                    else await reservations.ReleaseAsync(User,EmpresaId,EstabelecimentoId,command,ct);
                }
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();
                Message="Operação de reserva confirmada.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Pagina});
            }
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException e) { ModelState.AddModelError("",e.Message); }
        catch(StockInsufficientException) { ModelState.AddModelError("","Saldo disponível insuficiente para reservar esta quantidade."); }
        catch(IdempotencyConflictException) { ModelState.AddModelError("","Esta operação já foi confirmada com outros dados. Confira suas reservas antes de iniciar outra."); }
        catch(Exception e) when(e is NpgsqlException or TimeoutException) { Uncertain=true;ViewData["OperationUncertain"]=true;return Page(); }
        try { return await LoadAsync(ct)?Page():NotFound(); }
        catch(AccessDeniedException) { return Forbid(); }
    }

    private async Task RequireActionAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.reservar",ct);
        if(Acao=="consumir") await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.movimentar",ct);
    }
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);
        Scope=(await access.ListScopesAsync(User,ct)).SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Scope is null) throw new AccessDeniedException();
        if(Acao=="reservar") Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.ProdutoId,Input.DepositoId,Input.LoteId,Input.EnderecoId));
        else if(Acao is not null) {
            if(Id is null) return false;
            Reservation=await reservations.GetAsync(User,EmpresaId,EstabelecimentoId,Id.Value,ct);
            if(Reservation is null) return false;
        }
        else Rows=await reservations.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,ct);
        return true;
    }
    public sealed class ReserveEntry : StockActionEntry
    {
        public string? Reference { get; set; }
        public Guid DepositoId { get; set; }
        public Guid ProdutoId { get; set; }
        public Guid? LoteId { get; set; }
        public Guid? EnderecoId { get; set; }
    }
}

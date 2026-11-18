using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class MovimentoModel(StockReversalService reversals,AccessService access) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId { get; set; }
    [BindProperty(SupportsGet=true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet=true)] public bool Estornar { get; set; }
    [BindProperty(SupportsGet=true)] public int Pagina { get; set; }=1;
    [BindProperty(SupportsGet=true)] public Guid? Deposito { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Produto { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Fornecedor { get; set; }
    [BindProperty(SupportsGet=true)] public int SaldoPagina { get; set; }=1;
    [BindProperty(SupportsGet=true)] public int ExtratoPagina { get; set; }=1;
    [BindProperty] public StockActionEntry Input { get; set; }=new();
    [TempData] public string? Message { get; set; }
    public StockMovementDetail? Data { get; private set; }
    public AccessScope? Scope { get; private set; }
    public bool Uncertain { get; private set; }
    public bool CanReverse=>Scope?.CanReverseStock==true && Data?.Movement.OrigemId is null && Data?.Movement.TransferenciaId is null && Data?.Movement.ProducaoId is null && Data is not null && Data.Movement.Estornada<Data.Movement.Quantidade;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || Id==Guid.Empty) return BadRequest();
        try {
            if(Estornar) await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.estornar",ct);
            if(!await LoadAsync(ct)) return NotFound();
            if(Estornar) Input.OperationId=Guid.NewGuid();
            return Page();
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException) { return BadRequest(); }
    }
    public async Task<IActionResult> OnPostReverseAsync(CancellationToken ct)
    {
        Estornar=true;
        try {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.estornar",ct);
            if(ModelState.IsValid) {
                await reversals.ReverseAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Id,Input.Quantity,Input.Reason),ct);
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();
                Message="Estorno confirmado. O movimento original foi preservado.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id,Deposito,Produto,Fornecedor,SaldoPagina,ExtratoPagina});
            }
        }
        catch(AccessDeniedException) { return Forbid(); }
        catch(CatalogValidationException e) { ModelState.AddModelError("",e.Message); }
        catch(StockInsufficientException) { ModelState.AddModelError("","O estorno não pode ser confirmado com o saldo atual: verifique disponibilidade, reservas, bloqueios e limite de saldo."); }
        catch(IdempotencyConflictException) { ModelState.AddModelError("","Esta operação já foi confirmada com outros dados. Confira os detalhes antes de iniciar outra."); }
        catch(Exception e) when(e is NpgsqlException or TimeoutException) { Uncertain=true;ViewData["OperationUncertain"]=true;return Page(); }
        try { return await LoadAsync(ct)?Page():NotFound(); }
        catch(AccessDeniedException) { return Forbid(); }
    }
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        Data=await reversals.DetailsAsync(User,EmpresaId,EstabelecimentoId,Id,Pagina,ct);
        if(Data is null) return false;
        Scope=(await access.ListScopesAsync(User,ct)).SingleOrDefault(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        if(Scope is null) throw new AccessDeniedException();
        return true;
    }
}

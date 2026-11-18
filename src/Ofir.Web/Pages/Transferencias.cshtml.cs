using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class TransferenciasModel(StockTransferService transfers,StockMovementService stock,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? Id {get;set;}
    [BindProperty(SupportsGet=true)] public string? Acao {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? Ocorrencia {get;set;}
    [BindProperty(SupportsGet=true)] public int Pagina {get;set;}=1;
    [BindProperty] public TransferEntry Input {get;set;}=new();
    [TempData] public string? Message {get;set;}
    public AccessScope Scope {get;private set;}=null!;
    public StockOptions Options {get;private set;}=new([],[],[],[]);
    public TransferDestinations Destinations {get;private set;}=new([],[]);
    public StockPage<StockTransferRow> Rows {get;private set;}=new([],false,1);
    public TransferDetail? Detail {get;private set;}
    public bool Uncertain {get;private set;}
    public bool IsReceiving=>Acao is "Receber" or "Avariar";
    public decimal? Pending=>Detail is null?null:Ocorrencia.HasValue?Detail.Occurrences.SingleOrDefault(o=>o.Id==Ocorrencia)?.Pendente:
        Action==TransferAction.ReceberRetorno?Detail.Transfer.RetornoEmTransito:Detail.Transfer.EmTransito;
    public string Title=>Acao=="Expedir"?"Nova expedição":Action is {} a?StockTransferService.Label(a):Id.HasValue?"Detalhes da transferência":"Transferências entre unidades";
    private TransferAction? Action=>Enum.TryParse<TransferAction>(Acao,out var a)&&Enum.IsDefined(a)?a:null;
    public bool CanAct(TransferAction action)=>Detail is not null &&
        (action is TransferAction.ReceberRetorno or TransferAction.LiberarRetorno?Detail.Transfer.OrigemId:Detail.Transfer.DestinoId)==EstabelecimentoId &&
        (StockTransferService.Permission(action)=="estoque.receber"?Scope.CanReceiveStock:Scope.CanResolveStock);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid || (Acao is not null && Acao!="Expedir" && Action is null)) return BadRequest();
        try {
            if(Acao is not null) await RequireActionAsync(ct);
            if(!await LoadAsync(ct)) return NotFound();
            if(Acao is not null) Input.OperationId=Guid.NewGuid();
            if(IsReceiving && Detail is not null){Input.ReceivingDepot=Detail.Transfer.DepositoDestinoId;Input.ReceivingAddress=Detail.Transfer.EnderecoDestinoId;}
            return Page();
        } catch(AccessDeniedException){return Forbid();} catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostConfirmAsync(CancellationToken ct)
    {
        if(Acao!="Expedir" && Action is null) return BadRequest();
        try {
            await RequireActionAsync(ct);
            if(ModelState.IsValid) {
                if(Acao=="Expedir") {
                    Id=await transfers.DispatchAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,new(Input.DepositoId,Input.ProdutoId,Input.LoteId,Input.EnderecoId),Input.DestinationBranch,Input.DestinationDepot,Input.DestinationAddress,Input.Quantity,Input.Reference,Input.Reason),ct);
                } else {
                    if(Id is null) return BadRequest();
                    await transfers.ActAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,Id.Value,Action!.Value,Input.Quantity,Input.Reason,Ocorrencia,Input.Location,Input.Custody,Input.ReceivingDepot,Input.ReceivingAddress),ct);
                }
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();
                Message="Etapa logística confirmada. Confira os saldos e as pendências.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Id});
            }
        } catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(StockInsufficientException){ModelState.AddModelError("","Saldo insuficiente para esta operação. Confira disponibilidade, reservas e bloqueios.");}
        catch(IdempotencyConflictException){ModelState.AddModelError("","Esta operação já foi confirmada com outros dados. Consulte o histórico antes de iniciar outra.");}
        catch(Exception e) when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{return await LoadAsync(ct)?Page():NotFound();}catch(AccessDeniedException){return Forbid();}
    }
    private Task RequireActionAsync(CancellationToken ct)=>access.RequireAsync(User,EmpresaId,EstabelecimentoId,Acao=="Expedir"?"estoque.expedir":StockTransferService.Permission(Action!.Value),ct);
    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.consultar",ct);
        Scope=(await access.ListScopesAsync(User,ct)).SingleOrDefault(s=>s.EmpresaId==EmpresaId&&s.EstabelecimentoId==EstabelecimentoId)??throw new AccessDeniedException();
        if(Acao=="Expedir") {
            Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.ProdutoId,Input.DepositoId,Input.LoteId,Input.EnderecoId));
            Destinations=await transfers.DestinationsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.DestinationBranch,Input.DestinationDepot,Input.DestinationAddress));
        } else if(Id.HasValue) {
            Detail=await transfers.DetailsAsync(User,EmpresaId,EstabelecimentoId,Id.Value,Pagina,ct);
            if(Detail is null) return false;
            if(Action is {} a && !CanAct(a)) throw new AccessDeniedException();
            if(IsReceiving)Options=await stock.OptionsAsync(User,EmpresaId,EstabelecimentoId,ct,Ofir.Web.Operations.LookupState.Ids(Input.ReceivingDepot,Input.ReceivingAddress));
        } else {
            if(Acao is not null) return false;
            Rows=await transfers.ListAsync(User,EmpresaId,EstabelecimentoId,Pagina,ct);
        }
        return true;
    }
    public sealed class TransferEntry:StockActionEntry
    {
        public Guid DepositoId {get;set;}
        public Guid ProdutoId {get;set;}
        public Guid? LoteId {get;set;}
        public Guid? EnderecoId {get;set;}
        public Guid DestinationBranch {get;set;}
        public Guid DestinationDepot {get;set;}
        public Guid? DestinationAddress {get;set;}
        public Guid? ReceivingDepot {get;set;}
        public Guid? ReceivingAddress {get;set;}
        public string Reference {get;set;}="";
        public string? Location {get;set;}
        public string? Custody {get;set;}
    }
}

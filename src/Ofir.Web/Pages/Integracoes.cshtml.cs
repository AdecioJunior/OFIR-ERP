using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;
using Ofir.Producao;
namespace Ofir.Web.Pages;

[Authorize]
public sealed class IntegracoesModel(ProductionOutboxService outbox,OutboxSettings settings):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public string? Estado{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public Guid? Evento{get;set;}
    [BindProperty(SupportsGet=true)]public int HistoricoPagina{get;set;}=1;
    public OutboxPage Result{get;private set;}=new([],false,1);
    public IReadOnlyList<OutboxAttempt> History{get;private set;}=[];
    public bool Enabled=>settings.Enabled;
    [TempData]public string? Message{get;set;}
    public static string State(string state)=>state switch{"P"=>"Aguardando","L"=>"Em entrega","E"=>"Recebido pelo simulador","F"=>"Requer revisão",_=>state};
    public static string EventName(string type)=>type switch{
        "OrdemLiberada"=>"Ordem liberada","FaseIniciada"=>"Fase iniciada","FaseSemSaldoConcluida"=>"Fase sem saldo concluída",
        "MateriaisEmpenhados"=>"Materiais reservados","EmpenhosLiberados"=>"Reservas liberadas","ProducaoConfirmada"=>"Produção confirmada",
        "FaseApontada"=>"Apontamento registrado","ApontamentoEstornado"=>"Apontamento estornado","QualidadeAprovada"=>"Qualidade aprovada",
        "OrdemEncerrada"=>"Ordem encerrada","OrdemCancelada"=>"Ordem cancelada",_=>type};
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{await Load(ct);return Page();}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostRetryAsync(Guid eventoId,long versao,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{await outbox.ReprocessAsync(User,EmpresaId,EstabelecimentoId,eventoId,versao,ct);Message="Reprocessamento solicitado. O histórico anterior foi preservado.";}
        catch(AccessDeniedException){return Forbid();}catch(CatalogConflictException){Message="A entrega mudou. Confira a situação atual antes de tentar novamente.";}
        return RedirectToPage(new{EmpresaId,EstabelecimentoId,Estado,Pagina,Evento=eventoId});
    }
    private async Task Load(CancellationToken ct)
    {
        Result=await outbox.ListAsync(User,EmpresaId,EstabelecimentoId,Estado,Pagina,ct);
        if(Evento.HasValue)History=await outbox.HistoryAsync(User,EmpresaId,EstabelecimentoId,Evento.Value,HistoricoPagina,ct);
    }
}

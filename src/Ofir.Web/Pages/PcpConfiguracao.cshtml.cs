using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Web.ModelBinding;

namespace Ofir.Web.Pages;
[Authorize]
public sealed class PcpConfiguracaoModel(PcpService pcp,ProductionCatalogService catalog,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public bool Apoio{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? PostoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? RoteiroId{get;set;}
    [BindProperty(SupportsGet=true)]public bool Editar{get;set;}
    [BindProperty(SupportsGet=true)]public int? Ocorrencia{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    [BindProperty]public CalendarEntry Input{get;set;}=new();
    [BindProperty]public List<TimeEntry> Tempos{get;set;}=[];
    [TempData]public string? Message{get;set;}
    [TempData]public string? CompletedDraft{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public IReadOnlyList<CalendarRevision> Calendars{get;private set;}=[];
    public IReadOnlyList<StationRow> Stations{get;private set;}=[];
    public IReadOnlyList<PlanRow> Plans{get;private set;}=[];
    public IReadOnlyList<TimeRevision> Times{get;private set;}=[];
    public PlanDetail? Plan{get;private set;}
    public bool More{get;private set;}
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["apoio"]=Apoio.ToString()};
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{
            await LoadAsync(ct);
            if(Editar && PostoId.HasValue){var c=Calendars.FirstOrDefault();Input=new(){Version=c?.Revisao??0,Fuso=c?.Fuso??"America/Sao_Paulo",Ativo=c?.Ativo??true};
                for(var i=0;i<7;i++)Input.Semana[i]=Format(c?.Calendar.Semana.SingleOrDefault(x=>x.Dia==i)?.Intervalos??[]);
                Input.Excecoes=(c?.Calendar.Excecoes.Select(x=>new ExceptionEntry{Data=x.Data,Jornada=Format(x.Jornada),Paradas=Format(x.Paradas)}).ToList()??[]);if(Input.Excecoes.Count<1000)Input.Excecoes.Add(new());
            }
            if(Plan is not null)Tempos=Plan.Steps.Select(x=>{var t=Times.SingleOrDefault(t=>t.Sequencia==x.Sequencia);return new TimeEntry{Sequence=x.Sequencia,Version=t?.Revisao??0,Preparacao=t?.Preparacao??0,Execucao=t?.Execucao??0,Modalidade=t?.Modalidade??"U",BaseLote=t?.BaseLote??1};}).ToList();
            return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return BadRequest(e.Message);}
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        ViewData["SupportPanel"]=Apoio;
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.consultar",ct);Scope=(await access.ListScopesAsync(User,ct)).Single(x=>x.EmpresaId==EmpresaId && x.EstabelecimentoId==EstabelecimentoId);
        if(Editar)await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"producao.gerir",ct);
        Stations=await catalog.StationsAsync(User,EmpresaId,EstabelecimentoId,ct,new(Id:PostoId,ActiveOnly:true));
        if(PostoId is {} station)Calendars=await pcp.CalendarsAsync(User,EmpresaId,EstabelecimentoId,station,Editar?1:Pagina,ct);
        var plans=await catalog.PlansAsync(User,EmpresaId,EstabelecimentoId,ct,new(Pagina,Busca,PublishedOnly:true));More=plans.Count>50;Plans=plans.Take(50).ToArray();
        if(RoteiroId is {} plan){Plan=await catalog.PlanAsync(User,EmpresaId,EstabelecimentoId,plan,ct)??throw new AccessDeniedException();Times=await pcp.TimesAsync(User,EmpresaId,EstabelecimentoId,plan,ct);}
    }
    public async Task<IActionResult> OnPostAsync(string command,CancellationToken ct)
    {
        try{
            await LoadAsync(ct);if(!ModelState.IsValid)return Page();
            if(command=="Calendario" && PostoId is {} station){
                if(Input.Semana.Length!=7)throw new CatalogValidationException("Informe os sete dias da semana.");
                var calendar=new CalendarInput(Input.Fuso,Input.Ativo,Input.Semana.Select((x,i)=>new WeekWork(i,Parse(x))).ToArray(),Input.Excecoes.Where(x=>x.Data.HasValue).Select(x=>new DayWork(x.Data!.Value,Parse(x.Jornada),Parse(x.Paradas))).ToArray());
                await pcp.SaveCalendarAsync(User,EmpresaId,EstabelecimentoId,station,Input.Version,calendar,ct);
                CompletedDraft="station:"+station;
            }else if(command=="Tempos" && RoteiroId is {} plan){
                // Cada ocorrência é uma revisão independente; o formulário salva uma ocorrência por envio.
                if(Tempos.Count!=1)throw new CatalogValidationException("Selecione uma ocorrência.");var t=Tempos[0];
                await pcp.SaveTimeAsync(User,EmpresaId,EstabelecimentoId,plan,t.Sequence,t.Version,new(t.Preparacao,t.Execucao,t.Modalidade,t.BaseLote),ct);
                CompletedDraft=$"time:{plan}:{t.Sequence}";
            }else return BadRequest();
            Message="Nova revisão salva; planos anteriores preservados.";return RedirectToPage(new{EmpresaId,EstabelecimentoId,PostoId,RoteiroId,Apoio});
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}catch(CatalogConflictException){ModelState.AddModelError("","Outra revisão já foi salva. Atualize antes de editar.");}
        return Page();
    }
    public static string Format(WorkInterval[] intervals)=>string.Join("; ",intervals.Select(x=>$"{x.Inicio/60:00}:{x.Inicio%60:00}-{x.Fim/60:00}:{x.Fim%60:00}"));
    private static WorkInterval[] Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return [];
        int Minute(string part){var p=part.Trim().Split(':');if(p.Length!=2 || !int.TryParse(p[0],NumberStyles.None,CultureInfo.InvariantCulture,out var h) || !int.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out var m) || h is <0 or >48 || m is <0 or >59)throw new CatalogValidationException("Use HH:mm-HH:mm; separe intervalos com ponto e vírgula. Fim após meia-noite: 24:00 a 48:00.");return h*60+m;}
        return text.Split(';',StringSplitOptions.RemoveEmptyEntries).Select(x=>{var p=x.Split('-');if(p.Length!=2)throw new CatalogValidationException("Intervalo deve ter início-fim.");return new WorkInterval(Minute(p[0]),Minute(p[1]));}).ToArray();
    }
    public sealed class CalendarEntry{public long Version{get;set;}public string Fuso{get;set;}="America/Sao_Paulo";public bool Ativo{get;set;}=true;public string[] Semana{get;set;}=new string[7];public List<ExceptionEntry> Excecoes{get;set;}=[new()];}
    public sealed class ExceptionEntry{public DateOnly? Data{get;set;}public string? Jornada{get;set;}public string? Paradas{get;set;}}
    public sealed class TimeEntry{public int Sequence{get;set;}public long Version{get;set;}[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Preparacao{get;set;}[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal Execucao{get;set;}public string Modalidade{get;set;}="U";[ModelBinder(BinderType=typeof(InvariantQuantityBinder))]public decimal BaseLote{get;set;}=1;}
}

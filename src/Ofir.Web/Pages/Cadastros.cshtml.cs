using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class CadastrosModel(StockCatalogService catalog,AccessService access,StockLotQualityService quality,PartnerService partners) : PageModel
{
    [BindProperty(SupportsGet=true)] public Guid EmpresaId {get;set;}
    [BindProperty(SupportsGet=true)] public Guid EstabelecimentoId {get;set;}
    [BindProperty(SupportsGet=true),EnumDataType(typeof(CatalogKind))] public CatalogKind Kind {get;set;}
    [BindProperty] public EntryInput Input {get;set;}=new();
    [BindProperty(SupportsGet=true)] public bool Novo {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? QualidadeId {get;set;}
    [BindProperty(SupportsGet=true)] public int HistoricoPagina {get;set;}=1;
    [BindProperty(SupportsGet=true)] public int Pagina {get;set;}=1;
    public bool HasMore {get;private set;}
    public Dictionary<string,string> PageValues(int page)=>new()
    {
        ["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString(),["kind"]=Kind.ToString(),["pagina"]=page.ToString(),
        ["busca"]=Busca??"",["situacaoFiltro"]=SituacaoFiltro??"",["enderecamentoFiltro"]=EnderecamentoFiltro??"",
        ["produtoFiltro"]=ProdutoFiltro?.ToString()??"",["fabricanteFiltro"]=FabricanteFiltro?.ToString()??"",["qualidadeFiltro"]=QualidadeFiltro??"",["tipoProdutoFiltro"]=TipoProdutoFiltro??""
    };
    [BindProperty(SupportsGet=true),StringLength(150)] public string? Busca {get;set;}
    [BindProperty(SupportsGet=true)] public string? SituacaoFiltro {get;set;}
    [BindProperty(SupportsGet=true)] public string? EnderecamentoFiltro {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? ProdutoFiltro {get;set;}
    [BindProperty(SupportsGet=true)] public string? QualidadeFiltro {get;set;}
    [BindProperty(SupportsGet=true)] public Guid? FabricanteFiltro {get;set;}
    [BindProperty(SupportsGet=true),StringLength(2)] public string? TipoProdutoFiltro {get;set;}
    [BindProperty] public QualityEntry QualityInput {get;set;}=new();
    [TempData] public string? Message {get;set;}
    public IReadOnlyList<CatalogRow> Rows {get;private set;}=[];
    public IReadOnlyList<CatalogRow> Parents {get;private set;}=[];
    public IReadOnlyList<PartnerRow> Manufacturers {get;private set;}=[];
    public AccessScope? Scope {get;private set;}
    public bool CanManage {get;private set;}
    public bool CanManageQuality {get;private set;}
    public bool Uncertain {get;private set;}
    public CatalogRow? QualityLot {get;private set;}
    public StockPage<LotQualityEvent> QualityHistory {get;private set;}=new([],false,1);
    public bool ShowForm=>CanManage && !QualidadeId.HasValue && (Novo || Input.Id.HasValue);
    public string NewLabel=>Kind switch {CatalogKind.Produto=>"Novo produto",CatalogKind.Unidade=>"Nova unidade de medida",CatalogKind.Deposito=>"Novo depósito",CatalogKind.Endereco=>"Novo endereço",_=>"Novo lote"};
    public IEnumerable<CatalogRow> FilteredRows=>Rows;
    public string Heading => Label(Kind);
    public bool HasParent => Kind is CatalogKind.Produto or CatalogKind.Endereco or CatalogKind.Lote;
    public string ParentLabel => Kind switch { CatalogKind.Produto=>"Unidade de medida",CatalogKind.Endereco=>"Depósito",_=>"Produto" };
    public static string Label(CatalogKind kind)=>kind switch {CatalogKind.Unidade=>"Unidades de medida",CatalogKind.Produto=>"Produtos",CatalogKind.Deposito=>"Depósitos",CatalogKind.Endereco=>"Endereços",_=>"Lotes"};

    public async Task<IActionResult> OnGetAsync(Guid? editId,CancellationToken ct)
    {
        if(!ModelState.IsValid || !Enum.IsDefined(Kind) || (!string.IsNullOrEmpty(TipoProdutoFiltro) && TipoProdutoFiltro!="NI" && !ProductTypes.IsValid(TipoProdutoFiltro))) return BadRequest();
        if(Kind==CatalogKind.Deposito && (SituacaoFiltro is not (null or "" or "A" or "I") || EnderecamentoFiltro is not (null or "" or "C" or "S")))return BadRequest();
        try {
            await Load(ct,editId);
            if((Novo || editId.HasValue) && !CanManage)return Forbid();
            if(editId.HasValue) {
                var row=Rows.SingleOrDefault(r=>r.Id==editId);
                if(row is null || row.Padrao) return NotFound();
                Input=new(){Id=row.Id,Codigo=row.Codigo,Nome=row.Nome,ParentId=row.ParentId,Controlado=row.Controlado,Versao=row.Versao,
                    Fabricacao=row.Lote?.Fabricacao,Validade=row.Lote?.Validade,LoteFabricante=row.Lote?.LoteFabricante,FabricanteId=row.Lote?.FabricanteId,Observacoes=row.Lote?.Observacoes,TipoProduto=row.TipoProduto};
            }
            if(QualityLot is not null) QualityInput=new(){OperationId=Guid.NewGuid(),Version=QualityLot.Versao,Status=QualityLot.Qualidade};
            return Page();
        } catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        if(!Enum.IsDefined(Kind)) return BadRequest();
        Novo=!Input.Id.HasValue;
        try {
            if(ModelState.IsValid) {
                await catalog.SaveAsync(User,EmpresaId,EstabelecimentoId,Kind,new(Input.Id,Input.Codigo,Input.Nome,Input.ParentId,Input.Controlado,Input.Versao,
                    Kind==CatalogKind.Lote?new(Input.Fabricacao,Input.Validade,Input.LoteFabricante,null,Input.Observacoes,Input.FabricanteId):null,
                    Kind==CatalogKind.Produto?new(Input.TipoProduto):null),ct);
                Message="Cadastro salvo.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Kind,Busca,SituacaoFiltro,EnderecamentoFiltro});
            }
        }catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Registro alterado por outra operação ou vínculo estrutural modificado. Reabra o cadastro para editar.");}
        catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation){ModelState.AddModelError("","Já existe um cadastro com esse código neste contexto.");}
        try {await Load(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public async Task<IActionResult> OnPostQualityAsync(CancellationToken ct)
    {
        if(Kind!=CatalogKind.Lote || QualidadeId is null) return BadRequest();
        string[] actionFields=[nameof(EmpresaId),nameof(EstabelecimentoId),nameof(Kind),nameof(QualidadeId),nameof(QualityInput),"OperationId","Version","Status","Reason"];
        foreach(var key in ModelState.Keys.Where(k=>!k.StartsWith("QualityInput.",StringComparison.OrdinalIgnoreCase) && !actionFields.Contains(k,StringComparer.OrdinalIgnoreCase)).ToArray()) ModelState.Remove(key);
        try {
            await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.qualidade",ct);
            // A página também vincula o formulário cadastral, que não participa desta ação.
            // O binder também pode usar nomes sem prefixo quando um formulário não foi enviado.
            // Só os campos da ação de qualidade participam desta validação.
            if(ModelState.Values.All(state=>state.Errors.Count==0)) {
                await quality.ChangeAsync(User,EmpresaId,EstabelecimentoId,new(QualityInput.OperationId,QualidadeId.Value,QualityInput.Version,QualityInput.Status??"",QualityInput.Reason??""),ct);
                Message="Situação da qualidade atualizada. A alteração vale para este lote em todas as unidades da empresa.";
                return RedirectToPage(new {EmpresaId,EstabelecimentoId,Kind,QualidadeId});
            }
        }catch(AccessDeniedException){return Forbid();}
        catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","O lote foi alterado por outra operação. Volte à consulta e reabra a qualidade para conferir a situação atual.");}
        catch(IdempotencyConflictException){ModelState.AddModelError("","Esta operação já foi confirmada com outros dados. Confira o histórico antes de iniciar outra.");}
        catch(Exception e) when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{await Load(ct);return QualityLot is null?NotFound():Page();}catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException){return BadRequest();}
    }
    public async Task<IActionResult> OnPostStatusAsync(Guid id,long version,bool active,CancellationToken ct)
    {
        string[] actionFields=[nameof(EmpresaId),nameof(EstabelecimentoId),nameof(Kind),"id","version","active"];
        if(!Enum.IsDefined(Kind) || id==Guid.Empty || version<1 || ModelState.Where(p=>actionFields.Contains(p.Key,StringComparer.OrdinalIgnoreCase)).Any(p=>p.Value?.Errors.Count>0))return BadRequest();
        try {await catalog.SetActiveAsync(User,EmpresaId,EstabelecimentoId,Kind,id,version,active,ct);Message="Situação atualizada; histórico preservado.";}
        catch(AccessDeniedException){return Forbid();}
        catch(CatalogConflictException){Message="Não foi possível alterar a situação. O registro pode ter mudado ou ser um padrão protegido.";}
        return RedirectToPage(new {EmpresaId,EstabelecimentoId,Kind,Busca,SituacaoFiltro,EnderecamentoFiltro});
    }
    private async Task Load(CancellationToken ct,Guid? editId=null)
    {
        var target=editId??Input.Id??QualidadeId;
        var search=target.HasValue?new CatalogSearch(Id:target):new CatalogSearch(Pagina,Busca,SituacaoFiltro,EnderecamentoFiltro,ProdutoFiltro,FabricanteFiltro,QualidadeFiltro,TipoProdutoFiltro);
        var result=await catalog.SearchAsync(User,EmpresaId,EstabelecimentoId,Kind,search,ct);
        Rows=result.Rows;HasMore=result.HasMore;
        Scope=(await access.ListScopesAsync(User,ct)).Single(s=>s.EmpresaId==EmpresaId && s.EstabelecimentoId==EstabelecimentoId);
        try {await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"cadastros.gerir",ct);CanManage=true;}catch(AccessDeniedException){CanManage=false;}
        if(HasParent) {
            var parentKind=Kind switch {CatalogKind.Produto=>CatalogKind.Unidade,CatalogKind.Endereco=>CatalogKind.Deposito,_=>CatalogKind.Produto};
            Parents=await catalog.ListAsync(User,EmpresaId,EstabelecimentoId,parentKind,ct,Ofir.Web.Operations.LookupState.Ids(Rows.Select(r=>r.ParentId).Append(Input.ParentId).Append(ProdutoFiltro)));
        }
        if(Kind==CatalogKind.Lote) {
            Manufacturers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fabricante,"cadastros.consultar",ct,Ofir.Web.Operations.LookupState.Ids(Input.FabricanteId,FabricanteFiltro,Rows.SingleOrDefault(r=>r.Id==target)?.Lote?.FabricanteId));
            try{await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"estoque.qualidade",ct);CanManageQuality=true;}catch(AccessDeniedException){CanManageQuality=false;}
            if(QualidadeId.HasValue) {
                QualityLot=Rows.SingleOrDefault(r=>r.Id==QualidadeId && !r.Padrao)??throw new AccessDeniedException();
                QualityHistory=await quality.HistoryAsync(User,EmpresaId,EstabelecimentoId,QualidadeId.Value,HistoricoPagina,ct);
            }
        }
    }
    public sealed class EntryInput
    {
        public Guid? Id {get;set;}
        [Required(ErrorMessage="Informe o código."),StringLength(20)] public string Codigo {get;set;}="";
        [Required(ErrorMessage="Informe o nome."),StringLength(120)] public string Nome {get;set;}="";
        public Guid? ParentId {get;set;}
        public bool Controlado {get;set;}
        [StringLength(2)] public string? TipoProduto {get;set;}
        public long Versao {get;set;}
        [DataType(DataType.Date)] public DateTime? Fabricacao {get;set;}
        [DataType(DataType.Date)] public DateTime? Validade {get;set;}
        [StringLength(80)] public string? LoteFabricante {get;set;}
        public Guid? FabricanteId {get;set;}
        [StringLength(1000)] public string? Observacoes {get;set;}
    }
    public sealed class QualityEntry
    {
        public Guid OperationId {get;set;}
        public long Version {get;set;}
        public string? Status {get;set;}
        public string? Reason {get;set;}
    }
}

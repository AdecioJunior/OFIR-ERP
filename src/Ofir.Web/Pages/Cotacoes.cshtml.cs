using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Web.Pages;

[Authorize]
public sealed class CotacoesModel(PurchaseOrderService orders,PartnerService partners,AccessService access):PageModel
{
    [BindProperty(SupportsGet=true)]public Guid EmpresaId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid EstabelecimentoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Id{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? RequisicaoId{get;set;}
    [BindProperty(SupportsGet=true)]public Guid? PropostaId{get;set;}
    [BindProperty(SupportsGet=true)]public string? Acao{get;set;}
    [BindProperty(SupportsGet=true)]public int Pagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public int HistoricoPagina{get;set;}=1;
    [BindProperty(SupportsGet=true)]public string? Busca{get;set;}
    [BindProperty]public Entry Input{get;set;}=new();
    [TempData]public string? Message{get;set;}
    public AccessScope Scope{get;private set;}=null!;
    public QuotationDetail? Detail{get;private set;}
    public RequisitionDetail? Requisition{get;private set;}
    public QuotationProposal? Proposal{get;private set;}
    public QuotationPage Rows{get;private set;}=new([],false,1);
    public IReadOnlyList<PartnerRow> Suppliers{get;private set;}=[];
    public IReadOnlyList<StockProductOption> Products{get;private set;}=[];
    public LookupPage Requests{get;private set;}=new([],false,1);
    public bool Uncertain{get;private set;}
    public string Title=>Acao switch{"Nova"=>"Nova cotação de compra","Proposta"=>PropostaId.HasValue?"Revisar proposta":"Registrar proposta","Escolher"=>"Escolher proposta e gerar pedido","Cancelar"=>"Cancelar cotação",_=>Id.HasValue?"Comparar propostas":"Cotações de compra"};
    public Dictionary<string,string> Routes=>new(){["empresaId"]=EmpresaId.ToString(),["estabelecimentoId"]=EstabelecimentoId.ToString()};
    public Dictionary<string,string> Route(string? action=null,Guid? id=null,Guid? proposal=null,int? page=null,int? history=null)=>new(Routes){["id"]=(id??Id)?.ToString()??"",["acao"]=action??"",["requisicaoId"]=RequisicaoId?.ToString()??"",["propostaId"]=proposal?.ToString()??"",["pagina"]=(page??Pagina).ToString(),["historicoPagina"]=(history??HistoricoPagina).ToString(),["busca"]=Busca??""};
    public Dictionary<string,string> ListRoute=>new(Route()){["id"]="",["acao"]="",["propostaId"]="",["historicoPagina"]="1"};
    private bool ValidRoute=>Pagina is >=1 and <=100000 && HistoricoPagina is >=1 and <=100000 && Busca?.Length is not >150
        && (Acao is null or "Nova" or "Proposta" or "Escolher" or "Cancelar") && (Acao!="Nova"||!Id.HasValue)
        && (Acao is not ("Proposta" or "Escolher" or "Cancelar")||Id.HasValue) && (Acao!="Escolher"||PropostaId.HasValue)
        && (PropostaId is null||Acao is "Proposta" or "Escolher");
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if(!ModelState.IsValid||!ValidRoute)return BadRequest();
        try{
            await LoadAsync(ct);Input.OperationId=Guid.NewGuid();
            if(Detail is {} d){
                if(Acao is "Proposta" or "Escolher"&&!d.Cotacao.Disponivel || Acao=="Cancelar"&&(d.Cotacao.Cancelada||d.Cotacao.PedidoId.HasValue)){Message="Consulte a situação atual da cotação antes de continuar.";return RedirectToPage(Route());}
                Input.Version=d.Cotacao.Versao;Input.Items=d.Itens.Select(x=>new ComprasModel.Item{Id=x.Id,ProdutoId=x.ProdutoId,Quantidade=x.Quantidade,PrecoUnitario=Proposal is null?0:d.Precos.Single(p=>p.PropostaId==Proposal.Id&&p.ItemId==x.Id).PrecoUnitario}).ToList();
                if(Proposal is {} p){Input.Reference=p.Referencia??"";Input.FornecedorId=p.FornecedorId;Input.Prevista=DateOnly.FromDateTime(p.Prevista);Input.Validade=p.Validade is {} date?DateOnly.FromDateTime(date):null;Input.Condicoes=p.Condicoes;}
            }
            if(Requisition is {} req){Input.RequestVersion=req.Requisicao.Versao;Input.Reference=req.Requisicao.Referencia;}
            await ChoicesAsync(ct);return Page();
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){return BadRequest(e.Message);}
    }
    private async Task LoadAsync(CancellationToken ct)
    {
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.consultar",ct);
        await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.requisicoes.consultar",ct);
        Scope=(await access.ListScopesAsync(User,ct)).Single(x=>x.EmpresaId==EmpresaId&&x.EstabelecimentoId==EstabelecimentoId);
        if(Acao is not null)await access.RequireAsync(User,EmpresaId,EstabelecimentoId,"compras.gerir",ct);
        if(Id is {} id){
            Detail=await orders.QuotationDetailsAsync(User,EmpresaId,EstabelecimentoId,id,HistoricoPagina,ct);
            if(RequisicaoId is {} req&&req!=Detail.Cotacao.RequisicaoId)throw new AccessDeniedException();
            if(PropostaId is {} proposal)Proposal=Detail.Propostas.SingleOrDefault(x=>x.Id==proposal)??throw new AccessDeniedException();
        }else if(Acao=="Nova"&&RequisicaoId is {} request)Requisition=await orders.RequisitionDetailsAsync(User,EmpresaId,EstabelecimentoId,request,1,ct);
        else if(Acao is null)Rows=await orders.QuotationsAsync(User,EmpresaId,EstabelecimentoId,Pagina,Busca,RequisicaoId,ct);
    }
    private async Task ChoicesAsync(CancellationToken ct)
    {
        if(Acao=="Nova"&&Requisition is null)Requests=await orders.RequisitionChoicesAsync(User,EmpresaId,EstabelecimentoId,new(1,null,null,null,true),ct);
        if(Acao=="Proposta"){
            Suppliers=await partners.OptionsAsync(User,EmpresaId,EstabelecimentoId,PartnerRole.Fornecedor,"compras.consultar",ct,Input.FornecedorId==Guid.Empty?[]:[Input.FornecedorId]);
            Products=Detail!.Itens.Select(x=>new StockProductOption(x.ProdutoId,x.Produto,x.Unidade,false)).DistinctBy(x=>x.Id).ToArray();
            for(var i=0;i<Input.Items.Count;i++)if(Detail.Itens.SingleOrDefault(x=>x.Id==Input.Items[i].Id) is {} line){
                Input.Items[i].ProdutoId=line.ProdutoId;Input.Items[i].Quantidade=line.Quantidade;
                ModelState.Remove($"Input.Items[{i}].ProdutoId");ModelState.Remove($"Input.Items[{i}].Quantidade");
            }
        }
    }
    public async Task<IActionResult> OnPostAsync(string command,CancellationToken ct)
    {
        if(!ValidRoute||Input.Items.Count>100)return BadRequest();
        try{
            await LoadAsync(ct);
            if(ModelState.IsValid){
                if(command=="Criar"&&Acao=="Nova"&&RequisicaoId is {} request){Id=await orders.CreateQuotationAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,request,Input.RequestVersion,Input.Reference),ct);Message="Cotação aberta. Registre as propostas recebidas.";}
                else if(command=="Salvar"&&Acao=="Proposta"&&Id is {} quote){await orders.SaveQuotationProposalAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,quote,Input.Version,PropostaId,Input.FornecedorId,Input.Reference,Input.Prevista,Input.Validade,Input.Condicoes,Input.Items.Select(x=>new QuotationPriceInput(x.Id??Guid.Empty,x.PrecoUnitario)).ToArray()),ct);Message="Proposta registrada no histórico da cotação.";}
                else if(command=="Cancelar"&&Acao=="Cancelar"&&Id is {} canceled){await orders.CancelQuotationAsync(User,EmpresaId,EstabelecimentoId,canceled,Input.Version,Input.OperationId,Input.Reason,ct);Message="Cotação cancelada. A requisição foi preservada.";}
                else if(command=="Escolher"&&Acao=="Escolher"&&Id is {} chosen&&PropostaId is {} proposal){
                    var order=await orders.ChooseQuotationAsync(User,EmpresaId,EstabelecimentoId,new(Input.OperationId,chosen,Input.Version,proposal,Input.Reason),ct);
                    TempData["StockCompletedOperation"]=Input.OperationId.ToString();Message="Pedido gerado a partir da proposta escolhida.";return RedirectToPage("/Compras",new{empresaId=EmpresaId,estabelecimentoId=EstabelecimentoId,id=order});
                }else return BadRequest();
                TempData["StockCompletedOperation"]=Input.OperationId.ToString();return RedirectToPage(Route());
            }
        }catch(AccessDeniedException){return Forbid();}catch(CatalogValidationException e){ModelState.AddModelError("",e.Message);}
        catch(CatalogConflictException){ModelState.AddModelError("","Cotação ou requisição alterada por outra operação. Volte à consulta e confira a versão atual antes de confirmar.");}
        catch(IdempotencyConflictException){ModelState.AddModelError("","Chave já usada com outros dados. Confira o resultado antes de iniciar outra tentativa.");}
        catch(Exception e)when(e is NpgsqlException or TimeoutException){Uncertain=true;ViewData["OperationUncertain"]=true;return Page();}
        try{await ChoicesAsync(ct);return Page();}catch(AccessDeniedException){return Forbid();}
    }
    public ProposalRevision? Revision(QuotationEvent entry)
    {
        using var doc=JsonDocument.Parse(entry.Dados);
        return doc.RootElement.GetProperty("proposta") is {ValueKind:JsonValueKind.Object} p?p.Deserialize<ProposalRevision>(new JsonSerializerOptions{PropertyNameCaseInsensitive=true}):null;
    }
    public sealed record ProposalRevision(Guid Id,Guid FornecedorId,string? Referencia,DateOnly Prevista,DateOnly? Validade,string? Condicoes,IReadOnlyList<QuotationPriceInput> Precos);
    public sealed class Entry
    {
        public Guid OperationId{get;set;}public long Version{get;set;}public long RequestVersion{get;set;}
        public string Reference{get;set;}="";public Guid FornecedorId{get;set;}public DateOnly Prevista{get;set;}=DateOnly.FromDateTime(DateTime.Today);
        public DateOnly? Validade{get;set;}public string? Condicoes{get;set;}public string Reason{get;set;}="";
        public List<ComprasModel.Item> Items{get;set;}=[];
    }
}

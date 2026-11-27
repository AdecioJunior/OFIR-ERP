using System.Security.Claims;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionCatalogService
{
    public async Task<LookupPage> LookupAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,LookupSearch search,CancellationToken ct)
    {
        LookupRules.Validate(search);
        if(kind=="pcp-plan" && search.Parent is null)throw new CatalogValidationException("Informe o produto da demanda para pesquisar roteiros.");
        var query=new ProductionSearch(search.Page,search.Text,search.Id,ActiveOnly:true,Phase:search.Parent);
        IReadOnlyList<LookupOption> rows=kind switch
        {
            "phase"=>(await PhasesAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Codigo+" — "+p.Nome,Consumption:p.ExigeConsumo)).ToArray(),
            "station"=>(await StationsAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Codigo+" — "+p.Nome,Phases:p.Fases)).ToArray(),
            "person"=>(await PeopleAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Label)).ToArray(),
            "plan" or "pcp-plan"=>(await PlansAsync(actor,company,branch,ct,new(search.Page,search.Text,search.Id,PublishedOnly:true,Product:search.Parent,ConfiguredOnly:kind=="pcp-plan"))).Select(p=>new LookupOption(p.Id,$"{p.Produto} · v{p.Numero} · {p.Descricao}"+(p.ModeloConsumo!=3?" · Atualizar roteiro":""),ParentId:p.ProdutoId,Unit:p.Unidade)).ToArray(),
            _=>throw new CatalogValidationException("Tipo de seleção inválido.")
        };
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }
}

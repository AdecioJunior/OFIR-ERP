using System.Security.Claims;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionCatalogService
{
    public async Task<LookupPage> LookupAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,LookupSearch search,CancellationToken ct)
    {
        LookupRules.Validate(search);
        var query=new ProductionSearch(search.Page,search.Text,search.Id,ActiveOnly:true,Phase:search.Parent);
        IReadOnlyList<LookupOption> rows=kind switch
        {
            "phase"=>(await PhasesAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Codigo+" — "+p.Nome,Consumption:p.ExigeConsumo)).ToArray(),
            "station"=>(await StationsAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Codigo+" — "+p.Nome,Phases:p.Fases)).ToArray(),
            "person"=>(await PeopleAsync(actor,company,branch,ct,query)).Select(p=>new LookupOption(p.Id,p.Label)).ToArray(),
            _=>throw new CatalogValidationException("Tipo de seleção inválido.")
        };
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }
}

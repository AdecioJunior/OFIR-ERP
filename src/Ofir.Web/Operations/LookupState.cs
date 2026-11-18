namespace Ofir.Web.Operations;

public static class LookupState
{
    public static Guid[] Ids(params Guid?[] values)=>Ids((IEnumerable<Guid?>)values);
    public static Guid[] Ids(IEnumerable<Guid?> values)
    {
        var ids=values.Where(v=>v.HasValue && v.Value!=Guid.Empty).Select(v=>v!.Value).Distinct().ToArray();
        if(ids.Length>500)throw new Ofir.Infrastructure.CatalogValidationException("Muitos itens selecionados.");
        return ids;
    }
}

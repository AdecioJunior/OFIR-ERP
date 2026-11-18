namespace Ofir.Infrastructure;

public sealed record LookupSearch(int Page=1,string? Text=null,Guid? Parent=null,Guid? Id=null,bool ActiveOnly=false);
public sealed record LookupOption(Guid Id,string Label,Guid? ParentId=null,string? Unit=null,bool Controlled=false,
    bool Default=false,Guid[]? Phases=null,bool Consumption=false,bool HasActiveDepot=true)
{
    public LookupOption():this(Guid.Empty,""){}
}
public sealed record LookupPage(IReadOnlyList<LookupOption> Rows,bool HasMore,int Page);
public static class LookupRules
{
    public static void Validate(LookupSearch search)
    {
        if(search.Page is <1 or >1000000 || search.Text?.Length>150)throw new CatalogValidationException("Confira página e texto da busca.");
    }
}

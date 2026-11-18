using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed partial class StockTransferService
{
    public async Task<LookupPage> LookupDestinationAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,LookupSearch search,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.expedir",ct);LookupRules.Validate(search);
        var sql=kind switch
        {
            "target-branch"=>"SELECT p.id,p.codigo||' — '||p.nome AS Label,NULL::uuid AS ParentId,EXISTS(SELECT 1 FROM est.depositos d WHERE d.empresa_id=p.empresa_id AND d.estabelecimento_id=p.id AND d.ativo) AS HasActiveDepot FROM infra.estabelecimentos p WHERE p.empresa_id=@Company AND p.id<>@Branch AND p.ativo",
            "target-depot"=>"SELECT p.id,p.codigo||' — '||p.nome AS Label,p.estabelecimento_id AS ParentId,p.controla_endereco AS Controlled FROM est.depositos p JOIN infra.estabelecimentos s ON s.empresa_id=p.empresa_id AND s.id=p.estabelecimento_id WHERE p.empresa_id=@Company AND p.estabelecimento_id<>@Branch AND p.ativo AND s.ativo AND (@Parent IS NULL OR p.estabelecimento_id=@Parent)",
            "target-address"=>"SELECT p.id,p.codigo||' — '||p.nome AS Label,p.deposito_id AS ParentId FROM est.enderecos p JOIN est.depositos d ON d.empresa_id=p.empresa_id AND d.id=p.deposito_id JOIN infra.estabelecimentos s ON s.empresa_id=d.empresa_id AND s.id=d.estabelecimento_id WHERE p.empresa_id=@Company AND d.estabelecimento_id<>@Branch AND p.ativo AND d.ativo AND s.ativo AND (@Parent IS NULL OR p.deposito_id=@Parent)",
            _=>throw new CatalogValidationException("Tipo de destino inválido.")
        };
        if(kind!="target-branch" && search.Parent is null && search.Id is null)return new([],false,search.Page);
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<LookupOption>(new CommandDefinition(sql+" AND (@Id IS NULL OR p.id=@Id) AND (@Text IS NULL OR strpos(lower(p.codigo||' '||p.nome),lower(@Text))>0) ORDER BY p.codigo,p.id OFFSET @Offset LIMIT 51",
            new{Company=company,Branch=branch,search.Parent,search.Id,Text=string.IsNullOrWhiteSpace(search.Text)?null:search.Text.Trim(),Offset=(search.Page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }
}

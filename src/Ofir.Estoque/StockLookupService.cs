using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed partial class StockMovementService
{
    public async Task<LookupPage> LookupAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,string permission,LookupSearch search,CancellationToken ct)
    {
        if(permission is not ("estoque.consultar" or "producao.consultar" or "cadastros.consultar" or "compras.consultar" or "compras.requisicoes.consultar"))throw new AccessDeniedException();
        if(permission is "compras.consultar" or "compras.requisicoes.consultar" && kind!="product")throw new AccessDeniedException();
        await access.RequireAsync(actor,company,branch,permission,ct);
        LookupRules.Validate(search);
        var (sql,parentRequired)=kind switch
        {
            "product"=>("SELECT p.id,p.codigo||' — '||p.nome AS Label,NULL::uuid AS ParentId,u.codigo AS Unit,p.controla_lote AS Controlled FROM est.produtos p JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id WHERE p.empresa_id=@Company AND p.ativo AND u.ativo",false),
            "depot"=>("SELECT p.id,p.codigo||' — '||p.nome AS Label,NULL::uuid AS ParentId,NULL::text AS Unit,p.controla_endereco AS Controlled FROM est.depositos p WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND p.ativo",false),
            "lot"=>("SELECT p.id,p.codigo||' — '||p.nome||CASE WHEN p.validade<(CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo')::date THEN ' · Vencido' WHEN p.situacao_qualidade<>'L' THEN ' · Qualidade: '||p.situacao_qualidade ELSE '' END AS Label,p.produto_id AS ParentId,NULL::text AS Unit,false AS Controlled FROM est.lotes p JOIN est.produtos product ON product.empresa_id=p.empresa_id AND product.id=p.produto_id WHERE p.empresa_id=@Company AND p.ativo AND product.ativo AND (@Parent IS NULL OR p.produto_id=@Parent)",true),
            "address"=>("SELECT p.id,p.codigo||' — '||p.nome AS Label,p.deposito_id AS ParentId,NULL::text AS Unit,false AS Controlled FROM est.enderecos p JOIN est.depositos depot ON depot.empresa_id=p.empresa_id AND depot.id=p.deposito_id WHERE p.empresa_id=@Company AND depot.estabelecimento_id=@Branch AND p.ativo AND depot.ativo AND (@Parent IS NULL OR p.deposito_id=@Parent)",true),
            "unit"=>("SELECT p.id,p.codigo||' — '||p.nome AS Label,NULL::uuid AS ParentId,NULL::text AS Unit,false AS Controlled FROM est.unidades p WHERE p.empresa_id=@Company AND p.ativo",false),
            _=>throw new CatalogValidationException("Tipo de seleção inválido.")
        };
        if(parentRequired && search.Parent is null && search.Id is null)return new([],false,search.Page);
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<LookupOption>(new CommandDefinition(sql+" AND (@Id IS NULL OR p.id=@Id) AND (@Text IS NULL OR strpos(lower(p.codigo||' '||p.nome),lower(@Text))>0) ORDER BY p.codigo,p.id OFFSET @Offset LIMIT 51",
            new{Company=company,Branch=branch,search.Parent,search.Id,Text=string.IsNullOrWhiteSpace(search.Text)?null:search.Text.Trim(),Offset=(search.Page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }
}

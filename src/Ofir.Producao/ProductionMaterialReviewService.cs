using System.Security.Claims;
using Dapper;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed record ProductionMaterialReviewRow(Guid ProdutoId,string Produto,string Unidade,decimal PorUnidade,decimal Necessario,ProductionAvailability Saldo)
{
    public decimal Falta=>Math.Max(0,Necessario-Saldo.Disponivel);
}
public sealed record ProductionMaterialReview(decimal Quantidade,DateTime ConsultadaUtc,IReadOnlyList<ProductionMaterialReviewRow> Materials)
{
    public bool Suficiente=>Materials.Count>0 && Materials.All(m=>m.Falta==0);
}

public sealed partial class ProductionOrderService
{
    public async Task<ProductionMaterialReview> ReviewMaterialsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid planId,decimal quantity,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.gerir",ct);
        quantity=ProductionRules.Quantity(quantity);
        await using var c=await source.OpenConnectionAsync(ct);
        await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var args=new {Company=company,Branch=branch,Plan=planId};
        var state=await c.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT situacao::text FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Plan",args,tx,cancellationToken:ct));
        if(state is null)throw new AccessDeniedException();
        if(state!="L")throw new CatalogValidationException("Selecione uma versão liberada para conferir os materiais.");
        // Somar o mesmo material usado em várias etapas evita oferecer duas vezes o mesmo saldo livre.
        var needs=(await c.QueryAsync<MaterialNeed>(new CommandDefinition("""
            SELECT i.produto_id AS ProdutoId,p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,
                sum(i.por_unidade) AS PorUnidade
            FROM prod.roteiro_insumos i
            JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id
            JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id
            WHERE i.empresa_id=@Company AND i.roteiro_id=@Plan
            GROUP BY i.produto_id,p.codigo,p.nome,u.codigo ORDER BY p.codigo
            """,args,tx,cancellationToken:ct))).AsList();
        var balances=await stock.AvailabilityAsync(new(c,tx),company,branch,needs.Select(n=>n.ProdutoId).ToArray(),ct);
        var rows=needs.Select(n=>new ProductionMaterialReviewRow(n.ProdutoId,n.Produto,n.Unidade,n.PorUnidade,Multiply(n.PorUnidade,quantity),balances.SingleOrDefault(b=>b.ProdutoId==n.ProdutoId)??new(n.ProdutoId,0,0,0,0,0))).ToArray();
        var instant=await c.QuerySingleAsync<DateTime>(new CommandDefinition("SELECT clock_timestamp()",transaction:tx,cancellationToken:ct));
        await tx.CommitAsync(ct);return new(quantity,instant,rows);
    }
    private sealed record MaterialNeed(Guid ProdutoId,string Produto,string Unidade,decimal PorUnidade);
}

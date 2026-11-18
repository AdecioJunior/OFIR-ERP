using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ProductionAvailability(Guid ProdutoId,decimal Fisico,decimal Reservado,decimal Bloqueado,decimal NaoUtilizavel,decimal Disponivel);

public sealed partial class ProductionStockService
{
    // Mesmo critério da alocação: a conferência não pode oferecer saldo que a liberação rejeitaria.
    private const string ProductionEligibleSql="""
        d.ativo AND p.ativo AND u.ativo AND l.ativo AND e.ativo
        AND (p.controla_lote OR l.padrao) AND (d.controla_endereco OR e.padrao)
        AND l.situacao_qualidade='L'
        AND (l.validade IS NULL OR l.validade>=(clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date)
        """;

    public async Task<IReadOnlyList<ProductionAvailability>> AvailabilityAsync(DbSession s,Guid company,Guid branch,Guid[] products,CancellationToken ct)
        =>(await s.Connection.QueryAsync<ProductionAvailability>(new CommandDefinition($$"""
            SELECT b.produto_id AS ProdutoId,sum(b.saldo_atual) AS Fisico,
                sum(b.saldo_reservado) AS Reservado,sum(b.saldo_bloqueado) AS Bloqueado,
                sum(CASE WHEN {{ProductionEligibleSql}} THEN 0 ELSE b.saldo_atual-b.saldo_reservado-b.saldo_bloqueado END) AS NaoUtilizavel,
                sum(CASE WHEN {{ProductionEligibleSql}} THEN b.saldo_atual-b.saldo_reservado-b.saldo_bloqueado ELSE 0 END) AS Disponivel
            FROM est.saldos_estoque b
            JOIN est.depositos d ON d.empresa_id=b.empresa_id AND d.id=b.deposito_id
            JOIN est.produtos p ON p.empresa_id=b.empresa_id AND p.id=b.produto_id
            JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id
            JOIN est.lotes l ON l.empresa_id=b.empresa_id AND l.id=b.lote_id
            JOIN est.enderecos e ON e.empresa_id=b.empresa_id AND e.id=b.endereco_id
            WHERE b.empresa_id=@Company AND b.estabelecimento_id=@Branch AND b.produto_id=ANY(@Products)
            GROUP BY b.produto_id
            """,new {Company=company,Branch=branch,Products=products},s.Transaction,cancellationToken:ct))).AsList();
}

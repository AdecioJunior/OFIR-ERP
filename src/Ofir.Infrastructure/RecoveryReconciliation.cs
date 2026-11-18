using Dapper;
using Npgsql;
namespace Ofir.Infrastructure;

// Read-only recovery projection. Only counts divergences; never adjusts an owner's ledger.
public sealed record RecoveryReconciliation(long PhysicalDifferences,long ReservationDifferences,long QualityDifferences)
{
    public bool Consistent=>PhysicalDifferences==0&&ReservationDifferences==0&&QualityDifferences==0;
    public static async Task<RecoveryReconciliation> ReadAsync(NpgsqlConnection c,NpgsqlTransaction? tx,CancellationToken ct=default)
        =>await c.QuerySingleAsync<RecoveryReconciliation>(new CommandDefinition("""
            WITH physical AS (
                SELECT empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,sum(CASE tipo WHEN 'E' THEN quantidade ELSE -quantidade END) AS quantity
                FROM est.movimentos GROUP BY 1,2,3,4,5,6
            ), reserved AS (
                SELECT empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,sum(quantity) AS quantity FROM (
                    SELECT empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,quantidade-consumida-liberada AS quantity FROM est.reservas
                    UNION ALL SELECT empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,aberta FROM est.empenhos_producao
                ) r GROUP BY 1,2,3,4,5,6
            ), quality AS (
                SELECT q.empresa_id,q.estabelecimento_id,m.deposito_id,m.produto_id,m.lote_id,m.endereco_id,sum(q.pendente) AS quantity
                FROM est.producao_qualidade q JOIN est.movimentos m ON m.empresa_id=q.empresa_id AND m.id=q.movimento_id
                WHERE NOT q.estornada GROUP BY 1,2,3,4,5,6
            ) SELECT
                (SELECT count(*) FROM est.saldos_estoque s FULL JOIN physical p USING(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id) WHERE coalesce(s.saldo_atual,0)<>coalesce(p.quantity,0)) AS PhysicalDifferences,
                (SELECT count(*) FROM est.saldos_estoque s FULL JOIN reserved r USING(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id) WHERE coalesce(s.saldo_reservado,0)<>coalesce(r.quantity,0)) AS ReservationDifferences,
                (SELECT count(*) FROM est.saldos_estoque s FULL JOIN quality q USING(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id) WHERE coalesce(s.saldo_bloqueado,0)<>coalesce(q.quantity,0)) AS QualityDifferences
            """,transaction:tx,commandTimeout:120,cancellationToken:ct));
}

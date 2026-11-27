using Dapper;
using Ofir.Infrastructure;
namespace Ofir.Estoque;
public sealed record ReceiptBalance(Guid RecebimentoId,int Sequencia,Guid MovimentoId,Guid ProdutoId,Guid UnidadeId,decimal Quantidade,decimal Estornada)
{
    public decimal Liquida=>Quantidade-Estornada;
}
public sealed partial class ReceiptBalanceDirectory
{
    public static async Task<IReadOnlyList<ReceiptBalance>> ReadAsync(DbSession s,Guid company,Guid branch,Guid[] receipts,CancellationToken ct)=>
        (await s.Connection.QueryAsync<ReceiptBalance>(new CommandDefinition("""
            SELECT i.recebimento_id AS RecebimentoId,i.sequencia,m.id AS MovimentoId,m.produto_id AS ProdutoId,m.unidade_id AS UnidadeId,
                m.quantidade AS Quantidade,coalesce(c.quantidade_estornada,0) AS Estornada
            FROM est.recebimento_itens i JOIN est.movimentos m ON m.empresa_id=i.empresa_id AND m.id=i.movimento_id
            LEFT JOIN est.controles_estorno c ON c.empresa_id=m.empresa_id AND c.movimento_id=m.id
            WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.recebimento_id=ANY(@Receipts)
            """,new{Company=company,Branch=branch,Receipts=receipts},s.Transaction,cancellationToken:ct))).AsList();
}

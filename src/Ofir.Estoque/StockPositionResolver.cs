using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

internal sealed record StockPositionInfo(Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,Guid UnidadeId,bool Active,bool Usable);
internal static class StockPositionResolver
{
    private sealed record PositionRequirements(bool ControlaLote,bool ControlaEndereco);
    internal static async Task<StockPositionInfo> ResolveAsync(DbSession s,Guid company,Guid branch,StockPosition input,CancellationToken ct,string? context=null)
    {
        var result=await s.Connection.QuerySingleOrDefaultAsync<StockPositionInfo>(new CommandDefinition("""
            SELECT d.id AS DepositoId,p.id AS ProdutoId,l.id AS LoteId,e.id AS EnderecoId,p.unidade_id AS UnidadeId,
                (d.ativo AND p.ativo AND u.ativo AND l.ativo AND e.ativo) AS Active,
                (l.situacao_qualidade='L' AND (l.validade IS NULL OR l.validade>=(clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date)) AS Usable
            FROM est.depositos d JOIN est.produtos p ON p.empresa_id=d.empresa_id AND p.id=@ProdutoId
            JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id
            JOIN est.lotes l ON l.empresa_id=p.empresa_id AND l.produto_id=p.id
                AND (l.id=@LoteId OR (@LoteId IS NULL AND NOT p.controla_lote AND l.padrao))
            JOIN est.enderecos e ON e.empresa_id=d.empresa_id AND e.deposito_id=d.id
                AND (e.id=@EnderecoId OR (@EnderecoId IS NULL AND NOT d.controla_endereco AND e.padrao))
            WHERE d.empresa_id=@Company AND d.estabelecimento_id=@Branch AND d.id=@DepositoId
                AND (p.controla_lote OR l.padrao) AND (d.controla_endereco OR e.padrao)
            FOR SHARE OF d,p,u,l,e
            """,new { Company=company,Branch=branch,input.DepositoId,input.ProdutoId,input.LoteId,input.EnderecoId },s.Transaction,cancellationToken:ct));
        if(result is not null)return result;
        var prefix=context is null?"":context+": ";
        var requirements=await s.Connection.QuerySingleOrDefaultAsync<PositionRequirements>(new CommandDefinition("""
            SELECT p.controla_lote AS ControlaLote,d.controla_endereco AS ControlaEndereco
            FROM est.depositos d JOIN est.produtos p ON p.empresa_id=d.empresa_id AND p.id=@ProdutoId
            WHERE d.empresa_id=@Company AND d.estabelecimento_id=@Branch AND d.id=@DepositoId
            """,new {Company=company,Branch=branch,input.ProdutoId,input.DepositoId},s.Transaction,cancellationToken:ct));
        if(requirements is {ControlaLote:true} && input.LoteId is null)
            throw new CatalogValidationException(prefix+"selecione o lote. Este produto possui controle de lote; a opção automática não se aplica.");
        if(requirements is {ControlaEndereco:true} && input.EnderecoId is null)
            throw new CatalogValidationException(prefix+"selecione o endereço de estoque. Este depósito possui controle de endereçamento; a opção automática não se aplica.");
        throw new CatalogValidationException(prefix+"selecione depósito, produto, lote e endereço compatíveis com esta unidade. Lote/endereço são obrigatórios quando há controle.");
    }
}

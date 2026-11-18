using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ProductionStockPosition(Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,Guid UnidadeId,bool Active,bool Usable);
public sealed record ProductionStockEffect(StockPosition Position,decimal Quantity,Guid? OriginalMovementId=null,Guid? UnitId=null);
public sealed record ProductionStockMovement(Guid Id,Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,Guid UnidadeId,decimal Quantity);

// Contrato interno: usa exclusivamente a sessão transacional do caso de uso de Produção.
public sealed partial class ProductionStockService
{
    public async Task<ProductionStockPosition> ResolveAsync(DbSession s,Guid company,Guid branch,StockPosition position,CancellationToken ct)
    {
        var p=await StockPositionResolver.ResolveAsync(s,company,branch,position,ct,"Produção");
        return new(p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,p.UnidadeId,p.Active,p.Usable);
    }
    public async Task<IReadOnlyList<ProductionStockMovement>> ApplyAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid report,
        IReadOnlyList<ProductionStockEffect> effects,string reason,bool reversal,CancellationToken ct)
    {
        StockLedger.Reason(reason);
        var allowed=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("""
            SELECT EXISTS(SELECT 1 FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
                JOIN infra.estabelecimentos b ON b.empresa_id=a.empresa_id AND b.id=a.estabelecimento_id
                JOIN infra.empresas e ON e.id=a.empresa_id
                WHERE a.usuario_id=@Actor AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch AND @Permission=ANY(a.permissoes)
                AND u.ativo AND b.ativo AND e.ativo AND NOT u.trocar_senha AND u.versao_sessao=@Session)
            """,new {Actor=AccessService.ActorId(actor),Company=company,Branch=branch,Session=AccessService.SessionVersion(actor),Permission=reversal?"producao.estornar":"producao.apontar"},s.Transaction,cancellationToken:ct));
        if(!allowed)throw new AccessDeniedException();
        var resolved=new List<(ProductionStockEffect Effect,StockPositionInfo Position)>();
        foreach(var effect in effects.OrderBy(e=>e.Position.ProdutoId).ThenBy(e=>e.Position.LoteId).ThenBy(e=>e.Position.DepositoId).ThenBy(e=>e.Position.EnderecoId)) {
            StockLedger.Quantity(Math.Abs(effect.Quantity));
            var p=await StockPositionResolver.ResolveAsync(s,company,branch,effect.Position,ct,"Produção");
            if(!reversal && (!p.Active || effect.Quantity<0 && !p.Usable))throw new CatalogValidationException("Insumos devem estar ativos, dentro da validade e liberados; a posição do produto deve estar ativa.");
            if(effect.UnitId is {} unit && unit!=p.UnidadeId)throw new CatalogValidationException("A unidade base mudou após o planejamento. Confira o cadastro antes de apontar.");
            resolved.Add((effect,p with {UnidadeId=effect.UnitId??p.UnidadeId}));
        }
        var result=new List<ProductionStockMovement>();
        foreach(var (effect,p) in resolved) {
            var q=Math.Abs(effect.Quantity);
            var args=new {Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Quantity=q,Max=StockMovementService.MaxQuantity};
            var sql=effect.Quantity>0?"""
                INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual)
                VALUES(@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Quantity)
                ON CONFLICT(empresa_id,deposito_id,produto_id,lote_id,endereco_id) DO UPDATE
                SET saldo_atual=est.saldos_estoque.saldo_atual+@Quantity,ultima_movimentacao_utc=clock_timestamp()
                WHERE est.saldos_estoque.saldo_atual<=@Max-@Quantity
                """:"""
                UPDATE est.saldos_estoque SET saldo_atual=saldo_atual-@Quantity,ultima_movimentacao_utc=clock_timestamp()
                WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId
                AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity
                """;
            if(await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
            var id=Guid.NewGuid();
            await StockLedger.MovementAsync(s,id,company,branch,p,effect.Quantity>0?"E":"S",q,reason,AccessService.ActorId(actor),Guid.NewGuid(),null,effect.OriginalMovementId,ct,production:report);
            result.Add(new(id,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,p.UnidadeId,effect.Quantity));
        }
        return result;
    }
    public async Task<IReadOnlyList<ProductionStockEffect>> ReversalEffectsAsync(DbSession s,Guid company,Guid branch,Guid report,CancellationToken ct)
    {
        var rows=await s.Connection.QueryAsync<OriginalEffect>(new CommandDefinition("SELECT id,deposito_id AS Depot,produto_id AS Product,lote_id AS Lot,endereco_id AS Address,unidade_id AS Unit,CASE tipo WHEN 'E' THEN -quantidade ELSE quantidade END AS Quantity FROM est.movimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND producao_id=@Report AND movimento_origem_id IS NULL",new {Company=company,Branch=branch,Report=report},s.Transaction,cancellationToken:ct));
        return rows.Select(r=>new ProductionStockEffect(new(r.Depot,r.Product,r.Lot,r.Address),r.Quantity,r.Id,r.Unit)).ToArray();
    }
    private sealed record OriginalEffect(Guid Id,Guid Depot,Guid Product,Guid Lot,Guid Address,Guid Unit,decimal Quantity);
}

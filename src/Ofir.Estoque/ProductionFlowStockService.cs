using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ProductionMaterialRequirement(Guid EtapaId,Guid ProdutoId,Guid UnidadeId,decimal Quantidade);
public sealed record ProductionQuality(Guid ApontamentoId,decimal Quantidade,decimal Pendente,decimal Aprovada,bool Estornada);

public sealed partial class ProductionStockService
{
    // Seleção FEFO na unidade da OP. Os recursos e saldos são estabilizados antes do rateio.
    public async Task AllocateOrderAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,IReadOnlyList<ProductionMaterialRequirement> requirements,CancellationToken ct)
    {
        var candidates=(await s.Connection.QueryAsync<AllocationPosition>(new CommandDefinition($$"""
            SELECT b.deposito_id AS DepositoId,b.produto_id AS ProdutoId,b.lote_id AS LoteId,b.endereco_id AS EnderecoId
            FROM est.saldos_estoque b
            JOIN est.depositos d ON d.empresa_id=b.empresa_id AND d.id=b.deposito_id
            JOIN est.produtos p ON p.empresa_id=b.empresa_id AND p.id=b.produto_id
            JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id
            JOIN est.lotes l ON l.empresa_id=b.empresa_id AND l.id=b.lote_id
            JOIN est.enderecos e ON e.empresa_id=b.empresa_id AND e.id=b.endereco_id
            WHERE b.empresa_id=@Company AND b.estabelecimento_id=@Branch AND b.produto_id=ANY(@Products)
              AND {{ProductionEligibleSql}}
            ORDER BY l.validade NULLS LAST,b.produto_id,b.lote_id,b.deposito_id,b.endereco_id
            """,new {Company=company,Branch=branch,Products=requirements.Select(r=>r.ProdutoId).Distinct().ToArray()},s.Transaction,cancellationToken:ct))).AsList();
        await PreparePositionsAsync(s,company,branch,candidates.Select(p=>p.Position),ct);
        foreach(var requirement in requirements.OrderBy(r=>r.ProdutoId).ThenBy(r=>r.EtapaId))
        {
            var remaining=requirement.Quantidade;
            foreach(var candidate in candidates.Where(p=>p.ProdutoId==requirement.ProdutoId))
            {
                var p=candidate.Position;
                var available=await s.Connection.QuerySingleAsync<decimal>(new CommandDefinition("SELECT saldo_atual-saldo_reservado-saldo_bloqueado FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId",new {Company=company,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId},s.Transaction,cancellationToken:ct));
                var quantity=Math.Min(remaining,available);
                if(quantity<=0)continue;
                await ReserveAsync(s,actor,company,branch,order,requirement.EtapaId,[new(p,quantity,UnitId:requirement.UnidadeId)],"Empenho na liberação da ordem",ct);
                remaining-=quantity;if(remaining==0)break;
            }
            if(remaining>0)throw new StockInsufficientException();
        }
    }
    private sealed record AllocationPosition(Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId)
    {public StockPosition Position=>new(DepositoId,ProdutoId,LoteId,EnderecoId);}

    public async Task ReleaseOrderAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid? report,string reason,CancellationToken ct)
    {
        var rows=(await CommitmentsAsync(s,company,branch,order,ct)).Where(r=>r.Aberta>0).ToArray();
        await PreparePositionsAsync(s,company,branch,rows.Select(Position),ct);
        foreach(var row in rows)await ReduceCommitment(s,actor,company,row,report,"L",row.Aberta,reason,ct);
    }
    public async Task BlockProductionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid report,ProductionStockMovement movement,CancellationToken ct)
    {
        var args=new {Company=company,Branch=branch,Report=report,Movement=movement.Id,movement.DepositoId,movement.ProdutoId,movement.LoteId,movement.EnderecoId,Quantity=movement.Quantity};
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.saldos_estoque SET saldo_bloqueado=saldo_bloqueado+@Quantity WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity",args,s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
        await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.producao_qualidade(empresa_id,estabelecimento_id,apontamento_id,movimento_id,quantidade,pendente) VALUES(@Company,@Branch,@Report,@Movement,@Quantity,@Quantity)",args,s.Transaction,cancellationToken:ct));
        await QualityEventAsync(s,actor,company,report,"B",movement.Quantity,"Entrada de produção aguardando aprovação",ct);
    }
    public async Task<IReadOnlyList<ProductionQuality>> ProductionQualityAsync(DbSession s,Guid company,Guid branch,Guid order,CancellationToken ct)
        =>(await s.Connection.QueryAsync<ProductionQuality>(new CommandDefinition("SELECT q.apontamento_id AS ApontamentoId,q.quantidade,q.pendente,q.aprovada,q.estornada FROM est.producao_qualidade q JOIN prod.apontamentos a ON a.empresa_id=q.empresa_id AND a.id=q.apontamento_id WHERE q.empresa_id=@Company AND q.estabelecimento_id=@Branch AND a.ordem_id=@Order ORDER BY a.instante_utc,q.apontamento_id",new {Company=company,Branch=branch,Order=order},s.Transaction,cancellationToken:ct))).AsList();

    public async Task ApproveProductionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid report,decimal quantity,string reason,CancellationToken ct)
    {
        StockLedger.Quantity(quantity);
        var q=await QualityPositionAsync(s,company,branch,report,ct)??throw new CatalogValidationException("Este apontamento não possui produto aguardando qualidade.");
        await PreparePositionsAsync(s,company,branch,[q.Position],ct);
        if(q.Estornada || quantity>q.Pendente)throw new CatalogValidationException("Informe quantidade até o saldo pendente de aprovação.");
        var resolved=await ResolveAsync(s,company,branch,q.Position,ct);
        if(!resolved.Active || !resolved.Usable)throw new CatalogValidationException("O lote deve estar ativo, liberado e dentro da validade para aprovar o produto.");
        await AdjustQualityBlockAsync(s,company,q,quantity,ct);
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.producao_qualidade SET pendente=pendente-@Quantity,aprovada=aprovada+@Quantity WHERE empresa_id=@Company AND apontamento_id=@Report AND NOT estornada AND pendente>=@Quantity",new {Company=company,Report=report,Quantity=quantity},s.Transaction,cancellationToken:ct))!=1)throw new CatalogConflictException();
        await QualityEventAsync(s,actor,company,report,"A",quantity,reason,ct);
    }
    public async Task ReverseProductionQualityAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid report,string reason,CancellationToken ct)
    {
        var q=await QualityPositionAsync(s,company,branch,report,ct);if(q is null)return;
        if(q.Estornada)throw new CatalogValidationException("Entrada já estornada.");
        // PrepareReversalAsync já estabilizou todos os recursos/saldos antes deste ponto.
        if(q.Pendente>0)await AdjustQualityBlockAsync(s,company,q,q.Pendente,ct);
        await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.producao_qualidade SET estornada=true WHERE empresa_id=@Company AND apontamento_id=@Report",new {Company=company,Report=report},s.Transaction,cancellationToken:ct));
        await QualityEventAsync(s,actor,company,report,"E",q.Quantidade,reason,ct);
    }
    private static async Task AdjustQualityBlockAsync(DbSession s,Guid company,QualityPosition q,decimal quantity,CancellationToken ct)
    {
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.saldos_estoque SET saldo_bloqueado=saldo_bloqueado-@Quantity WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_bloqueado>=@Quantity",new {Company=company,q.DepositoId,q.ProdutoId,q.LoteId,q.EnderecoId,Quantity=quantity},s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
    }
    private static Task<QualityPosition?> QualityPositionAsync(DbSession s,Guid company,Guid branch,Guid report,CancellationToken ct)
        =>s.Connection.QuerySingleOrDefaultAsync<QualityPosition>(new CommandDefinition("SELECT m.deposito_id AS DepositoId,m.produto_id AS ProdutoId,m.lote_id AS LoteId,m.endereco_id AS EnderecoId,q.quantidade,q.pendente,q.estornada FROM est.producao_qualidade q JOIN est.movimentos m ON m.empresa_id=q.empresa_id AND m.id=q.movimento_id WHERE q.empresa_id=@Company AND q.estabelecimento_id=@Branch AND q.apontamento_id=@Report",new {Company=company,Branch=branch,Report=report},s.Transaction,cancellationToken:ct));
    private sealed record QualityPosition(Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,decimal Quantidade,decimal Pendente,bool Estornada)
    {public StockPosition Position=>new(DepositoId,ProdutoId,LoteId,EnderecoId);}
    private static Task QualityEventAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid report,string type,decimal quantity,string reason,CancellationToken ct)
        =>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.producao_qualidade_eventos(id,empresa_id,apontamento_id,tipo,quantidade,usuario_id,motivo) VALUES(@Id,@Company,@Report,@Type,@Quantity,@Actor,@Reason)",new {Id=Guid.NewGuid(),Company=company,Report=report,Type=type,Quantity=quantity,Actor=AccessService.ActorId(actor),Reason=reason},s.Transaction,cancellationToken:ct));
}

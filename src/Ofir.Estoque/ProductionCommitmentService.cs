using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ProductionCommitment(Guid Id,Guid EtapaId,Guid ProdutoId,Guid DepositoId,Guid LoteId,Guid EnderecoId,Guid UnidadeId,decimal Quantidade,decimal Aberta,string Posicao);
public sealed partial class ProductionStockService
{
    public async Task<IReadOnlyList<ProductionCommitment>> CommitmentsAsync(DbSession s,Guid company,Guid branch,Guid order,CancellationToken ct)
        =>(await s.Connection.QueryAsync<ProductionCommitment>(new CommandDefinition("""
            SELECT r.id,r.etapa_id AS EtapaId,r.produto_id AS ProdutoId,r.deposito_id AS DepositoId,r.lote_id AS LoteId,r.endereco_id AS EnderecoId,r.unidade_id AS UnidadeId,r.quantidade,r.aberta,
                d.codigo||' / '||e.codigo||' · Lote '||l.codigo AS Posicao
            FROM est.empenhos_producao r JOIN est.depositos d ON d.empresa_id=r.empresa_id AND d.id=r.deposito_id
            JOIN est.enderecos e ON e.empresa_id=r.empresa_id AND e.id=r.endereco_id JOIN est.lotes l ON l.empresa_id=r.empresa_id AND l.id=r.lote_id
            WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.ordem_id=@Order ORDER BY r.id
            """,new {Company=company,Branch=branch,Order=order},s.Transaction,cancellationToken:ct))).AsList();

    // Todos os recursos e saldos são bloqueados na mesma ordem antes de alterar reservas ou físico.
    public async Task PreparePositionsAsync(DbSession s,Guid company,Guid branch,IEnumerable<StockPosition> positions,CancellationToken ct)
    {
        var resolved=new List<ProductionStockPosition>();
        foreach(var position in positions.Distinct().OrderBy(p=>p.ProdutoId).ThenBy(p=>p.LoteId).ThenBy(p=>p.DepositoId).ThenBy(p=>p.EnderecoId))
            resolved.Add(await ResolveAsync(s,company,branch,position,ct));
        foreach(var p in resolved.Distinct().OrderBy(p=>p.ProdutoId).ThenBy(p=>p.LoteId).ThenBy(p=>p.DepositoId).ThenBy(p=>p.EnderecoId))
        {
            await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual)
                VALUES(@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,0) ON CONFLICT DO NOTHING;
                SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId FOR UPDATE;
                """,new {Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId},s.Transaction,cancellationToken:ct));
        }
    }
    private static StockPosition Position(ProductionCommitment r)=>new(r.DepositoId,r.ProdutoId,r.LoteId,r.EnderecoId);
    private static async Task AuthorizeCommitmentAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct)
    {
        var allowed=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("""
            SELECT EXISTS(SELECT 1 FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
            JOIN infra.estabelecimentos b ON b.empresa_id=a.empresa_id AND b.id=a.estabelecimento_id JOIN infra.empresas e ON e.id=a.empresa_id
            WHERE a.usuario_id=@Actor AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch AND 'producao.gerir'=ANY(a.permissoes)
            AND u.ativo AND b.ativo AND e.ativo AND NOT u.trocar_senha AND u.versao_sessao=@Session)
            """,new {Company=company,Branch=branch,Actor=AccessService.ActorId(actor),Session=AccessService.SessionVersion(actor)},s.Transaction,cancellationToken:ct));
        if(!allowed)throw new AccessDeniedException();
    }
    public async Task ReserveAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid step,IReadOnlyList<ProductionStockEffect> materials,string reason,CancellationToken ct)
    {
        await AuthorizeCommitmentAsync(s,actor,company,branch,ct);
        await PreparePositionsAsync(s,company,branch,materials.Select(m=>m.Position),ct);
        foreach(var m in materials.OrderBy(m=>m.Position.ProdutoId))
        {
            StockLedger.Quantity(m.Quantity);var p=await ResolveAsync(s,company,branch,m.Position,ct);
            if(!p.Active || !p.Usable || p.UnidadeId!=m.UnitId)throw new CatalogValidationException("Empenho exige posição ativa, lote liberado e unidade da ficha técnica.");
            var args=new {Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Quantity=m.Quantity};
            if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.saldos_estoque SET saldo_reservado=saldo_reservado+@Quantity WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity",args,s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
            var id=Guid.NewGuid();
            await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.empenhos_producao(id,empresa_id,estabelecimento_id,ordem_id,etapa_id,deposito_id,produto_id,lote_id,endereco_id,unidade_id,quantidade,aberta) VALUES(@Id,@Company,@Branch,@Order,@Step,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@UnidadeId,@Quantity,@Quantity)",new {Id=id,Company=company,Branch=branch,Order=order,Step=step,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,p.UnidadeId,Quantity=m.Quantity},s.Transaction,cancellationToken:ct));
            await CommitmentEvent(s,actor,company,id,null,"E",m.Quantity,reason,ct);
        }
    }
    public async Task ConsumeCommitmentsAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid step,Guid report,IReadOnlyList<ProductionStockEffect> effects,bool complete,bool release,string reason,CancellationToken ct)
    {
        var rows=(await CommitmentsAsync(s,company,branch,order,ct)).Where(r=>r.EtapaId==step && r.Aberta>0).ToList();
        await PreparePositionsAsync(s,company,branch,effects.Select(e=>e.Position).Concat(rows.Select(Position)),ct);
        var normalized=new List<ProductionStockEffect>();
        foreach(var effect in effects){var p=await ResolveAsync(s,company,branch,effect.Position,ct);normalized.Add(effect with {Position=new(p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId)});}
        var pending=normalized.Where(e=>e.Quantity<0).ToDictionary(e=>e.Position,e=>-e.Quantity);
        foreach(var row in rows)
        {
            var position=Position(row);var consume=Math.Min(row.Aberta,pending.GetValueOrDefault(position));
            pending[position]=pending.GetValueOrDefault(position)-consume;
            if(consume>0)await ReduceCommitment(s,actor,company,row,report,"C",consume,reason,ct);
            var remaining=row.Aberta-consume;
            if(complete && remaining>0)
            {
                if(!release)throw new CatalogValidationException("Sobra material empenhado nesta fase. Confirme a liberação do restante ao concluir.");
                await ReduceCommitment(s,actor,company,row,report,"L",remaining,reason,ct);
            }
        }
    }
    public async Task ReleaseCommitmentsAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid step,string reason,CancellationToken ct)
    {
        await AuthorizeCommitmentAsync(s,actor,company,branch,ct);
        var rows=(await CommitmentsAsync(s,company,branch,order,ct)).Where(r=>r.EtapaId==step && r.Aberta>0).ToList();
        if(rows.Count==0)throw new CatalogValidationException("A fase não tem empenho aberto para liberar.");
        await PreparePositionsAsync(s,company,branch,rows.Select(Position),ct);
        foreach(var row in rows)await ReduceCommitment(s,actor,company,row,null,"L",row.Aberta,reason,ct);
    }
    private static async Task ReduceCommitment(DbSession s,ClaimsPrincipal actor,Guid company,ProductionCommitment row,Guid? report,string type,decimal quantity,string reason,CancellationToken ct)
    {
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.empenhos_producao SET aberta=aberta-@Quantity WHERE empresa_id=@Company AND id=@Id AND aberta>=@Quantity",new {Company=company,row.Id,Quantity=quantity},s.Transaction,cancellationToken:ct))!=1)throw new CatalogConflictException();
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.saldos_estoque SET saldo_reservado=saldo_reservado-@Quantity WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_reservado>=@Quantity",new {Company=company,row.DepositoId,row.ProdutoId,row.LoteId,row.EnderecoId,Quantity=quantity},s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
        await CommitmentEvent(s,actor,company,row.Id,report,type,quantity,reason,ct);
    }
    public async Task PrepareReversalAsync(DbSession s,Guid company,Guid branch,Guid order,Guid report,IReadOnlyList<ProductionStockEffect> effects,CancellationToken ct)
    {
        var rows=await CommitmentsAsync(s,company,branch,order,ct);
        var ids=(await s.Connection.QueryAsync<Guid>(new CommandDefinition("SELECT DISTINCT empenho_id FROM est.empenho_producao_eventos WHERE empresa_id=@Company AND apontamento_id=@Report AND tipo IN ('C','L')",new {Company=company,Report=report},s.Transaction,cancellationToken:ct))).ToHashSet();
        await PreparePositionsAsync(s,company,branch,effects.Select(e=>e.Position).Concat(rows.Where(r=>ids.Contains(r.Id)).Select(Position)),ct);
    }
    public async Task RestoreCommitmentsAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid report,string reason,CancellationToken ct)
    {
        var rows=await CommitmentsAsync(s,company,branch,order,ct);
        var events=await s.Connection.QueryAsync<RestoreEntry>(new CommandDefinition("SELECT empenho_id AS Id,sum(quantidade) AS Quantity FROM est.empenho_producao_eventos WHERE empresa_id=@Company AND apontamento_id=@Report AND tipo IN ('C','L') GROUP BY empenho_id ORDER BY empenho_id",new {Company=company,Report=report},s.Transaction,cancellationToken:ct));
        foreach(var entry in events)
        {
            var row=rows.Single(r=>r.Id==entry.Id);
            if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.saldos_estoque SET saldo_reservado=saldo_reservado+@Quantity WHERE empresa_id=@Company AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity",new {Company=company,row.DepositoId,row.ProdutoId,row.LoteId,row.EnderecoId,entry.Quantity},s.Transaction,cancellationToken:ct))!=1)throw new StockInsufficientException();
            if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.empenhos_producao SET aberta=aberta+@Quantity WHERE empresa_id=@Company AND id=@Id AND aberta+@Quantity<=quantidade",new {Company=company,entry.Id,entry.Quantity},s.Transaction,cancellationToken:ct))!=1)throw new CatalogConflictException();
            await CommitmentEvent(s,actor,company,row.Id,report,"R",entry.Quantity,reason,ct);
        }
    }
    private sealed record RestoreEntry(Guid Id,decimal Quantity);
    private static Task CommitmentEvent(DbSession s,ClaimsPrincipal actor,Guid company,Guid commitment,Guid? report,string type,decimal quantity,string reason,CancellationToken ct)
        =>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.empenho_producao_eventos(id,empresa_id,empenho_id,apontamento_id,tipo,quantidade,usuario_id,motivo) VALUES(@Id,@Company,@Commitment,@Report,@Type,@Quantity,@Actor,@Reason)",new {Id=Guid.NewGuid(),Company=company,Commitment=commitment,Report=report,Type=type,Quantity=quantity,Actor=AccessService.ActorId(actor),Reason=reason},s.Transaction,cancellationToken:ct));
}

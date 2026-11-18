using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ReverseStockInput(Guid OperationId,Guid MovementId,decimal Quantity,string Reason);
public sealed record StockEntryOriginDetail(Guid? FornecedorId,string? Fornecedor,string? Documento);
public sealed record StockMovementDetail(StockMovementRow Movement,StockPage<StockMovementRow> Reversals)
{ public StockEntryOriginDetail? Origin {get;init;} public Guid? RecebimentoId{get;init;} }

public sealed class StockReversalService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private sealed record Original(Guid Id,Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,Guid UnidadeId,
        string Tipo,decimal Quantidade,Guid? OrigemId,Guid? ReservaId,Guid? TransferenciaId,Guid? ProducaoId);

    public Task<Guid> ReverseAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReverseStockInput input,CancellationToken ct)
    {
        var quantity=StockLedger.Quantity(input.Quantity); var reason=StockLedger.Reason(input.Reason);
        var actorId=AccessService.ActorId(actor);
        var hash=StockLedger.Hash(new {Version=1,Company=company,Branch=branch,Actor=actorId,input.MovementId,Quantity=quantity,Reason=reason});
        Original? original=null; StockPositionInfo? position=null;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.estornar","estoque.estornar",input.OperationId,hash,
            async(s,token)=> {
                original=await s.Connection.QuerySingleOrDefaultAsync<Original>(new CommandDefinition("""
                    SELECT id,deposito_id AS DepositoId,produto_id AS ProdutoId,lote_id AS LoteId,endereco_id AS EnderecoId,
                        unidade_id AS UnidadeId,tipo::text AS Tipo,quantidade,movimento_origem_id AS OrigemId,reserva_id AS ReservaId,transferencia_id AS TransferenciaId,producao_id AS ProducaoId
                    FROM est.movimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id
                    """,new {Company=company,Branch=branch,Id=input.MovementId},s.Transaction,cancellationToken:token));
                if(original is null) throw new AccessDeniedException();
                if(original.ProducaoId is not null) throw new CatalogValidationException("Movimento vinculado à produção: estorne o apontamento para compensar todos os seus efeitos juntos.");
                if(original.TransferenciaId is not null) throw new CatalogValidationException("Movimento vinculado a transferência: use os procedimentos de recebimento, ocorrência e retorno para preservar trânsito e custódia.");
                position=await StockPositionResolver.ResolveAsync(s,company,branch,new(original.DepositoId,original.ProdutoId,original.LoteId,original.EnderecoId),token);
            },async(s,id,token)=> {
                var m=original!; var p=position! with {UnidadeId=m.UnidadeId};
                if(m.OrigemId is not null) throw new CatalogValidationException("Um movimento compensatório não pode ser estornado novamente.");
                var restoreReservation=m.Tipo=="S" && m.ReservaId is not null;
                var args=new { Company=company,Branch=branch,Original=m.Id,OriginalQuantity=m.Quantidade,Quantity=input.Quantity,
                    p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Reservation=m.ReservaId,Restore=restoreReservation,Max=StockMovementService.MaxQuantity };
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.controles_estorno(empresa_id,estabelecimento_id,movimento_id,quantidade_original)
                    VALUES(@Company,@Branch,@Original,@OriginalQuantity) ON CONFLICT DO NOTHING
                    """,args,s.Transaction,cancellationToken:token));
                var reversed=await s.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE est.controles_estorno SET quantidade_estornada=quantidade_estornada+@Quantity
                    WHERE empresa_id=@Company AND movimento_id=@Original AND quantidade_estornada<=quantidade_original-@Quantity
                    """,args,s.Transaction,cancellationToken:token));
                if(reversed!=1) throw new CatalogValidationException("A quantidade ultrapassa o saldo ainda estornável deste movimento.");
                if(restoreReservation)
                {
                    // Atualização condicional bloqueia a reserva antes do saldo e preserva seu titular.
                    var restored=await s.Connection.ExecuteAsync(new CommandDefinition("""
                        UPDATE est.reservas SET consumida=consumida-@Quantity
                        WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Reservation AND consumida>=@Quantity
                        """,args,s.Transaction,cancellationToken:token));
                    if(restored!=1) throw new InvalidOperationException("Consumo de reserva inconsistente com o movimento original.");
                }
                var sql=m.Tipo=="E"?"""
                    UPDATE est.saldos_estoque SET saldo_atual=saldo_atual-@Quantity,ultima_movimentacao_utc=clock_timestamp()
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId
                        AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity
                    """:"""
                    UPDATE est.saldos_estoque SET saldo_atual=saldo_atual+@Quantity,
                        saldo_reservado=saldo_reservado+CASE WHEN @Restore THEN @Quantity ELSE 0 END,ultima_movimentacao_utc=clock_timestamp()
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId
                        AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual<=@Max-@Quantity
                    """;
                if(await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token))!=1)
                    throw new StockInsufficientException();
                await StockLedger.MovementAsync(s,id,company,branch,p,m.Tipo=="E"?"S":"E",input.Quantity,reason,actorId,input.OperationId,m.ReservaId,m.Id,token);
                if(restoreReservation) await StockLedger.EventAsync(s,id,company,branch,p,m.ReservaId!.Value,"E",input.Quantity,reason,actorId,input.OperationId,token);
            },ct);
    }

    private const string ReadSql="""
        SELECT m.id,m.operacao_id AS OperacaoId,m.tipo::text AS Tipo,m.quantidade,u.codigo AS Unidade,d.codigo AS Deposito,
            p.codigo||' — '||p.nome AS Produto,l.codigo AS Lote,e.codigo AS Endereco,m.motivo,m.instante_utc AS InstanteUtc,
            m.movimento_origem_id AS OrigemId,m.reserva_id AS ReservaId,coalesce(c.quantidade_estornada,(SELECT sum(r.quantidade) FROM est.movimentos r WHERE r.empresa_id=m.empresa_id AND r.movimento_origem_id=m.id AND r.producao_id IS NOT NULL),0) AS Estornada,m.transferencia_id AS TransferenciaId,m.producao_id AS ProducaoId,NULL::numeric AS SaldoFisico
        FROM est.movimentos m JOIN est.depositos d ON d.empresa_id=m.empresa_id AND d.id=m.deposito_id
        JOIN est.produtos p ON p.empresa_id=m.empresa_id AND p.id=m.produto_id
        JOIN est.unidades u ON u.empresa_id=m.empresa_id AND u.id=m.unidade_id
        JOIN est.lotes l ON l.empresa_id=m.empresa_id AND l.id=m.lote_id
        JOIN est.enderecos e ON e.empresa_id=m.empresa_id AND e.id=m.endereco_id
        LEFT JOIN est.controles_estorno c ON c.empresa_id=m.empresa_id AND c.movimento_id=m.id
        WHERE m.empresa_id=@Company AND m.estabelecimento_id=@Branch
        """;
    public async Task<StockMovementDetail?> DetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        if(page is <1 or >100000) throw new CatalogValidationException("Página inválida.");
        await using var connection=await source.OpenConnectionAsync(ct);
        var args=new {Company=company,Branch=branch,Id=id,Offset=(page-1)*50};
        var movement=await connection.QuerySingleOrDefaultAsync<StockMovementRow>(new CommandDefinition(ReadSql+" AND m.id=@Id",args,cancellationToken:ct));
        if(movement is null) return null;
        var reversals=(await connection.QueryAsync<StockMovementRow>(new CommandDefinition(ReadSql+" AND m.movimento_origem_id=@Id ORDER BY m.instante_utc DESC,m.id DESC OFFSET @Offset LIMIT 51",args,cancellationToken:ct))).AsList();
        var origin=await connection.QuerySingleOrDefaultAsync<StockEntryOrigin>(new CommandDefinition("SELECT fornecedor_id AS FornecedorId,documento_referencia AS Documento FROM est.entrada_origens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND movimento_id=@Id",args,cancellationToken:ct));
        string? supplier=null;
        if(origin?.FornecedorId is {} supplierId) supplier=(await PartnerDirectory.NamesAsync(connection,company,[supplierId],ct)).GetValueOrDefault(supplierId);
        var receipt=await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT recebimento_id FROM est.recebimento_itens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND movimento_id=@Movement",new {Company=company,Branch=branch,Movement=movement.OrigemId??movement.Id},cancellationToken:ct));
        return new(movement,new(reversals.Take(50).ToArray(),reversals.Count>50,page)) {Origin=origin is null?null:new(origin.FornecedorId,supplier,origin.Documento),RecebimentoId=receipt};
    }
}

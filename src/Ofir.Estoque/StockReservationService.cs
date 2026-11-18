using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ReserveStockInput(Guid OperationId,StockPosition Position,decimal Quantity,string Reference,string Reason);
public sealed record ReservationActionInput(Guid OperationId,Guid ReservationId,decimal Quantity,string Reason);
public sealed record StockReservationRow(Guid Id,Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,string Referencia,
    decimal Quantidade,decimal Consumida,decimal Liberada,decimal Pendente,string Produto,string Deposito,string Lote,string Endereco,string Unidade,DateTime CriadaUtc);

public sealed class StockReservationService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private sealed record Identity(Guid Id,Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,decimal Quantidade,decimal Consumida,decimal Liberada);

    public Task<Guid> ReserveAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReserveStockInput input,CancellationToken ct)
    {
        var quantity=StockLedger.Quantity(input.Quantity); var reason=StockLedger.Reason(input.Reason);
        var reference=input.Reference?.Trim()??"";
        if(reference.Length is <1 or >80) throw new CatalogValidationException("Informe a referência operacional com até 80 caracteres.");
        var actorId=AccessService.ActorId(actor);
        var hash=StockLedger.Hash(new { Version=1,Company=company,Branch=branch,Actor=actorId,input.Position,Quantity=quantity,Reference=reference,Reason=reason });
        StockPositionInfo? position=null;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.reservar","estoque.reservar",input.OperationId,hash,
            async(s,token)=>position=await StockPositionResolver.ResolveAsync(s,company,branch,input.Position,token),
            async(s,id,token)=> {
                var p=position!;
                if(!p.Active) throw new CatalogValidationException("Os cadastros da posição precisam estar ativos para reservar.");
                if(!p.Usable) throw new CatalogValidationException("O lote está vencido ou não está liberado pela qualidade. Reserva não permitida.");
                var args=new { Id=id,Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Actor=actorId,Reference=reference,Quantity=input.Quantity };
                var changed=await s.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE est.saldos_estoque SET saldo_reservado=saldo_reservado+@Quantity
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId
                        AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity
                    """,args,s.Transaction,cancellationToken:token));
                if(changed!=1) throw new StockInsufficientException();
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.reservas(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,titular_id,referencia,quantidade)
                    VALUES(@Id,@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Actor,@Reference,@Quantity)
                    """,args,s.Transaction,cancellationToken:token));
                await StockLedger.EventAsync(s,id,company,branch,p,id,"R",input.Quantity,reason,actorId,input.OperationId,token);
            },ct);
    }

    public Task<Guid> ReleaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReservationActionInput input,CancellationToken ct)
        => ActAsync(actor,company,branch,input,false,ct);
    public Task<Guid> ConsumeAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReservationActionInput input,CancellationToken ct)
        => ActAsync(actor,company,branch,input,true,ct);

    private Task<Guid> ActAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReservationActionInput input,bool consume,CancellationToken ct)
    {
        var quantity=StockLedger.Quantity(input.Quantity); var reason=StockLedger.Reason(input.Reason);
        var actorId=AccessService.ActorId(actor);
        var hash=StockLedger.Hash(new { Version=1,Company=company,Branch=branch,Actor=actorId,input.ReservationId,Consume=consume,Quantity=quantity,Reason=reason });
        StockPositionInfo? position=null;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.reservar",consume?"estoque.reserva.consumir":"estoque.reserva.liberar",
            input.OperationId,hash,async(s,token)=> {
                var row=await OwnedAsync(s,actorId,company,branch,input.ReservationId,false,token);
                position=await StockPositionResolver.ResolveAsync(s,company,branch,new(row.DepositoId,row.ProdutoId,row.LoteId,row.EnderecoId),token);
            },async(s,id,token)=> {
                var row=await OwnedAsync(s,actorId,company,branch,input.ReservationId,true,token);
                var p=position!;
                if(consume && !p.Active) throw new CatalogValidationException("A posição precisa estar ativa para consumir a reserva.");
                if(consume && !p.Usable) throw new CatalogValidationException("O lote está vencido ou não está liberado pela qualidade. Consumo não permitido.");
                if(input.Quantity>row.Quantidade-row.Consumida-row.Liberada) throw new CatalogValidationException("A quantidade ultrapassa o remanescente da sua reserva.");
                var args=new { Id=row.Id,Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Quantity=input.Quantity,Consume=consume };
                var changed=await s.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE est.saldos_estoque SET saldo_reservado=saldo_reservado-@Quantity,
                        saldo_atual=saldo_atual-CASE WHEN @Consume THEN @Quantity ELSE 0 END,
                        ultima_movimentacao_utc=CASE WHEN @Consume THEN clock_timestamp() ELSE ultima_movimentacao_utc END
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId
                        AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_reservado>=@Quantity
                    """,args,s.Transaction,cancellationToken:token));
                if(changed!=1) throw new InvalidOperationException("Reserva e saldo agregado inconsistentes.");
                await s.Connection.ExecuteAsync(new CommandDefinition(consume?
                    "UPDATE est.reservas SET consumida=consumida+@Quantity WHERE id=@Id AND empresa_id=@Company":
                    "UPDATE est.reservas SET liberada=liberada+@Quantity WHERE id=@Id AND empresa_id=@Company",args,s.Transaction,cancellationToken:token));
                if(consume) await StockLedger.MovementAsync(s,id,company,branch,p,"S",input.Quantity,reason,actorId,input.OperationId,row.Id,null,token);
                await StockLedger.EventAsync(s,id,company,branch,p,row.Id,consume?"C":"L",input.Quantity,reason,actorId,input.OperationId,token);
            },ct,consume?["estoque.movimentar"]:null);
    }

    private static async Task<Identity> OwnedAsync(DbSession s,Guid actor,Guid company,Guid branch,Guid id,bool locked,CancellationToken ct)
    {
        var sql="""
            SELECT id,deposito_id AS DepositoId,produto_id AS ProdutoId,lote_id AS LoteId,endereco_id AS EnderecoId,quantidade,consumida,liberada
            FROM est.reservas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND titular_id=@Actor
            """+(locked?" FOR UPDATE":"");
        return await s.Connection.QuerySingleOrDefaultAsync<Identity>(new CommandDefinition(sql,new {Company=company,Branch=branch,Id=id,Actor=actor},
            s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    }

    private const string ReadSql="""
        SELECT r.id,r.deposito_id AS DepositoId,r.produto_id AS ProdutoId,r.lote_id AS LoteId,r.endereco_id AS EnderecoId,r.referencia,
            r.quantidade,r.consumida,r.liberada,r.quantidade-r.consumida-r.liberada AS Pendente,
            p.codigo||' — '||p.nome AS Produto,d.codigo AS Deposito,l.codigo AS Lote,e.codigo AS Endereco,u.codigo AS Unidade,r.criada_utc AS CriadaUtc
        FROM est.reservas r JOIN est.produtos p ON p.empresa_id=r.empresa_id AND p.id=r.produto_id
        JOIN est.unidades u ON u.empresa_id=r.empresa_id AND u.id=p.unidade_id
        JOIN est.depositos d ON d.empresa_id=r.empresa_id AND d.id=r.deposito_id
        JOIN est.lotes l ON l.empresa_id=r.empresa_id AND l.id=r.lote_id
        JOIN est.enderecos e ON e.empresa_id=r.empresa_id AND e.id=r.endereco_id
        WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.titular_id=@Actor
        """;

    public async Task<StockReservationRow?> GetAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        await using var connection=await source.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<StockReservationRow>(new CommandDefinition(ReadSql+" AND r.id=@Id",
            new {Company=company,Branch=branch,Actor=AccessService.ActorId(actor),Id=id},cancellationToken:ct));
    }
    public async Task<StockPage<StockReservationRow>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        if(page is <1 or >100000) throw new CatalogValidationException("Página inválida.");
        await using var connection=await source.OpenConnectionAsync(ct);
        var rows=(await connection.QueryAsync<StockReservationRow>(new CommandDefinition(ReadSql+" ORDER BY r.criada_utc DESC,r.id DESC OFFSET @Offset LIMIT 51",
            new {Company=company,Branch=branch,Actor=AccessService.ActorId(actor),Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
}

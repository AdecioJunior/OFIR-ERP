using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class StockMovementChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;
        var company=Guid.NewGuid(); var branch=Guid.NewGuid(); var second=Guid.NewGuid();
        var foreignCompany=Guid.NewGuid(); var foreignBranch=Guid.NewGuid(); var user=Guid.NewGuid(); var reader=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'STOCK','Empresa estoque'),(@ForeignCompany,'STOCK.OTHER','Outra empresa estoque');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz estoque','M'),(@ForeignBranch,@ForeignCompany,'M','Outra matriz estoque','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Second,@Company,'F','Filial estoque','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'STOCK.ADMIN','Conta sintética estoque','not-used'),(@Reader,'STOCK.READER','Consulta sintética','not-used');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
              (@User,@Company,@Branch,ARRAY['estoque.consultar','estoque.movimentar','cadastros.consultar','cadastros.gerir']),
              (@User,@Company,@Second,ARRAY['estoque.consultar','estoque.movimentar','cadastros.consultar','cadastros.gerir']),
              (@Reader,@Company,@Branch,ARRAY['estoque.consultar']);
            """,new {Company=company,Branch=branch,Second=second,ForeignCompany=foreignCompany,ForeignBranch=foreignBranch,User=user,Reader=reader});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var actor=Actor(user); var readOnly=Actor(reader);
        var access=new AccessService(source); var transactions=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,transactions); var stock=new StockMovementService(source,access,transactions);
        var unit=await catalog.SaveAsync(actor,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var product=await catalog.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"P","Produto",unit,false,0),ct);
        var controlled=await catalog.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"PC","Produto controlado",unit,true,0),ct);
        var lot=await catalog.SaveAsync(actor,company,branch,CatalogKind.Lote,new(null,"L1","Lote 1",controlled,false,0),ct);
        var depot=await catalog.SaveAsync(actor,company,branch,CatalogKind.Deposito,new(null,"D","Depósito",null,false,0),ct);
        var controlledDepot=await catalog.SaveAsync(actor,company,branch,CatalogKind.Deposito,new(null,"DC","Endereçado",null,true,0),ct);
        var address=await catalog.SaveAsync(actor,company,branch,CatalogKind.Endereco,new(null,"A1","Endereço 1",controlledDepot,false,0),ct);
        var secondDepot=await catalog.SaveAsync(actor,company,second,CatalogKind.Deposito,new(null,"F","Depósito filial",null,false,0),ct);
        var position=new StockPosition(depot,product,null,null);
        StockMovementInput Input(StockMovementType type,decimal quantity,string reason="Movimento sintético")=>new(Guid.NewGuid(),type,position,quantity,reason);
        async Task<decimal> Balance()=>await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND deposito_id=@Depot AND produto_id=@Product",new {Company=company,Depot=depot,Product=product});
        async Task<int> AuditCount(Guid key)=>await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company AND dados->'Changes'->>'OperationId'=@Key",new {Company=company,Key=key.ToString()});
        async Task<int> KeyCount(Guid key)=>await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE empresa_id=@Company AND operacao_id=@Key",new {Company=company,Key=key});

        var entry=Input(StockMovementType.Entrada,10m);
        var entryId=await stock.MoveAsync(actor,company,branch,entry,ct);
        Assert.Equal(entryId,await stock.MoveAsync(actor,company,branch,entry with { Quantity=10.000000m },ct));
        Assert.Equal(10m,await Balance()); Assert.Equal(1,await AuditCount(entry.OperationId));
        var recovery=new StockOperationStatusService(transactions);
        Assert.Equal(entryId,(await recovery.StatusAsync(actor,company,branch,"estoque.movimento",entry.OperationId,null,ct))!.ResultId);
        Assert.Null(await recovery.StatusAsync(actor,company,branch,"estoque.movimento",Guid.NewGuid(),null,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>recovery.StatusAsync(readOnly,company,branch,"estoque.movimento",entry.OperationId,null,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>recovery.StatusAsync(actor,foreignCompany,foreignBranch,"estoque.movimento",entry.OperationId,null,ct));
        Assert.Equal(1,await AuditCount(entry.OperationId));Assert.Equal(10m,await Balance());
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>stock.MoveAsync(actor,company,branch,entry with { Quantity=11m },ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>stock.MoveAsync(actor,company,branch,entry with { Type=StockMovementType.Saida },ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.MoveAsync(readOnly,company,branch,entry,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.MoveAsync(actor,foreignCompany,foreignBranch,entry,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.PositionsAsync(actor,foreignCompany,foreignBranch,new(),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.MoveAsync(actor,company,second,entry with { Position=position with { DepositoId=secondDepot } },ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,second,Input(StockMovementType.Entrada,1),ct));
        foreach(var quantity in new[]{0m,-1m,.0000001m,StockMovementService.MaxQuantity+1m})
            await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,quantity),ct));
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Saida,3),ct);
        Assert.Equal(7m,await Balance());
        var insufficient=Input(StockMovementType.Saida,8);
        await Assert.ThrowsAsync<StockInsufficientException>(()=>stock.MoveAsync(actor,company,branch,insufficient,ct));
        Assert.Equal(0,await KeyCount(insufficient.OperationId)); Assert.Equal(0,await AuditCount(insufficient.OperationId));
        Assert.Null(await recovery.StatusAsync(actor,company,branch,"estoque.movimento",insufficient.OperationId,null,ct));
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,1),ct);
        await stock.MoveAsync(actor,company,branch,insufficient,ct); // Falha revertida permite repetir a mesma chave.
        Assert.Equal(0m,await Balance());
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,10),ct);
        // Fixture simula compromissos futuros; não representa implementação de reservas/bloqueio funcional.
        await owner.ExecuteAsync("UPDATE est.saldos_estoque SET saldo_reservado=3,saldo_bloqueado=2 WHERE empresa_id=@Company",new {Company=company});
        await Assert.ThrowsAsync<StockInsufficientException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Saida,6),ct));
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Saida,5),ct);
        Assert.Equal(0m,(await stock.PositionsAsync(readOnly,company,branch,new(),ct)).Rows.Single().Disponivel);
        await owner.ExecuteAsync("UPDATE est.saldos_estoque SET saldo_reservado=0,saldo_bloqueado=0 WHERE empresa_id=@Company",new {Company=company});

        // A segunda requisição espera a chave da primeira; ambas aguardam a posição bloqueada pelo teste.
        var repeated=Input(StockMovementType.Entrada,2);
        await using(var gate=await owner.BeginTransactionAsync(ct))
        {
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company FOR UPDATE",new {Company=company},gate);
            var first=stock.MoveAsync(actor,company,branch,repeated,ct);
            var duplicate=stock.MoveAsync(actor,company,branch,repeated,ct);
            await WaitForBlockedAsync(owner,gate,2);
            await gate.CommitAsync(ct);
            var ids=await Task.WhenAll(first,duplicate);
            Assert.Equal(ids[0],ids[1]);
        }
        Assert.Equal(7m,await Balance()); Assert.Equal(1,await AuditCount(repeated.OperationId));

        async Task<bool> TryDebitAsync(decimal quantity)
        {
            try { await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Saida,quantity),ct); return true; }
            catch(StockInsufficientException) { return false; }
        }
        await using(var gate=await owner.BeginTransactionAsync(ct))
        {
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company FOR UPDATE",new {Company=company},gate);
            var first=TryDebitAsync(5); var competing=TryDebitAsync(5);
            await WaitForBlockedAsync(owner,gate,2);
            await gate.CommitAsync(ct);
            Assert.Single(await Task.WhenAll(first,competing),success=>success);
        }
        Assert.Equal(2m,await Balance());
        // Falha após alterar saldo: nem movimento, chave ou auditoria podem sobreviver.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_reject_movement() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='FORCEFAIL' THEN RAISE EXCEPTION 'Induced test failure' USING ERRCODE='23514'; END IF; RETURN NEW; END; $$;
            CREATE TRIGGER test_reject_movement BEFORE INSERT ON est.movimentos FOR EACH ROW EXECUTE FUNCTION est.test_reject_movement();
            """);
        var rollback=Input(StockMovementType.Entrada,3,"FORCEFAIL");
        await Assert.ThrowsAsync<PostgresException>(()=>stock.MoveAsync(actor,company,branch,rollback,ct));
        Assert.Equal(2m,await Balance()); Assert.Equal(0,await KeyCount(rollback.OperationId)); Assert.Equal(0,await AuditCount(rollback.OperationId));
        await owner.ExecuteAsync("DROP TRIGGER test_reject_movement ON est.movimentos; DROP FUNCTION est.test_reject_movement()");
        await stock.MoveAsync(actor,company,branch,rollback,ct);
        Assert.Equal(5m,await Balance());

        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,1) with { Position=new(controlledDepot,controlled,null,null) },ct));
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,.000001m) with { Position=new(controlledDepot,controlled,lot,address) },ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,1) with { Position=new(depot,product,lot,null) },ct));
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=false WHERE id=@Id",new {Id=product});
        Assert.Equal(entryId,await stock.MoveAsync(actor,company,branch,entry,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,1),ct));
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=true WHERE id=@Id",new {Id=product});
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.movimentar') WHERE usuario_id=@User AND estabelecimento_id=@Branch",new {User=user,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.MoveAsync(actor,company,branch,entry,ct));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'estoque.movimentar') WHERE usuario_id=@User AND estabelecimento_id=@Branch",new {User=user,Branch=branch});

        var big=await catalog.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,"BIG","Limite",unit,false,0),ct);
        await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,StockMovementService.MaxQuantity) with { Position=position with { ProdutoId=big } },ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,.000001m) with { Position=position with { ProdutoId=big } },ct));
        for(var i=0;i<51;i++) await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,.000001m),ct);
        var page1=await stock.MovementsAsync(readOnly,company,branch,new(ProdutoId:product),ct);
        var page2=await stock.MovementsAsync(readOnly,company,branch,new(ProdutoId:product,Page:2),ct);
        Assert.Equal(50,page1.Rows.Count); Assert.True(page1.HasMore); Assert.NotEmpty(page2.Rows);
        Assert.Empty(page1.Rows.Select(r=>r.Id).Intersect(page2.Rows.Select(r=>r.Id)));
        var history=page1.Rows.Concat(page2.Rows).Where(r=>r.Deposito=="D").OrderBy(r=>r.InstanteUtc).ThenBy(r=>r.Id).ToArray();
        decimal running=0;
        foreach(var movement in history){running+=movement.Tipo=="E"?movement.Quantidade:-movement.Quantidade;Assert.Equal(running,movement.SaldoFisico);}
        Assert.Equal(await Balance(),running);
        Assert.Equal(await Balance(),page1.Rows.First(r=>r.Deposito=="D").SaldoFisico);
        Assert.Single((await stock.PositionsAsync(readOnly,company,branch,new(ProdutoId:controlled),ct)).Rows);
        var secondLot=await catalog.SaveAsync(actor,company,branch,CatalogKind.Lote,new(null,"L2","Outro lote",controlled,false,0),ct);
        var secondLotMovement=await stock.MoveAsync(actor,company,branch,Input(StockMovementType.Entrada,7) with {Position=new(controlledDepot,controlled,secondLot,address)},ct);
        var lotHistory=(await stock.MovementsAsync(readOnly,company,branch,new(ProdutoId:controlled),ct)).Rows;
        Assert.Equal(7m,lotHistory.Single(r=>r.Id==secondLotMovement).SaldoFisico);
        Assert.Equal(.000001m,lotHistory.Single(r=>r.Id!=secondLotMovement).SaldoFisico);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.PositionsAsync(actor,company,branch,new(Page:0),ct));
        var discrepancies=await owner.QuerySingleAsync<int>("""
            SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND s.saldo_atual<>(
                SELECT coalesce(sum(CASE WHEN m.tipo='E' THEN m.quantidade ELSE -m.quantidade END),0)
                FROM est.movimentos m WHERE m.empresa_id=s.empresa_id AND m.deposito_id=s.deposito_id
                    AND m.produto_id=s.produto_id AND m.lote_id=s.lote_id AND m.endereco_id=s.endereco_id)
            """,new {Company=company});
        Assert.Equal(0,discrepancies);
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var sql in new[]{"DELETE FROM est.movimentos","UPDATE est.movimentos SET motivo='Alterar'","DELETE FROM infra.operacoes_idempotentes"})
        {
            var denied=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,denied.SqlState);
        }
        var check=await Assert.ThrowsAsync<PostgresException>(()=>owner.ExecuteAsync("UPDATE est.saldos_estoque SET saldo_atual=-1 WHERE empresa_id=@Company",new {Company=company}));
        Assert.Equal(PostgresErrorCodes.CheckViolation,check.SqlState);
        await StockReceiptChecks.VerifyAsync(owner,source,actor,readOnly,company,branch,second,product,depot,controlled,controlledDepot,lot,address);
    }

    internal static async Task WaitForBlockedAsync(NpgsqlConnection owner,NpgsqlTransaction gate,int expected)
    {
        for(var attempt=0;attempt<100;attempt++)
        {
            // Novas conexões podem nascer entre sondagens da mesma transação de teste.
            await owner.ExecuteAsync("SELECT pg_stat_clear_snapshot()",transaction:gate);
            var count=await owner.QuerySingleAsync<int>("""
                SELECT count(*)::int FROM pg_locks l JOIN pg_stat_activity a ON a.pid=l.pid
                WHERE a.datname=current_database() AND a.usename='ofir_app' AND NOT l.granted
                """,transaction:gate);
            if(count>=expected) return;
            await Task.Delay(50);
        }
        throw new InvalidOperationException("As operações concorrentes não chegaram ao bloqueio esperado.");
    }
}

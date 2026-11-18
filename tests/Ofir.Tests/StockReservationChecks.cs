using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class StockReservationChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;var company=Guid.NewGuid();var branch=Guid.NewGuid();var otherBranch=Guid.NewGuid();var user=Guid.NewGuid();var other=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'RESERVE','Empresa reservas');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz reservas','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@OtherBranch,@Company,'F','Filial reservas','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'RESERVE.A','Sintético A','not-used'),(@Other,'RESERVE.B','Sintético B','not-used');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
                (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar','estoque.reservar','estoque.estornar']),
                (@Other,@Company,@Branch,ARRAY['estoque.consultar','estoque.movimentar','estoque.reservar','estoque.estornar']);
            """,new {Company=company,Branch=branch,OtherBranch=otherBranch,User=user,Other=other});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(user);var b=Actor(other);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,tx);var stock=new StockMovementService(source,access,tx);
        var reservations=new StockReservationService(source,access,tx);var reversals=new StockReversalService(source,access,tx);
        var unit=await catalog.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var product=await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"P","Produto reserva",unit,false,0),ct);
        var depot=await catalog.SaveAsync(a,company,branch,CatalogKind.Deposito,new(null,"D","Depósito reserva",null,false,0),ct);
        var position=new StockPosition(depot,product,null,null);
        ReserveStockInput Reserve(decimal q,string reference="Referência sintética")=>new(Guid.NewGuid(),position,q,reference,"Teste reserva");
        ReservationActionInput Action(Guid id,decimal q,string reason="Teste ação")=>new(Guid.NewGuid(),id,q,reason);
        ReverseStockInput Reverse(Guid id,decimal q,string reason="Correção sintética")=>new(Guid.NewGuid(),id,q,reason);
        async Task<StockPositionRow> Balance()=> (await stock.PositionsAsync(a,company,branch,new(ProdutoId:product),ct)).Rows.Single();
        var entry=await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,position,20,"Entrada demonstração"),ct);
        var reserveInput=Reserve(12);var reservation=await reservations.ReserveAsync(a,company,branch,reserveInput,ct);
        Assert.Equal(reservation,await reservations.ReserveAsync(a,company,branch,reserveInput,ct));
        Assert.Equal((20m,12m,8m),((await Balance()).Fisico,(await Balance()).Reservado,(await Balance()).Disponivel));
        var otherReservation=await reservations.ReserveAsync(b,company,branch,Reserve(5,"Referência B"),ct);
        Assert.Single((await reservations.ListAsync(a,company,branch,1,ct)).Rows);
        Assert.Null(await reservations.GetAsync(a,company,branch,otherReservation,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reservations.ConsumeAsync(a,company,branch,Action(otherReservation,1),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reservations.ReleaseAsync(a,company,branch,Action(otherReservation,1),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reservations.ListAsync(a,company,otherBranch,1,ct));
        var consume=Action(reservation,4);var consumption=await reservations.ConsumeAsync(a,company,branch,consume,ct);
        Assert.Equal(consumption,await reservations.ConsumeAsync(a,company,branch,consume,ct));
        var recovery=new StockOperationStatusService(tx);
        var consumptionReceipt=await recovery.StatusAsync(a,company,branch,"estoque.reserva.consumir",consume.OperationId,reservation,ct);
        Assert.NotNull(consumptionReceipt);Assert.Equal(consumption,consumptionReceipt.ResultId);Assert.Equal(reservation,consumptionReceipt.ResourceId);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>recovery.StatusAsync(b,company,branch,"estoque.reserva.consumir",consume.OperationId,reservation,ct));
        var release=Action(reservation,3);await reservations.ReleaseAsync(a,company,branch,release,ct);
        await reservations.ReleaseAsync(a,company,branch,release,ct);
        Assert.Equal(reservation,(await recovery.StatusAsync(a,company,branch,"estoque.reserva.liberar",release.OperationId,reservation,ct))!.ResourceId);
        Assert.Equal((16m,10m,6m),((await Balance()).Fisico,(await Balance()).Reservado,(await Balance()).Disponivel));
        await Assert.ThrowsAsync<StockInsufficientException>(()=>stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Saida,position,7,"Não invadir reservas"),ct));
        var undo=Reverse(consumption,2);var compensation=await reversals.ReverseAsync(a,company,branch,undo,ct);
        Assert.Equal(compensation,await reversals.ReverseAsync(a,company,branch,undo,ct));
        Assert.Equal((18m,12m,6m),((await Balance()).Fisico,(await Balance()).Reservado,(await Balance()).Disponivel));
        Assert.Equal(7m,(await reservations.GetAsync(a,company,branch,reservation,ct))!.Pendente);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reversals.ReverseAsync(a,company,branch,Reverse(consumption,3),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reversals.ReverseAsync(a,company,branch,Reverse(compensation,1),ct));
        await reversals.ReverseAsync(a,company,branch,Reverse(consumption,2),ct);
        await reservations.ReleaseAsync(a,company,branch,Action(reservation,9),ct);
        Assert.Equal((20m,5m),((await Balance()).Fisico,(await Balance()).Reservado));
        await Assert.ThrowsAsync<StockInsufficientException>(()=>reversals.ReverseAsync(a,company,branch,Reverse(entry,16),ct));
        Assert.Equal(0m,(await reversals.DetailsAsync(a,company,branch,entry,1,ct))!.Movement.Estornada);
        await reversals.ReverseAsync(a,company,branch,Reverse(entry,5),ct);
        var debit=await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Saida,position,4,"Saída livre"),ct);

        async Task<bool> TryReverseAsync(Guid id,decimal q)
        {
            try {await reversals.ReverseAsync(a,company,branch,Reverse(id,q),ct);return true;}
            catch(CatalogValidationException){return false;}
        }
        // Mesmo movimento, chaves distintas: só um estorno de 3 cabe na origem de 4.
        await using(var gate=await owner.BeginTransactionAsync(ct))
        {
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company FOR UPDATE",new {Company=company},gate);
            var first=TryReverseAsync(debit,3);var second=TryReverseAsync(debit,3);
            await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);
            await gate.CommitAsync(ct);
            Assert.Single(await Task.WhenAll(first,second),success=>success);
        }
        Assert.Equal(3m,(await reversals.DetailsAsync(a,company,branch,debit,1,ct))!.Movement.Estornada);
        await reversals.ReverseAsync(a,company,branch,Reverse(debit,1),ct);
        var racing=await reservations.ReserveAsync(a,company,branch,Reserve(6,"Concorrência"),ct);
        async Task<bool> TryActionAsync(bool consumeIt)
        {
            try {if(consumeIt) await reservations.ConsumeAsync(a,company,branch,Action(racing,4),ct);else await reservations.ReleaseAsync(a,company,branch,Action(racing,4),ct);return true;}
            catch(CatalogValidationException){return false;}
        }
        await using(var gate=await owner.BeginTransactionAsync(ct))
        {
            await owner.ExecuteAsync("SELECT 1 FROM est.reservas WHERE id=@Id FOR UPDATE",new {Id=racing},gate);
            var first=TryActionAsync(true);var second=TryActionAsync(false);
            var blocked=StockMovementChecks.WaitForBlockedAsync(owner,gate,2);
            var completed=await Task.WhenAny(blocked,first,second);
            if(completed!=blocked){await completed;throw new InvalidOperationException("A ação de reserva terminou antes de aguardar o bloqueio do cenário concorrente.");}
            await blocked;
            await gate.CommitAsync(ct);
            Assert.Single(await Task.WhenAll(first,second),success=>success);
        }
        Assert.Equal(2m,(await reservations.GetAsync(a,company,branch,racing,ct))!.Pendente);
        // Evento falha depois de saldo/consumo/movimento: tudo deve reverter, inclusive chave e auditoria.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_fail_reservation() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='RES.FAIL' THEN RAISE EXCEPTION 'Induced reservation failure' USING ERRCODE='23514'; END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_reservation BEFORE INSERT ON est.reserva_eventos FOR EACH ROW EXECUTE FUNCTION est.test_fail_reservation();
            """);
        var before=await Balance();var failed=Action(racing,1,"RES.FAIL");
        await Assert.ThrowsAsync<PostgresException>(()=>reservations.ConsumeAsync(a,company,branch,failed,ct));
        Assert.Equal(before,await Balance());
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=failed.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_reservation ON est.reserva_eventos;DROP FUNCTION est.test_fail_reservation()");
        var consumedAfterFailure=await reservations.ConsumeAsync(a,company,branch,failed,ct);
        var details=await reversals.DetailsAsync(a,company,branch,consumption,1,ct);
        Assert.Equal(4m,details!.Movement.Estornada);Assert.Equal(2,details.Reversals.Rows.Count);
        Assert.Equal(reservation,details.Movement.ReservaId);
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>reversals.ReverseAsync(a,company,branch,undo with {Quantity=1},ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reservations.ConsumeAsync(b,company,branch,consume,ct)); // Inclusive replay de reserva alheia.
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=false WHERE id=@Id",new {Id=product});
        Assert.Equal(consumedAfterFailure,await reservations.ConsumeAsync(a,company,branch,failed,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reservations.ConsumeAsync(a,company,branch,Action(racing,.5m),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reservations.ReserveAsync(a,company,branch,Reserve(.5m),ct));
        await reservations.ReleaseAsync(a,company,branch,Action(racing,.5m),ct); // Inatividade não prende compromisso.
        await reversals.ReverseAsync(a,company,branch,Reverse(consumedAfterFailure,.5m),ct); // Correção de histórico inativo é permitida.
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=true WHERE id=@Id",new {Id=product});
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.movimentar') WHERE usuario_id=@User",new {User=user});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reservations.ConsumeAsync(a,company,branch,failed,ct)); // Permissão adicional antes de replay.
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.estornar') WHERE usuario_id=@User",new {User=user});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>reversals.ReverseAsync(a,company,branch,undo,ct));
        var mismatch=await owner.QuerySingleAsync<int>("""
            SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND
              (s.saldo_reservado<>(SELECT coalesce(sum(r.quantidade-r.consumida-r.liberada),0) FROM est.reservas r
               WHERE r.empresa_id=s.empresa_id AND r.deposito_id=s.deposito_id AND r.produto_id=s.produto_id AND r.lote_id=s.lote_id AND r.endereco_id=s.endereco_id)
               OR s.saldo_atual<>(SELECT coalesce(sum(CASE WHEN m.tipo='E' THEN m.quantidade ELSE -m.quantidade END),0) FROM est.movimentos m
               WHERE m.empresa_id=s.empresa_id AND m.deposito_id=s.deposito_id AND m.produto_id=s.produto_id AND m.lote_id=s.lote_id AND m.endereco_id=s.endereco_id))
            """,new {Company=company});
        Assert.Equal(0,mismatch);
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var sql in new[]{"DELETE FROM est.reserva_eventos","UPDATE est.reservas SET referencia='Alterada'","UPDATE est.controles_estorno SET quantidade_original=1"})
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql))).SqlState);
    }
}

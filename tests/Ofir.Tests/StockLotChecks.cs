using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class StockLotChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;var company=Guid.NewGuid();var branch=Guid.NewGuid();var dest=Guid.NewGuid();var user=Guid.NewGuid();var other=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'LOTES','Empresa de lotes');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz lotes','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Dest,@Company,'F','Destino lotes','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'LOT.A','Operador sintético','unused'),(@Other,'LOT.B','Recebedor sintético','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
             (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar','estoque.reservar','estoque.estornar','estoque.expedir','estoque.qualidade']),
             (@Other,@Company,@Dest,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.receber','estoque.destinar']);
            """,new {Company=company,Branch=branch,Dest=dest,User=user,Other=other});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(user);var b=Actor(other);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,tx);var quality=new StockLotQualityService(source,access,tx);
        var stock=new StockMovementService(source,access,tx);var reserves=new StockReservationService(source,access,tx);
        var transfers=new StockTransferService(source,access,tx);var reversals=new StockReversalService(source,access,tx);
        var today=await owner.QuerySingleAsync<DateTime>("SELECT ((clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date)::timestamp");
        var unit=await catalog.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var product=await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"P","Produto controlado",unit,true,0),ct);
        var depot=await catalog.SaveAsync(a,company,branch,CatalogKind.Deposito,new(null,"D","Origem",null,false,0),ct);
        var target=await catalog.SaveAsync(b,company,dest,CatalogKind.Deposito,new(null,"D","Destino",null,false,0),ct);
        var partners=new PartnerService(source,access,tx);
        var manufacturer=await partners.SaveAsync(a,company,branch,new(null,"FAB","Fábrica D'Água",null,false,true,0,"J"),ct);
        var metadata=new LotMetadata(DateTime.SpecifyKind(today.AddDays(-10),DateTimeKind.Utc),today.AddDays(30),"FAB-123",null,"Referência sintética",manufacturer);
        var lot=await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"LT-01","Material de teste",product,false,0,metadata),ct);
        async Task<CatalogRow> Read()=>Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Lote,ct),r=>r.Id==lot);
        Assert.Equal(metadata with {Fabricante="FAB — Fábrica D'Água"},(await Read()).Lote);Assert.Equal("L",(await Read()).Qualidade);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SaveAsync(b,company,dest,CatalogKind.Lote,new(lot,"LT-01","Material de teste",product,false,1,metadata with {Validade=today.AddDays(60)}),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"BAD","Datas inválidas",product,false,0,metadata with {Fabricacao=today.AddDays(31)}),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"LONG","Texto longo",product,false,0,metadata with {Observacoes=new string('X',1001)}),ct));
        var position=new StockPosition(depot,product,lot,null);
        async Task<StockPositionRow> Balance()=>Assert.Single((await stock.PositionsAsync(a,company,branch,new(ProdutoId:product),ct)).Rows);
        var entry=await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,position,100,"Entrada sintética"),ct);
        var reservation=await reserves.ReserveAsync(a,company,branch,new(Guid.NewGuid(),position,10,"REQ-LOTE","Reserva sintética"),ct);
        var consumption=new ReservationActionInput(Guid.NewGuid(),reservation,3,"Consumo sintético");
        var consumed=await reserves.ConsumeAsync(a,company,branch,consumption,ct);
        DispatchStockInput Dispatch(decimal q)=>new(Guid.NewGuid(),position,dest,target,null,q,"LOT-TRANSF","Expedição sintética");
        var transit=await transfers.DispatchAsync(a,company,branch,Dispatch(20),ct);
        var block=new LotQualityInput(Guid.NewGuid(),lot,(await Read()).Versao,"B","Decisão sintética de bloqueio");
        var ids=await Task.WhenAll(quality.ChangeAsync(a,company,branch,block,ct),quality.ChangeAsync(a,company,branch,block,ct));
        Assert.Equal(ids[0],ids[1]);
        var balance=await Balance();Assert.Equal((77m,7m,0m,0m),(balance.Fisico,balance.Reservado,balance.Bloqueado,balance.Disponivel));Assert.False(balance.Apto);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Saida,position,1,"Saída impedida"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reserves.ReserveAsync(a,company,branch,new(Guid.NewGuid(),position,1,"REQ","Reserva impedida"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reserves.ConsumeAsync(a,company,branch,consumption with {OperationId=Guid.NewGuid(),Quantity=1},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfers.DispatchAsync(a,company,branch,Dispatch(1),ct));
        // Reenvio confirmado recupera o resultado; restrição atual não inventa outro consumo.
        Assert.Equal(consumed,await reserves.ConsumeAsync(a,company,branch,consumption,ct));
        await reserves.ReleaseAsync(a,company,branch,new(Guid.NewGuid(),reservation,7,"Liberação de compromisso"),ct);
        await transfers.ActAsync(b,company,dest,new(Guid.NewGuid(),transit,TransferAction.Receber,10,"Chegada após bloqueio"),ct);
        var damage=await transfers.ActAsync(b,company,dest,new(Guid.NewGuid(),transit,TransferAction.Avariar,10,"Avaria após bloqueio"),ct);
        var received=Assert.Single((await stock.PositionsAsync(b,company,dest,new(ProdutoId:product),ct)).Rows);
        Assert.Equal((20m,10m,0m),(received.Fisico,received.Bloqueado,received.Disponivel));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfers.ActAsync(b,company,dest,new(Guid.NewGuid(),transit,TransferAction.LiberarAvaria,1,"Não liberar",damage),ct));
        await reversals.ReverseAsync(a,company,branch,new(Guid.NewGuid(),entry,1,"Estorno preservando lote"),ct);
        Assert.Equal(0m,(await Balance()).Disponivel);
        // Edição de identificação/metadados não altera silenciosamente o bloqueio da qualidade.
        var row=await Read();await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(lot,row.Codigo,row.Nome,product,false,row.Versao,metadata),ct);
        Assert.Equal("B",(await Read()).Qualidade);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>quality.ChangeAsync(b,company,dest,block,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>quality.ChangeAsync(a,Guid.NewGuid(),branch,block,ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>quality.ChangeAsync(a,company,branch,block with {Status="L"},ct));
        await Assert.ThrowsAsync<CatalogConflictException>(()=>quality.ChangeAsync(a,company,branch,block with {OperationId=Guid.NewGuid(),Status="L"},ct));
        foreach(var state in new[]{"Q","R","L"}) await quality.ChangeAsync(a,company,branch,new(Guid.NewGuid(),lot,(await Read()).Versao,state,"Transição sintética"),ct);
        Assert.Equal(4,(await quality.HistoryAsync(a,company,branch,lot,1,ct)).Rows.Count);
        Assert.Equal(ids[0],await quality.ChangeAsync(a,company,branch,block,ct));
        row=await Read();await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(lot,row.Codigo,row.Nome,product,false,row.Versao,metadata with {Validade=today.AddDays(-1)}),ct);
        Assert.True((await Read()).Vencido);Assert.False((await Balance()).Apto);Assert.Equal(0m,(await Balance()).Disponivel);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reserves.ReserveAsync(a,company,branch,new(Guid.NewGuid(),position,1,"VENC","Prazo vencido"),ct));
        await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,position,1,"Chegada de material vencido"),ct);
        row=await Read();await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(lot,row.Codigo,row.Nome,product,false,row.Versao,metadata with {Validade=today}),ct);
        Assert.True((await Balance()).Apto); // Válido até o fim do dia de Brasília.
        var pending=await reserves.ReserveAsync(a,company,branch,new(Guid.NewGuid(),position,1,"CORRIDA","Reserva para corrida"),ct);
        var race=new LotQualityInput(Guid.NewGuid(),lot,(await Read()).Versao,"B","Bloqueio concorrente");
        await using(var gate=await owner.BeginTransactionAsync(ct)) {
            await owner.ExecuteAsync("SELECT 1 FROM est.lotes WHERE id=@Lot FOR UPDATE",new {Lot=lot},gate);
            var first=quality.ChangeAsync(a,company,branch,race,ct);await StockMovementChecks.WaitForBlockedAsync(owner,gate,1);
            var second=reserves.ConsumeAsync(a,company,branch,new(Guid.NewGuid(),pending,1,"Consumo concorrente"),ct);
            // A segunda sessão nasceu após a primeira leitura de pg_stat_activity nesta transação.
            await owner.ExecuteAsync("SELECT pg_stat_clear_snapshot()",transaction:gate);
            await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);await first;
            await Assert.ThrowsAsync<CatalogValidationException>(()=>second);
        }
        Assert.Equal(1m,(await Balance()).Reservado);
        // Falha no evento reverte também estado, versão, chave e auditoria da decisão.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_lot_quality_fail() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='LOT.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_lot_quality_fail BEFORE INSERT ON est.lote_qualidade_eventos FOR EACH ROW EXECUTE FUNCTION est.test_lot_quality_fail();
            """);
        var before=await Read();var failed=new LotQualityInput(Guid.NewGuid(),lot,before.Versao,"L","LOT.FAIL");
        await Assert.ThrowsAsync<PostgresException>(()=>quality.ChangeAsync(a,company,branch,failed,ct));Assert.Equal(before,await Read());
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=failed.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_lot_quality_fail ON est.lote_qualidade_eventos;DROP FUNCTION est.test_lot_quality_fail()");
        await quality.ChangeAsync(a,company,branch,failed,ct);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.qualidade') WHERE usuario_id=@User",new {User=user});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>quality.ChangeAsync(a,company,branch,failed,ct));
        await using var app=await source.OpenConnectionAsync(ct);
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync("DELETE FROM est.lote_qualidade_eventos"))).SqlState);
    }
}

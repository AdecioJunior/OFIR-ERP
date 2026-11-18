using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class StockTransferChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;var company=Guid.NewGuid();var origin=Guid.NewGuid();var dest=Guid.NewGuid();var user=Guid.NewGuid();var receiver=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'TRANSF','Empresa logística');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Origin,@Company,'M','Origem','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Dest,@Company,'F','Destino','F',@Origin);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'TRANSF.A','Expedidor sintético','unused'),(@Receiver,'TRANSF.B','Recebedor sintético','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
             (@User,@Company,@Origin,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar','estoque.reservar','estoque.estornar','estoque.expedir','estoque.receber','estoque.destinar']),
             (@Receiver,@Company,@Dest,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar','estoque.receber','estoque.destinar']);
            """,new {Company=company,Origin=origin,Dest=dest,User=user,Receiver=receiver});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(user);var b=Actor(receiver);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,tx);var stock=new StockMovementService(source,access,tx);var transfer=new StockTransferService(source,access,tx);
        var emptyBranch=Guid.NewGuid();var inactiveBranch=Guid.NewGuid();var foreignCompany=Guid.NewGuid();var foreignBranch=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id,ativo) VALUES
            (@Empty,@Company,'SEMDEP','Filial recém-criada','F',@Origin,true),(@Inactive,@Company,'INATIVA','Filial inativa','F',@Origin,false);
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@ForeignCompany,'TRANSF.OTHER','Outra empresa');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@ForeignBranch,@ForeignCompany,'M','Matriz externa','M');
            """,new {Empty=emptyBranch,Inactive=inactiveBranch,Company=company,Origin=origin,ForeignCompany=foreignCompany,ForeignBranch=foreignBranch});
        var beforeDepot=await transfer.DestinationsAsync(a,company,origin,ct);
        Assert.Contains(beforeDepot.Branches,p=>p.Id==emptyBranch && !p.HasActiveDepot && p.Label.Contains("Filial recém-criada"));
        Assert.Contains(beforeDepot.Branches,p=>p.Id==dest && !p.HasActiveDepot);
        Assert.DoesNotContain(beforeDepot.Branches,p=>p.Id==origin || p.Id==inactiveBranch || p.Id==foreignBranch);
        Assert.Empty(beforeDepot.Depots);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.ListAsync(a,company,emptyBranch,CatalogKind.Deposito,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transfer.DestinationsAsync(b,company,dest,ct));
        var unit=await catalog.SaveAsync(a,company,origin,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var product=await catalog.SaveAsync(a,company,origin,CatalogKind.Produto,new(null,"P","Material logístico",unit,false,0),ct);
        var depot=await catalog.SaveAsync(a,company,origin,CatalogKind.Deposito,new(null,"D","Depósito origem",null,false,0),ct);
        var target=await catalog.SaveAsync(b,company,dest,CatalogKind.Deposito,new(null,"D","Depósito destino",null,false,0),ct);
        var afterDepot=await transfer.DestinationsAsync(a,company,origin,ct);
        Assert.Contains(afterDepot.Branches,p=>p.Id==dest && p.HasActiveDepot);
        Assert.Contains(afterDepot.Depots,p=>p.Id==target && p.BranchId==dest);
        await catalog.SetActiveAsync(b,company,dest,CatalogKind.Deposito,target,1,false,ct);
        var inactiveDepot=await transfer.DestinationsAsync(a,company,origin,ct);
        Assert.Contains(inactiveDepot.Branches,p=>p.Id==dest && !p.HasActiveDepot);
        Assert.DoesNotContain(inactiveDepot.Depots,p=>p.Id==target);
        await catalog.SetActiveAsync(b,company,dest,CatalogKind.Deposito,target,2,true,ct);
        var position=new StockPosition(depot,product,null,null);
        await stock.MoveAsync(a,company,origin,new(Guid.NewGuid(),StockMovementType.Entrada,position,200,"Saldo sintético"),ct);
        DispatchStockInput Dispatch(decimal q)=>new(Guid.NewGuid(),position,dest,target,null,q,"LOG-TESTE","Expedição sintética");
        TransferStockInput Command(Guid id,TransferAction action,decimal q,Guid? occurrence=null,string reason="Conferência sintética")
            =>new(Guid.NewGuid(),id,action,q,reason,occurrence,action==TransferAction.Recusar?"Doca de conferência":null,action==TransferAction.Recusar?"TRANSPORTADOR":null);
        async Task<TransferDetail> Detail(Guid id)=>(await transfer.DetailsAsync(a,company,origin,id,1,ct))!;
        async Task<StockPositionRow> Balance(ClaimsPrincipal actor,Guid branch)=>(await stock.PositionsAsync(actor,company,branch,new(ProdutoId:product),ct)).Rows.Single();
        async Task Reconcile()
        {
            var positions=await owner.QuerySingleAsync<decimal>("SELECT sum(saldo_atual) FROM est.saldos_estoque WHERE empresa_id=@Company",new {Company=company});
            var logical=await owner.QuerySingleAsync<decimal>("SELECT coalesce(sum(quantidade+reentregue-recebida-avariada-recusada + recusada-reentregue-retorno_recusa + retorno_recusa+retorno_avaria-retornada),0) FROM est.transferencias WHERE empresa_id=@Company",new {Company=company});
            Assert.Equal(200m,positions+logical);
            var mismatch=await owner.QuerySingleAsync<int>("""
                SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND s.saldo_atual<>
                  (SELECT coalesce(sum(CASE WHEN m.tipo='E' THEN m.quantidade ELSE -m.quantidade END),0) FROM est.movimentos m
                   WHERE m.empresa_id=s.empresa_id AND m.deposito_id=s.deposito_id AND m.produto_id=s.produto_id AND m.lote_id=s.lote_id AND m.endereco_id=s.endereco_id)
                """,new {Company=company});
            Assert.Equal(0,mismatch);
        }
        var dispatch=Dispatch(100);var ids=await Task.WhenAll(transfer.DispatchAsync(a,company,origin,dispatch,ct),transfer.DispatchAsync(a,company,origin,dispatch,ct));
        Assert.Equal(ids[0],ids[1]);var id=ids[0];
        var mismatched=Dispatch(1) with {DestinationBranch=emptyBranch};
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.DispatchAsync(a,company,origin,mismatched,ct));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=mismatched.OperationId}));
        var wrongDepotLink=await Assert.ThrowsAsync<PostgresException>(()=>owner.ExecuteAsync("""
            INSERT INTO est.transferencias(id,empresa_id,origem_id,destino_id,deposito_origem_id,endereco_origem_id,deposito_destino_id,endereco_destino_id,produto_id,lote_id,unidade_id,referencia,quantidade)
            SELECT @NewId,empresa_id,origem_id,@WrongBranch,deposito_origem_id,endereco_origem_id,deposito_destino_id,endereco_destino_id,produto_id,lote_id,unidade_id,'Vínculo inválido',1
            FROM est.transferencias WHERE id=@Original
            """,new {NewId=Guid.NewGuid(),WrongBranch=emptyBranch,Original=id}));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,wrongDepotLink.SqlState);
        Assert.Equal(100m,(await Balance(a,origin)).Fisico);
        Assert.Empty((await stock.PositionsAsync(b,company,dest,new(),ct)).Rows);
        Assert.Equal(100m,(await Detail(id)).Transfer.EmTransito);await Reconcile();
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transfer.DetailsAsync(a,company,dest,id,1,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transfer.ActAsync(a,company,origin,Command(id,TransferAction.Receber,1),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transfer.DispatchAsync(b,company,dest,dispatch with {Origin=new(target,product,null,null),DestinationBranch=origin,DestinationDepot=depot},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.DispatchAsync(a,company,origin,Dispatch(1) with {DestinationDepot=depot},ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>transfer.DispatchAsync(a,company,origin,dispatch with {Quantity=99},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.ActAsync(b,company,dest,Command(id,TransferAction.Receber,101),ct));
        var receipt=Command(id,TransferAction.Receber,70);var received=await transfer.ActAsync(b,company,dest,receipt,ct);
        Assert.Equal(received,await transfer.ActAsync(b,company,dest,receipt,ct));
        Assert.Equal(70m,(await Balance(b,dest)).Disponivel);await Reconcile();
        var damaged=await transfer.ActAsync(b,company,dest,Command(id,TransferAction.Avariar,10),ct);
        var refused=await transfer.ActAsync(b,company,dest,Command(id,TransferAction.Recusar,20),ct);
        Assert.Equal((80m,10m,70m),((await Balance(b,dest)).Fisico,(await Balance(b,dest)).Bloqueado,(await Balance(b,dest)).Disponivel));
        var d=(await Detail(id)).Transfer;
        Assert.Equal((0m,20m,10m,false),(d.EmTransito,d.RecusaPendente,d.Bloqueada,d.Concluida));await Reconcile();
        await Assert.ThrowsAsync<StockInsufficientException>(()=>stock.MoveAsync(b,company,dest,new(Guid.NewGuid(),StockMovementType.Saida,new(target,product,null,null),71,"Invadir avaria"),ct));
        var reversal=new StockReversalService(source,access,tx);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>reversal.ReverseAsync(a,company,origin,new(Guid.NewGuid(),id,1,"Estorno isolado proibido"),ct));
        await transfer.ActAsync(b,company,dest,Command(id,TransferAction.Reentregar,5,refused),ct);await Reconcile();
        await transfer.ActAsync(b,company,dest,Command(id,TransferAction.Receber,5),ct);
        var returnRefusal=Command(id,TransferAction.RetornarRecusa,15,refused);
        await transfer.ActAsync(b,company,dest,returnRefusal,ct);
        await transfer.ActAsync(b,company,dest,Command(id,TransferAction.RetornarAvaria,4,damaged),ct);
        await transfer.ActAsync(b,company,dest,Command(id,TransferAction.LiberarAvaria,6,damaged),ct);
        Assert.Equal(100m,(await Balance(a,origin)).Fisico); // Expedir retorno não cria entrada na origem.
        Assert.Equal(19m,(await Detail(id)).Transfer.RetornoEmTransito);await Reconcile();
        var arrival=await transfer.ActAsync(a,company,origin,Command(id,TransferAction.ReceberRetorno,19),ct);
        Assert.Equal((119m,19m,100m),((await Balance(a,origin)).Fisico,(await Balance(a,origin)).Bloqueado,(await Balance(a,origin)).Disponivel));
        Assert.False((await Detail(id)).Transfer.Concluida);
        await transfer.ActAsync(a,company,origin,Command(id,TransferAction.LiberarRetorno,19,arrival),ct);
        Assert.True((await Detail(id)).Transfer.Concluida);await Reconcile();
        Assert.Equal(81m,(await Balance(b,dest)).Fisico);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.ActAsync(b,company,dest,Command(id,TransferAction.Reentregar,1,refused),ct));
        // Duas confirmações distintas competem por seis unidades pendentes; somente uma de quatro cabe.
        var race=await transfer.DispatchAsync(a,company,origin,Dispatch(6),ct);
        async Task<bool> ReceiveRace() {try{await transfer.ActAsync(b,company,dest,Command(race,TransferAction.Receber,4),ct);return true;}catch(CatalogValidationException){return false;}}
        await using(var gate=await owner.BeginTransactionAsync(ct)) {
            await owner.ExecuteAsync("SELECT 1 FROM est.transferencias WHERE id=@Id FOR UPDATE",new {Id=race},gate);
            var first=ReceiveRace();var second=ReceiveRace();await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);
            Assert.Single(await Task.WhenAll(first,second),success=>success);
        }
        Assert.Equal(2m,(await Detail(race)).Transfer.EmTransito);await Reconcile();
        // Falha após movimento/saldo: rollback inclui evento, acumulados, chave e auditoria; mesma chave pode repetir.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_fail_transfer() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.motivo='LOG.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514'; END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_transfer BEFORE INSERT ON est.transferencia_eventos FOR EACH ROW EXECUTE FUNCTION est.test_fail_transfer();
            """);
        var fail=Command(race,TransferAction.Avariar,2,reason:"LOG.FAIL");var before=await Balance(b,dest);
        await Assert.ThrowsAsync<PostgresException>(()=>transfer.ActAsync(b,company,dest,fail,ct));
        Assert.Equal(before,await Balance(b,dest));Assert.Equal(2m,(await Detail(race)).Transfer.EmTransito);
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=fail.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_transfer ON est.transferencia_eventos;DROP FUNCTION est.test_fail_transfer()");
        await transfer.ActAsync(b,company,dest,fail,ct);await Reconcile();
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=false WHERE id=@Id",new {Id=product});
        Assert.Equal(id,await transfer.DispatchAsync(a,company,origin,dispatch,ct)); // Replay confirmado após inativação.
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.DispatchAsync(a,company,origin,Dispatch(1),ct));
        await owner.ExecuteAsync("UPDATE est.produtos SET ativo=true WHERE id=@Id",new {Id=product});
        await VerifyControlledAddressesAsync(owner,catalog,stock,transfer,a,b,company,origin,dest,unit,ct);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.receber') WHERE usuario_id=@Id",new {Id=receiver});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transfer.ActAsync(b,company,dest,receipt,ct));
        Assert.Single((await transfer.ListAsync(a,company,origin,1,ct)).Rows,t=>t.Id==id);
        Assert.DoesNotContain((await Detail(id)).Events.Rows,e=>e.Id==Guid.Empty);
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var sql in new[]{"DELETE FROM est.transferencia_eventos","UPDATE est.transferencias SET origem_id=destino_id","UPDATE est.transferencia_ocorrencias SET localizacao='alterada'"})
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql))).SqlState);
    }

    private static async Task VerifyControlledAddressesAsync(NpgsqlConnection owner,StockCatalogService catalog,StockMovementService stock,StockTransferService transfer,ClaimsPrincipal sender,ClaimsPrincipal receiver,Guid company,Guid origin,Guid dest,Guid unit,CancellationToken ct)
    {
        var product=await catalog.SaveAsync(sender,company,origin,CatalogKind.Produto,new(null,"PC","Produto com lote",unit,true,0),ct);
        var lot=await catalog.SaveAsync(sender,company,origin,CatalogKind.Lote,new(null,"LC","Lote para endereçamento",product,false,0),ct);
        var source=await catalog.SaveAsync(sender,company,origin,CatalogKind.Deposito,new(null,"DO.C","Origem endereçada",null,true,0),ct);
        var target=await catalog.SaveAsync(receiver,company,dest,CatalogKind.Deposito,new(null,"DD.C","Destino endereçado",null,true,0),ct);
        var from=await catalog.SaveAsync(sender,company,origin,CatalogKind.Endereco,new(null,"A1","Posição origem",source,false,0),ct);
        var to=await catalog.SaveAsync(receiver,company,dest,CatalogKind.Endereco,new(null,"B1","Posição destino",target,false,0),ct);
        var position=new StockPosition(source,product,lot,from);
        await stock.MoveAsync(sender,company,origin,new(Guid.NewGuid(),StockMovementType.Entrada,position,10,"Saldo sintético endereçado"),ct);
        var command=new DispatchStockInput(Guid.NewGuid(),position with {EnderecoId=null},dest,target,null,4,"LOG-END","Transferência endereçada sintética");
        var missingOrigin=await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.DispatchAsync(sender,company,origin,command,ct));
        Assert.Contains("Origem da transferência: selecione o endereço",missingOrigin.Message);
        command=command with {Origin=position};
        var missingLot=await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.DispatchAsync(sender,company,origin,command with {Origin=position with {LoteId=null}},ct));
        Assert.Contains("Origem da transferência: selecione o lote",missingLot.Message);
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=command.OperationId}));
        Assert.Equal(10m,Assert.Single((await stock.PositionsAsync(sender,company,origin,new(ProdutoId:product),ct)).Rows).Fisico);
        var id=await transfer.DispatchAsync(sender,company,origin,command,ct);
        Assert.Equal(id,await transfer.DispatchAsync(sender,company,origin,command,ct));
        Assert.Null((await transfer.DetailsAsync(sender,company,origin,id,1,ct))!.Transfer.EnderecoDestinoId);
        var receipt=new TransferStockInput(Guid.NewGuid(),id,TransferAction.Receber,2,"Recebimento endereçado sintético",ReceivingDepot:target);
        var missing=await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.ActAsync(receiver,company,dest,receipt,ct));
        Assert.Contains("Recebimento efetivo: selecione o endereço",missing.Message);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.ActAsync(receiver,company,dest,receipt with {ReceivingDepot=source,ReceivingAddress=from},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>transfer.ActAsync(receiver,company,dest,receipt with {ReceivingAddress=from},ct));
        receipt=receipt with {ReceivingAddress=to};
        var eventId=await transfer.ActAsync(receiver,company,dest,receipt,ct);
        Assert.Equal(eventId,await transfer.ActAsync(receiver,company,dest,receipt,ct));
        var alternate=await catalog.SaveAsync(receiver,company,dest,CatalogKind.Deposito,new(null,"DD.ALT","Recebimento alternativo",null,true,0),ct);
        var altAddress=await catalog.SaveAsync(receiver,company,dest,CatalogKind.Endereco,new(null,"C1","Posição alternativa",alternate,false,0),ct);
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>transfer.ActAsync(receiver,company,dest,receipt with {ReceivingDepot=alternate,ReceivingAddress=altAddress},ct));
        var damage=await transfer.ActAsync(receiver,company,dest,receipt with {OperationId=Guid.NewGuid(),Action=TransferAction.Avariar,ReceivingDepot=alternate,ReceivingAddress=altAddress},ct);
        var occurrence=Assert.Single((await transfer.DetailsAsync(receiver,company,dest,id,1,ct))!.Occurrences);
        Assert.Equal((alternate,altAddress),(occurrence.DepositoId,occurrence.EnderecoId));
        await transfer.ActAsync(receiver,company,dest,new(Guid.NewGuid(),id,TransferAction.LiberarAvaria,1,"Liberação no local efetivo",damage),ct);
        await transfer.ActAsync(receiver,company,dest,new(Guid.NewGuid(),id,TransferAction.RetornarAvaria,1,"Retorno do local efetivo",damage),ct);
        var alt=Assert.Single((await stock.PositionsAsync(receiver,company,dest,new(ProdutoId:product,DepositoId:alternate),ct)).Rows);
        Assert.Equal((1m,0m,altAddress),(alt.Fisico,alt.Bloqueado,alt.EnderecoId));
        var detail=await transfer.DetailsAsync(receiver,company,dest,id,1,ct);
        Assert.Equal(target,detail!.Transfer.DepositoDestinoId);
        Assert.Contains(detail.Events.Rows,e=>e.Id==damage && e.Deposito!.Contains("DD.ALT"));
        Assert.Equal(6m,Assert.Single((await stock.PositionsAsync(sender,company,origin,new(ProdutoId:product),ct)).Rows).Fisico);
        var received=Assert.Single((await stock.PositionsAsync(receiver,company,dest,new(ProdutoId:product,DepositoId:target),ct)).Rows);
        Assert.Equal((2m,to),(received.Fisico,received.EnderecoId));
        Assert.Contains((await transfer.DestinationsAsync(sender,company,origin,ct)).Depots,p=>p.Id==target && p.Controlado);
    }
}

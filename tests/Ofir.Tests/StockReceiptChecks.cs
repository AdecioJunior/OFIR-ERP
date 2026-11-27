using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;
internal static class StockReceiptChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ClaimsPrincipal actor,ClaimsPrincipal reader,Guid company,Guid branch,Guid otherBranch,Guid product,Guid depot,Guid controlled,Guid controlledDepot,Guid lot,Guid address)
    {
        var ct=CancellationToken.None;var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var receipts=new StockReceiptService(source,access,tx);var partners=new PartnerService(source,access,tx);var catalog=new StockCatalogService(source,access,tx);
        var supplier=await partners.SaveAsync(actor,company,branch,new(null,"REC.F","Fornecedor de recebimento",null,true,false,0,"J"),ct);
        var unit=await owner.QuerySingleAsync<Guid>("SELECT unidade_id FROM est.produtos WHERE id=@Product",new {Product=product});
        var lines=new List<ReceiptItemInput>{new(product,1),new(controlled,2,controlledDepot,lot,address)};
        for(var i=2;i<10;i++){var p=await catalog.SaveAsync(actor,company,branch,CatalogKind.Produto,new(null,$"REC.{i}",$"Material recebido {i}",unit,false,0),ct);lines.Add(new(p,i+1));}
        var input=new ReceiptInput(Guid.NewGuid(),depot,supplier,"NF recebimento com dez materiais","Recebimento sintético completo",lines);
        async Task<int> ReceiptCount()=>await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.recebimentos WHERE empresa_id=@Company",new {Company=company});
        async Task<string> Snapshot()=>await owner.QuerySingleAsync<string>("SELECT coalesce(jsonb_agg(to_jsonb(s) ORDER BY deposito_id,produto_id,lote_id,endereco_id),'[]')::text FROM est.saldos_estoque s WHERE empresa_id=@Company",new {Company=company});
        var before=await Snapshot();await receipts.ReviewAsync(actor,company,branch,input,ct);Assert.Equal(before,await Snapshot());Assert.Equal(0,await ReceiptCount());
        await Assert.ThrowsAsync<AccessDeniedException>(()=>receipts.ReceiveAsync(reader,company,branch,input,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>receipts.ReceiveAsync(actor,company,otherBranch,input,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {Items=lines.Select((l,i)=>i==9?l with {Quantity=0}:l).ToArray()},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {Items=[]},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {Items=Enumerable.Repeat(lines[0],101).ToArray()},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {Items=[lines[1] with {EnderecoId=null}]},ct));
        Assert.Equal(before,await Snapshot());Assert.Equal(0,await ReceiptCount());
        var confirmed=await Task.WhenAll(receipts.ReceiveAsync(actor,company,branch,input,ct),receipts.ReceiveAsync(actor,company,branch,input,ct));Assert.Equal(confirmed[0],confirmed[1]);
        var id=confirmed[0];var detail=(await receipts.DetailsAsync(reader,company,branch,id,ct))!;
        var recovery=new StockOperationStatusService(tx);
        Assert.Equal(id,(await recovery.StatusAsync(actor,company,branch,"estoque.recebimento",input.OperationId,null,ct))!.ResultId);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>recovery.StatusAsync(reader,company,branch,"estoque.recebimento",input.OperationId,null,ct));
        Assert.Equal(10,detail.Items.Count);Assert.Equal(Enumerable.Range(1,10),detail.Items.Select(i=>i.Sequencia));Assert.Equal(10,detail.Receipt.Itens);
        Assert.Equal(10,detail.Items.Select(i=>i.MovimentoId).Distinct().Count());Assert.Equal(1,await ReceiptCount());
        Assert.Equal(10,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.recebimento_itens i JOIN est.entrada_origens o ON o.empresa_id=i.empresa_id AND o.movimento_id=i.movimento_id WHERE i.empresa_id=@Company AND i.recebimento_id=@Id AND o.fornecedor_id=@Supplier",new {Company=company,Id=id,Supplier=supplier}));
        Assert.Null(await receipts.DetailsAsync(actor,company,otherBranch,id,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>receipts.ReceiveAsync(reader,company,branch,input,ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {Items=lines.Select((l,i)=>i==0?l with {Quantity=2}:l).ToArray()},ct));
        await owner.ExecuteAsync("UPDATE infra.parceiros SET ativo=false WHERE id=@Id",new {Id=supplier});
        Assert.Equal(id,await receipts.ReceiveAsync(actor,company,branch,input,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.ReceiveAsync(actor,company,branch,input with {OperationId=Guid.NewGuid()},ct));
        await owner.ExecuteAsync("UPDATE infra.parceiros SET ativo=true WHERE id=@Id",new {Id=supplier});
        before=await Snapshot();var failure=input with {OperationId=Guid.NewGuid()};
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_fail_receipt() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.sequencia=10 THEN RAISE EXCEPTION 'Falha sintética no recebimento' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_receipt AFTER INSERT ON est.recebimento_itens FOR EACH ROW EXECUTE FUNCTION est.test_fail_receipt();
            """);
        await Assert.ThrowsAsync<PostgresException>(()=>receipts.ReceiveAsync(actor,company,branch,failure,ct));Assert.Equal(before,await Snapshot());Assert.Equal(1,await ReceiptCount());
        Assert.Null(await recovery.StatusAsync(actor,company,branch,"estoque.recebimento",failure.OperationId,null,ct));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE empresa_id=@Company AND operacao_id=@Key",new {Company=company,Key=failure.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_receipt ON est.recebimento_itens;DROP FUNCTION est.test_fail_receipt()");
        await receipts.ReceiveAsync(actor,company,branch,failure,ct);Assert.Equal(2,await ReceiptCount());
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'estoque.estornar') WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND usuario_id=@Actor",new {Company=company,Branch=branch,Actor=AccessService.ActorId(actor)});
        var reversals=new StockReversalService(source,access,tx);var first=detail.Items[0];
        Assert.Equal(id,(await reversals.DetailsAsync(reader,company,branch,first.MovimentoId,1,ct))!.RecebimentoId);
        await reversals.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),first.MovimentoId,1,"Correção de item do recebimento"),ct);
        Assert.Equal(1m,(await receipts.DetailsAsync(reader,company,branch,id,ct))!.Items[0].Estornada);
        var history=(await receipts.DetailsAsync(reader,company,branch,id,ct))!.Activity;
        Assert.Equal(2,history.Rows.Count);Assert.Single(history.Rows,x=>x.Kind=="Confirmacao");
        var reversal=Assert.Single(history.Rows,x=>x.Kind=="Estorno");Assert.Equal(1,reversal.Item);Assert.Equal(1m,reversal.Quantity);Assert.NotNull(reversal.MovementId);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>receipts.DetailsAsync(reader,company,branch,id,ct,0));
        var pagedMovement=detail.Items[1].MovimentoId;
        for(var n=0;n<12;n++)await reversals.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),pagedMovement,0.01m,"Parcela sintética para paginação do histórico"),ct);
        var page1=(await receipts.DetailsAsync(reader,company,branch,id,ct))!.Activity;
        var page2=(await receipts.DetailsAsync(reader,company,branch,id,ct,2))!.Activity;
        Assert.Equal(10,page1.Rows.Count);Assert.True(page1.HasMore);Assert.Equal(4,page2.Rows.Count);Assert.False(page2.HasMore);
        Assert.Equal(14,page1.Rows.Concat(page2.Rows).Select(x=>x.Id).Distinct().Count());
        Assert.Equal(2,(await receipts.ListAsync(reader,company,branch,1,ct)).Rows.Count);
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var table in new[]{"est.recebimentos","est.recebimento_itens"}){var ex=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync($"DELETE FROM {table}"));Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,ex.SqlState);}
    }
}

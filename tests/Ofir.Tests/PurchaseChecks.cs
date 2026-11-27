using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Compras;
using Ofir.Estoque;
using Ofir.Infrastructure;
namespace Ofir.Tests;
internal static class PurchaseChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ClaimsPrincipal actor,ClaimsPrincipal limited,Guid company,Guid branch,Guid other,Guid product,Guid lot,Guid depot,Guid address)
    {
        var ct=CancellationToken.None;var user=AccessService.ActorId(actor);var access=new AccessService(source);var tx=new ApplicationTransaction(source);var receipts=new StockReceiptService(source,access,tx);var orders=new PurchaseOrderService(source,access,tx,receipts);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['compras.consultar','compras.gerir','compras.receber','compras.aprovar'])) WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=user,Company=company,Branch=branch});
        var supplier=await new PartnerService(source,access,tx).SaveAsync(actor,company,branch,new(null,"BUY.SUP","Fornecedor sintético de compra",null,true,false,0,"J"),ct);
        PurchaseInput Command(decimal quantity,string reference="COMPRA.TEST")=>new(Guid.NewGuid(),null,0,reference,supplier,new(2026,12,1),[new(null,product,quantity,2.123456m)]);
        var create=Command(1000);var id=await orders.SaveAsync(actor,company,branch,create,ct);Assert.Equal(id,await orders.SaveAsync(actor,company,branch,create with{Itens=[new(null,product,1000.000000m,2.123456m)]},ct));
        async Task<PurchaseDetail> Detail(Guid? selected=null)=>await orders.DetailsAsync(actor,company,branch,selected??id,ct);
        var detail=await Detail();var line=Assert.Single(detail.Itens);Assert.Equal(1000,line.Pendente);Assert.Equal(2123.46m,detail.Total);Assert.Equal("Rascunho",detail.Situacao);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DetailsAsync(limited,company,branch,id,ct));await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DetailsAsync(actor,company,other,id,ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>orders.SaveAsync(actor,company,branch,create with{Referencia="CHANGED"},ct));
        async Task Approve(Guid selected){var d=await Detail(selected);await orders.SubmitPurchaseAsync(actor,company,branch,selected,d.Pedido.Versao,Guid.NewGuid(),ct);d=await Detail(selected);await orders.DecidePurchaseAsync(actor,company,branch,selected,d.Pedido.Versao,Guid.NewGuid(),true,null,ct);}
        await Approve(id);
        PurchaseReceive Receive(Guid order,Guid item,decimal quantity,Guid? key=null)=>new(order,new(key??Guid.NewGuid(),depot,supplier,"DOC.TEST","Recebimento sintético de compra",[new(product,quantity,depot,lot,address)]),[item]);
        async Task<(decimal,int,int,int)> State()=>await owner.QuerySingleAsync<(decimal,int,int,int)>("SELECT (SELECT coalesce(sum(saldo_atual),0) FROM est.saldos_estoque WHERE empresa_id=@Company),(SELECT count(*)::int FROM est.recebimentos WHERE empresa_id=@Company),(SELECT count(*)::int FROM compras.pedido_recebimentos WHERE empresa_id=@Company),(SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE empresa_id=@Company)",new{Company=company});
        var first=Receive(id,line.Id,600);var before=await State();await orders.ReviewReceiptAsync(actor,company,branch,first,ct);Assert.Equal(before,await State());
        await owner.ExecuteAsync("CREATE FUNCTION compras.test_fail_link() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'synthetic rollback' USING ERRCODE='23514';END;$$;CREATE TRIGGER test_fail_link BEFORE INSERT ON compras.pedido_recebimentos FOR EACH ROW EXECUTE FUNCTION compras.test_fail_link()");
        await Assert.ThrowsAsync<PostgresException>(()=>orders.ReceiveAsync(actor,company,branch,first,ct));Assert.Equal(before,await State());Assert.Null(await orders.ReceiptStatusAsync(actor,company,branch,first.Estoque.OperationId,id,ct));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_link ON compras.pedido_recebimentos;DROP FUNCTION compras.test_fail_link()");
        var ids=await Task.WhenAll(orders.ReceiveAsync(actor,company,branch,first,ct),orders.ReceiveAsync(actor,company,branch,first,ct));Assert.Equal(ids[0],ids[1]);var receipt=ids[0];
        detail=await Detail();line=Assert.Single(detail.Itens);Assert.Equal(600,line.Recebida);Assert.Equal(400,line.Pendente);Assert.Equal("Parcialmente recebido",detail.Situacao);Assert.Equal(id,await orders.ReceiptOriginAsync(actor,company,branch,receipt,ct));Assert.Equal(receipt,(await orders.ReceiptStatusAsync(actor,company,branch,first.Estoque.OperationId,id,ct))!.ResourceId);
        var excessive=Receive(id,line.Id,401);before=await State();var excessError=await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ReceiveAsync(actor,company,branch,excessive,ct));Assert.Contains("Excesso",excessError.Message);Assert.Equal(before,await State());
        var split=excessive with{Estoque=excessive.Estoque with{Items=[new(product,250,depot,lot,address),new(product,151,depot,lot,address)]},ItensPedido=[line.Id,line.Id]};await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ReceiveAsync(actor,company,branch,split,ct));Assert.Equal(before,await State());
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ReceiveAsync(actor,company,branch,first with{Estoque=first.Estoque with{OperationId=Guid.NewGuid(),FornecedorId=null}},ct));
        var edit=new PurchaseInput(Guid.NewGuid(),id,detail.Pedido.Versao,"COMPRA.AJUSTADA",supplier,new(2026,12,2),[new(line.Id,product,1200,3)]);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.SaveAsync(actor,company,branch,edit,ct));
        detail=await Detail();Assert.Equal(400,detail.Itens[0].Pendente);Assert.Equal(2.123456m,await owner.QuerySingleAsync<decimal>("SELECT preco_unitario FROM compras.recebimento_itens WHERE recebimento_id=@Id",new{Id=receipt}));
        await orders.ReceiveAsync(actor,company,branch,Receive(id,line.Id,400),ct);Assert.Equal("Recebido",(await Detail()).Situacao);
        var movement=(await receipts.DetailsAsync(actor,company,branch,receipt,ct))!.Items[0].MovimentoId;
        await new StockReversalService(source,access,tx).ReverseAsync(actor,company,branch,new(Guid.NewGuid(),movement,100,"Devolução sintética"),ct);
        detail=await Detail();Assert.Equal(100,detail.Itens[0].Pendente);Assert.Equal("Parcialmente recebido",detail.Situacao);
        var cancel=Guid.NewGuid();await orders.CancelAsync(actor,company,branch,id,detail.Pedido.Versao,cancel,"Fornecedor não entregará a sobra",ct);detail=await Detail();Assert.Equal("Cancelado",detail.Situacao);Assert.Equal(100,detail.Itens[0].Cancelada);Assert.Equal(0,detail.Itens[0].Pendente);
        await new StockReversalService(source,access,tx).ReverseAsync(actor,company,branch,new(Guid.NewGuid(),movement,100,"Nova devolução após cancelamento"),ct);Assert.Equal(200,(await Detail()).Itens[0].Cancelada);Assert.Equal(0,(await Detail()).Itens[0].Pendente);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ReceiveAsync(actor,company,branch,Receive(id,line.Id,1),ct));Assert.NotNull(await orders.ReceiptStatusAsync(actor,company,branch,first.Estoque.OperationId,id,ct));
        var raceId=await orders.SaveAsync(actor,company,branch,Command(10,"COMPRA.RACE"),ct);await Approve(raceId);var raceLine=(await Detail(raceId)).Itens[0];
        async Task<bool> RaceReceive(){try{await orders.ReceiveAsync(actor,company,branch,Receive(raceId,raceLine.Id,6),ct);return true;}catch(CatalogValidationException){return false;}}
        Assert.Single(await Task.WhenAll(RaceReceive(),RaceReceive()),x=>x);Assert.Equal(6,(await Detail(raceId)).Itens[0].Recebida);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'compras.receber') WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=user,Company=company,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ReceiveAsync(actor,company,branch,first,ct));await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ReceiptStatusAsync(actor,company,branch,first.Estoque.OperationId,id,ct));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'compras.receber') WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=user,Company=company,Branch=branch});
        await using var app=await source.OpenConnectionAsync(ct);foreach(var table in new[]{"compras.pedido_historico","compras.pedido_recebimentos","compras.recebimento_itens","compras.operacao_resultados"})Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync($"DELETE FROM {table}"))).SqlState);
        await PurchaseRequisitionChecks.VerifyAsync(owner,source,orders,actor,limited,company,branch,other,product,supplier);
    }
}
public sealed class PurchaseRuleTests
{
    [Fact]public void CommercialValuesRoundToCentsAndRejectOverflow(){Assert.Equal(1.01m,PurchaseRules.Total(1,1.005m));Assert.Throws<CatalogValidationException>(()=>PurchaseRules.Total(99999999999999m,999999999));Assert.Throws<CatalogValidationException>(()=>PurchaseRules.Quantity(0.0000001m));Assert.Throws<CatalogValidationException>(()=>PurchaseRules.Price(-1));}
}

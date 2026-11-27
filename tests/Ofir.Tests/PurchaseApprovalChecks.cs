using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Compras;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class PurchaseApprovalChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,PurchaseOrderService orders,ClaimsPrincipal manager,ClaimsPrincipal approver,ClaimsPrincipal reader,Guid company,Guid branch,Guid other,Guid product,Guid supplier,Guid depot,Guid legacy)
    {
        var ct=CancellationToken.None;
        PurchaseInput New(string reference)=>new(Guid.NewGuid(),null,0,reference,supplier,new(2100,1,1),[new(null,product,10,2.123456m)]);
        Task<PurchaseDetail> Detail(Guid id,int page=1)=>orders.DetailsAsync(manager,company,branch,id,ct,historyPage:page);
        PurchaseReceive Receipt(PurchaseDetail d,decimal quantity)=>new(d.Pedido.Id,new(Guid.NewGuid(),depot,supplier,null,"Recebimento sintético após aprovação",[new(product,quantity,depot,null,null)]),[d.Itens[0].Id]);
        async Task<Guid> Pending(string reference){var id=await orders.SaveAsync(manager,company,branch,New(reference),ct);var d=await Detail(id);await orders.SubmitPurchaseAsync(manager,company,branch,id,d.Pedido.Versao,Guid.NewGuid(),ct);return id;}
        var old=await Detail(legacy);Assert.Equal("L",old.Pedido.Aprovacao);Assert.Null(old.Aprovacao);Assert.True(old.Pedido.PodeReceber);
        await orders.ReceiveAsync(manager,company,branch,Receipt(old,1),ct);old=await Detail(legacy);
        await orders.SaveAsync(manager,company,branch,new(Guid.NewGuid(),legacy,old.Pedido.Versao,"ANTERIOR.PRESERVADO",supplier,new(2100,1,2),old.Itens.Select(x=>new PurchaseItemInput(x.Id,x.ProdutoId,12,3)).ToArray()),ct);Assert.Equal("L",(await Detail(legacy)).Pedido.Aprovacao);
        var input=New("APROVACAO.TEST");var id=await orders.SaveAsync(manager,company,branch,input,ct);var detail=await Detail(id);Assert.Equal("R",detail.Pedido.Aprovacao);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ReceiveAsync(manager,company,branch,Receipt(detail,1),ct));
        await orders.SubmitPurchaseAsync(manager,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),ct);detail=await Detail(id);Assert.Equal("P",detail.Pedido.Aprovacao);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DecidePurchaseAsync(manager,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),true,null,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DecidePurchaseAsync(reader,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),true,null,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DecidePurchaseAsync(approver,company,other,id,detail.Pedido.Versao,Guid.NewGuid(),true,null,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.DecidePurchaseAsync(approver,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),false,"",ct));
        await orders.DecidePurchaseAsync(approver,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),false,"Preço deve ser revisto",ct);detail=await Detail(id);Assert.Equal("N",detail.Pedido.Aprovacao);
        await orders.SaveAsync(manager,company,branch,input with{OperationId=Guid.NewGuid(),Id=id,Versao=detail.Pedido.Versao},ct);detail=await Detail(id);Assert.Equal("R",detail.Pedido.Aprovacao);
        await orders.SubmitPurchaseAsync(manager,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),ct);detail=await Detail(id);
        var key=Guid.NewGuid();var version=detail.Pedido.Versao;
        async Task<string> State()=>await owner.QuerySingleAsync<string>("SELECT json_build_array((SELECT count(*) FROM compras.pedido_aprovacoes),(SELECT count(*) FROM compras.pedido_eventos),(SELECT count(*) FROM compras.pedidos),(SELECT count(*) FROM infra.operacoes_idempotentes),(SELECT count(*) FROM infra.auditoria))::text");
        var before=await State();await owner.ExecuteAsync("CREATE FUNCTION compras.test_approval_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.evento='Pedido aprovado' THEN RAISE EXCEPTION 'synthetic rollback' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;CREATE TRIGGER test_approval_fail BEFORE INSERT ON compras.pedido_eventos FOR EACH ROW EXECUTE FUNCTION compras.test_approval_fail()");
        try{await Assert.ThrowsAsync<PostgresException>(()=>orders.DecidePurchaseAsync(approver,company,branch,id,version,key,true,null,ct));Assert.Equal(before,await State());Assert.Equal("P",(await Detail(id)).Pedido.Aprovacao);Assert.Null(await orders.OrderStatusAsync(approver,company,branch,"compras.pedido.aprovar",key,id,ct));}
        finally{await owner.ExecuteAsync("DROP TRIGGER test_approval_fail ON compras.pedido_eventos;DROP FUNCTION compras.test_approval_fail()");}
        var same=await Task.WhenAll(orders.DecidePurchaseAsync(approver,company,branch,id,version,key,true,null,ct),orders.DecidePurchaseAsync(approver,company,branch,id,version,key,true,null,ct));Assert.Equal(same[0],same[1]);detail=await Detail(id);Assert.Equal("A",detail.Pedido.Aprovacao);
        var approval=detail.Aprovacao!;Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(approval.Documento))),approval.Assinatura);Assert.Equal(AccessService.ActorId(approver),approval.UsuarioId);
        Assert.Equal(id,(await orders.OrderStatusAsync(approver,company,branch,"compras.pedido.aprovar",key,id,ct))!.ResourceId);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.SaveAsync(manager,company,branch,input with{OperationId=Guid.NewGuid(),Id=id,Versao=detail.Pedido.Versao},ct));
        Assert.Equal(id,await orders.SaveAsync(manager,company,branch,input,ct)); // Replay da criação não altera o aprovado.
        await owner.ExecuteAsync("UPDATE infra.parceiros SET nome='Fornecedor renomeado' WHERE id=@Supplier;UPDATE est.produtos SET nome='Material renomeado' WHERE id=@Product;UPDATE est.unidades SET codigo='NOVA' WHERE id=(SELECT unidade_id FROM est.produtos WHERE id=@Product)",new{Supplier=supplier,Product=product});
        var frozen=await Detail(id);Assert.Contains("Fornecedor original",frozen.Pedido.Fornecedor);Assert.Contains("Material original",frozen.Itens[0].Produto);Assert.Equal("UN",frozen.Itens[0].Unidade);
        await using(var runtime=await source.OpenConnectionAsync(ct)){
            foreach(var sql in new[]{"UPDATE compras.pedidos SET referencia='ALTERADO' WHERE id=@Id","UPDATE compras.pedidos SET aprovacao='R' WHERE id=@Id","UPDATE compras.pedido_itens SET preco_unitario=99 WHERE pedido_id=@Id","DELETE FROM compras.pedido_itens WHERE pedido_id=@Id"})Assert.Equal(PostgresErrorCodes.CheckViolation,(await Assert.ThrowsAsync<PostgresException>(()=>runtime.ExecuteAsync(sql,new{Id=id}))).SqlState);
            foreach(var table in new[]{"compras.pedido_aprovacoes","compras.pedido_eventos","compras.pedido_copias"})Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>runtime.ExecuteAsync($"DELETE FROM {table}"))).SqlState);
        }
        await orders.ReceiveAsync(manager,company,branch,Receipt(frozen,4),ct);detail=await Detail(id);Assert.Equal(4,detail.Itens[0].Recebida);
        await orders.CancelAsync(manager,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),"Saldo não será mais entregue",ct);detail=await Detail(id);Assert.Equal(4,detail.Itens[0].Recebida);Assert.Equal(6,detail.Itens[0].Cancelada);Assert.Equal(approval.Assinatura,detail.Aprovacao!.Assinatura);
        var copyKey=Guid.NewGuid();var copied=await orders.CopyPurchaseAsync(manager,company,branch,id,detail.Pedido.Versao,copyKey,ct);Assert.Equal(copied,await orders.CopyPurchaseAsync(manager,company,branch,id,detail.Pedido.Versao,copyKey,ct));var copy=await Detail(copied);
        Assert.Equal("R",copy.Pedido.Aprovacao);Assert.False(copy.Pedido.Cancelado);Assert.Null(copy.Aprovacao);Assert.Empty(copy.Recebimentos);Assert.Equal(0,copy.Itens[0].Recebida);Assert.Equal(10,copy.Itens[0].Quantidade);Assert.Equal(2.123456m,copy.Itens[0].PrecoUnitario);Assert.NotEqual(detail.Itens[0].Id,copy.Itens[0].Id);Assert.Equal(id,copy.Copia!.OrigemId);Assert.NotEqual(detail.Pedido.Numero,copy.Pedido.Numero);
        Assert.Equal(copied,(await orders.OrderStatusAsync(manager,company,branch,"compras.pedido.copiar",copyKey,id,ct))!.ResourceId);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.CopyPurchaseAsync(approver,company,branch,id,detail.Pedido.Versao,Guid.NewGuid(),ct));
        var actor=AccessService.ActorId(approver);await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'compras.aprovar') WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=actor,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DecidePurchaseAsync(approver,company,branch,id,version,key,true,null,ct));await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.OrderStatusAsync(approver,company,branch,"compras.pedido.aprovar",key,id,ct));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'compras.aprovar') WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=actor,Branch=branch});
        async Task<bool> Try(Func<Task> action){try{await action();return true;}catch(Exception e)when(e is CatalogConflictException or CatalogValidationException){return false;}}
        async Task Race(string reference,Func<PurchaseDetail,Task> competing){
            var selected=await Pending(reference);var d=await Detail(selected);
            await using(var gate=await owner.BeginTransactionAsync(ct)){
                await owner.ExecuteAsync("SELECT 1 FROM compras.pedidos WHERE id=@Id FOR UPDATE",new{Id=selected},gate);
                var one=Try(async()=>{await orders.DecidePurchaseAsync(approver,company,branch,selected,d.Pedido.Versao,Guid.NewGuid(),true,null,ct);});var two=Try(()=>competing(d));
                await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);Assert.Single(await Task.WhenAll(one,two),x=>x);
            }
            var result=await Detail(selected);Assert.Equal(result.Pedido.Aprovacao=="A",result.Aprovacao is not null);
        }
        await Race("APPROVE.EDIT",async d=>{await orders.SaveAsync(manager,company,branch,New("APPROVE.EDIT") with{Id=d.Pedido.Id,Versao=d.Pedido.Versao},ct);});
        await Race("APPROVE.REJECT",async d=>{await orders.DecidePurchaseAsync(approver,company,branch,d.Pedido.Id,d.Pedido.Versao,Guid.NewGuid(),false,"Reavaliar pedido",ct);});
        await Race("APPROVE.CANCEL",async d=>{await orders.CancelAsync(manager,company,branch,d.Pedido.Id,d.Pedido.Versao,Guid.NewGuid(),"Cancelamento na análise",ct);});
        for(var i=0;i<6;i++){copy=await Detail(copied);await orders.SubmitPurchaseAsync(manager,company,branch,copied,copy.Pedido.Versao,Guid.NewGuid(),ct);copy=await Detail(copied);await orders.DecidePurchaseAsync(approver,company,branch,copied,copy.Pedido.Versao,Guid.NewGuid(),false,"Revisão sintética",ct);}
        var h1=await Detail(copied);var h2=await Detail(copied,2);Assert.Equal(10,h1.Historico.Count);Assert.True(h1.HasMoreHistory);Assert.Empty(h1.Historico.Select(x=>x.Versao).Intersect(h2.Historico.Select(x=>x.Versao)));
    }
}

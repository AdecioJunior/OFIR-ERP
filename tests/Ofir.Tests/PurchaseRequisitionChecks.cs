using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Compras;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class PurchaseRequisitionChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,PurchaseOrderService orders,ClaimsPrincipal actor,ClaimsPrincipal limited,Guid company,Guid branch,Guid other,Guid product,Guid supplier)
    {
        var ct=CancellationToken.None;var user=AccessService.ActorId(actor);var reader=AccessService.ActorId(limited);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=permissoes||ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=user,Company=company,Branch=branch});
        RequisitionInput Create(string reference="REQ.TEST")=>new(Guid.NewGuid(),null,0,reference,new(2026,12,1),"Materiais para manutenção sintética",[new(product,2.123456m)]);
        Task<RequisitionDetail> Detail(Guid id,int page=1)=>orders.RequisitionDetailsAsync(actor,company,branch,id,page,ct);
        RequisitionOrderInput Convert(RequisitionDetail d)=>new(Guid.NewGuid(),d.Requisicao.Id,d.Requisicao.Versao,supplier,new(2026,12,2),d.Itens.Select(x=>new RequisitionPriceInput(x.Id,1.005m)).ToArray());
        var command=Create();var id=await orders.SaveRequisitionAsync(actor,company,branch,command,ct);
        Assert.Equal(id,await orders.SaveRequisitionAsync(actor,company,branch,command with{Itens=[new(product,2.123456000m)]},ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>orders.SaveRequisitionAsync(actor,company,branch,command with{Referencia="Outra referência"},ct));
        Assert.Equal("Em aberto",(await Detail(id)).Requisicao.Situacao);
        Assert.Equal(await owner.QuerySingleAsync<string>("SELECT nome FROM infra.usuarios WHERE id=@Id",new{Id=user}),Assert.Single((await Detail(id)).Historico).Executor);
        Assert.Equal(id,(await orders.RequisitionStatusAsync(actor,company,branch,"compras.requisicao.salvar",command.OperationId,null,ct))!.ResourceId);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.RequisitionDetailsAsync(limited,company,branch,id,1,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.RequisitionDetailsAsync(actor,company,other,id,1,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveRequisitionAsync(actor,company,branch,Create() with{Itens=[new(product,0.0000001m)]},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveRequisitionAsync(actor,company,branch,Create() with{Itens=[new(Guid.NewGuid(),1)]},ct));
        var edit=command with{OperationId=Guid.NewGuid(),Id=id,Versao=1,Referencia="REQ.EDITADA"};
        await orders.SaveRequisitionAsync(actor,company,branch,edit,ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.SaveRequisitionAsync(actor,company,branch,edit with{OperationId=Guid.NewGuid()},ct));
        for(var i=0;i<10;i++){var d=await Detail(id);await orders.SaveRequisitionAsync(actor,company,branch,edit with{OperationId=Guid.NewGuid(),Versao=d.Requisicao.Versao},ct);}
        var first=await Detail(id);var next=await Detail(id,2);Assert.Equal(10,first.Historico.Count);Assert.True(first.HasMoreHistory);Assert.Equal(2,next.Historico.Count);Assert.Empty(first.Historico.Select(x=>x.Versao).Intersect(next.Historico.Select(x=>x.Versao)));
        Assert.Single((await orders.RequisitionsAsync(actor,company,branch,1,"REQ.EDITADA","Aberta",ct)).Rows);
        var conversion=Convert(first);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ConvertRequisitionAsync(actor,company,branch,conversion with{Precos=[new(Guid.NewGuid(),1)]},ct));
        var unit=await owner.QuerySingleAsync<Guid>("SELECT unidade_id FROM est.produtos WHERE id=@Id",new{Id=product});
        var alternate=Guid.NewGuid();await owner.ExecuteAsync("INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Id,@Company,'REQ.UNIT','Unidade alternativa sintética'); UPDATE est.produtos SET unidade_id=@Id WHERE id=@Product",new{Id=alternate,Company=company,Product=product});
        try{await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ConvertRequisitionAsync(actor,company,branch,conversion,ct));}
        finally{await owner.ExecuteAsync("UPDATE est.produtos SET unidade_id=@Unit WHERE id=@Id",new{Unit=unit,Id=product});}
        async Task<(int Orders,int Links,int Keys,int Events,int Audit,decimal Stock)> State()=>await owner.QuerySingleAsync<(int,int,int,int,int,decimal)>("""
            SELECT (SELECT count(*)::int FROM compras.pedidos),(SELECT count(*)::int FROM compras.requisicao_pedidos),
                (SELECT count(*)::int FROM infra.operacoes_idempotentes),(SELECT count(*)::int FROM compras.requisicao_historico),
                (SELECT count(*)::int FROM infra.auditoria),(SELECT coalesce(sum(saldo_atual),0) FROM est.saldos_estoque)
            """);
        var before=await State();
        await owner.ExecuteAsync("CREATE FUNCTION compras.test_fail_requisition() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'synthetic rollback' USING ERRCODE='23514';END;$$;CREATE TRIGGER test_fail_requisition BEFORE INSERT ON compras.requisicao_pedidos FOR EACH ROW EXECUTE FUNCTION compras.test_fail_requisition()");
        try{await Assert.ThrowsAsync<PostgresException>(()=>orders.ConvertRequisitionAsync(actor,company,branch,conversion,ct));Assert.Equal(before,await State());Assert.Equal(first.Requisicao.Versao,(await Detail(id)).Requisicao.Versao);Assert.Null(await orders.RequisitionStatusAsync(actor,company,branch,"compras.requisicao.converter",conversion.OperationId,id,ct));}
        finally{await owner.ExecuteAsync("DROP TRIGGER test_fail_requisition ON compras.requisicao_pedidos;DROP FUNCTION compras.test_fail_requisition()");}
        var results=await Task.WhenAll(orders.ConvertRequisitionAsync(actor,company,branch,conversion,ct),orders.ConvertRequisitionAsync(actor,company,branch,conversion,ct));Assert.Equal(results[0],results[1]);
        var orderId=results[0];var generated=await orders.DetailsAsync(actor,company,branch,orderId,ct);
        Assert.Equal(2.123456m,Assert.Single(generated.Itens).Quantidade);Assert.Equal(1.005m,generated.Itens[0].PrecoUnitario);Assert.Equal("Pedido gerado",(await Detail(id)).Requisicao.Situacao);Assert.Equal(before.Stock,(await State()).Stock);
        Assert.Equal(id,await orders.RequisitionOriginAsync(actor,company,branch,orderId,ct));Assert.Equal(orderId,(await orders.RequisitionStatusAsync(actor,company,branch,"compras.requisicao.converter",conversion.OperationId,id,ct))!.ResourceId);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.ConvertRequisitionAsync(actor,company,branch,conversion with{OperationId=Guid.NewGuid()},ct));
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.CancelRequisitionAsync(actor,company,branch,id,first.Requisicao.Versao,Guid.NewGuid(),"Cancelamento tardio",ct));
        await orders.SaveAsync(actor,company,branch,new(Guid.NewGuid(),orderId,generated.Pedido.Versao,"REQ.PEDIDO.REVISAO",supplier,new(2026,12,3),[new(null,product,3,2)]),ct);
        generated=await orders.DetailsAsync(actor,company,branch,orderId,ct);await orders.CancelAsync(actor,company,branch,orderId,generated.Pedido.Versao,Guid.NewGuid(),"Fornecedor não atenderá",ct);
        Assert.Equal("Pedido gerado",(await Detail(id)).Requisicao.Situacao);Assert.Equal(2.123456m,(await Detail(id)).Itens[0].Quantidade);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'compras.gerir') WHERE usuario_id=@User AND estabelecimento_id=@Branch",new{User=user,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ConvertRequisitionAsync(actor,company,branch,conversion,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.RequisitionStatusAsync(actor,company,branch,"compras.requisicao.converter",conversion.OperationId,id,ct));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'compras.gerir') WHERE usuario_id=@User AND estabelecimento_id=@Branch",new{User=user,Branch=branch});

        var permissions=await owner.QuerySingleAsync<string[]>("SELECT permissoes FROM infra.acessos WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=reader,Company=company,Branch=branch});
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=reader,Company=company,Branch=branch});
        try{
            var own=await orders.SaveRequisitionAsync(limited,company,branch,Create("REQ.SOLICITANTE"),ct);
            var d=await orders.RequisitionDetailsAsync(limited,company,branch,own,1,ct);Assert.Equal(reader,d.Requisicao.SolicitanteId);
            await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.DetailsAsync(limited,company,branch,orderId,ct));
            await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ConvertRequisitionAsync(limited,company,branch,Convert(d),ct));
            var key=Guid.NewGuid();await orders.CancelRequisitionAsync(limited,company,branch,own,d.Requisicao.Versao,key,"Necessidade encerrada",ct);
            await orders.CancelRequisitionAsync(limited,company,branch,own,d.Requisicao.Versao,key,"Necessidade encerrada",ct);
            Assert.Equal("Cancelada",(await orders.RequisitionDetailsAsync(limited,company,branch,own,1,ct)).Requisicao.Situacao);
            await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'compras.requisicoes.gerir') WHERE usuario_id=@User AND estabelecimento_id=@Branch",new{User=reader,Branch=branch});
            await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.CancelRequisitionAsync(limited,company,branch,own,d.Requisicao.Versao,key,"Necessidade encerrada",ct));
        }finally{await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=@Permissions WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=reader,Company=company,Branch=branch,Permissions=permissions});}

        async Task<bool> Try(Func<Task> action){try{await action();return true;}catch(CatalogConflictException){return false;}}
        async Task Race(string reference,Func<RequisitionDetail,Task> competitor){
            var request=await orders.SaveRequisitionAsync(actor,company,branch,Create(reference),ct);var d=await Detail(request);
            var priorCount=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.pedidos");
            await using(var gate=await owner.BeginTransactionAsync(ct)){
                await owner.ExecuteAsync("SELECT 1 FROM compras.requisicoes WHERE id=@Id FOR UPDATE",new{Id=request},gate);
                var one=Try(async()=>{await orders.ConvertRequisitionAsync(actor,company,branch,Convert(d),ct);});var two=Try(()=>competitor(d));
                await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);
                Assert.Single(await Task.WhenAll(one,two),x=>x);
            }
            var current=await Detail(request);var linked=current.Requisicao.PedidoId.HasValue;
            Assert.Equal(linked?priorCount+1:priorCount,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.pedidos"));
            Assert.Equal(2,current.Requisicao.Versao);Assert.Equal(2,current.Historico.Count);
        }
        await Race("REQ.CANCEL.RACE",async d=>{await orders.CancelRequisitionAsync(actor,company,branch,d.Requisicao.Id,d.Requisicao.Versao,Guid.NewGuid(),"Disputa com geração",ct);});
        await Race("REQ.CONVERT.RACE",async d=>{await orders.ConvertRequisitionAsync(actor,company,branch,Convert(d),ct);});
        await Race("REQ.EDIT.RACE",async d=>{await orders.SaveRequisitionAsync(actor,company,branch,Create("REQ.EDIT.RACE") with{Id=d.Requisicao.Id,Versao=d.Requisicao.Versao},ct);});
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var table in new[]{"compras.requisicao_historico","compras.requisicao_pedidos","compras.requisicao_resultados"}){
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync($"DELETE FROM {table}"))).SqlState);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync($"UPDATE {table} SET empresa_id=empresa_id"))).SqlState);
        }
    }
}

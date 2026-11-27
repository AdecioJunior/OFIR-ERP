using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Compras;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class QuotationServiceChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,PurchaseOrderService orders,ClaimsPrincipal actor,ClaimsPrincipal requester,Guid company,Guid branch,Guid other,Guid product,Guid supplier,Guid supplier2)
    {
        var ct=CancellationToken.None;
        RequisitionInput Request(string reference)=>new(Guid.NewGuid(),null,0,reference,new(2100,1,1),"Materiais sintéticos para cotação",[new(product,2.123456m),new(product,1)]);
        Task<QuotationDetail> Detail(Guid id,int page=1)=>orders.QuotationDetailsAsync(actor,company,branch,id,page,ct);
        async Task<(Guid Request,Guid Quote)> Create(string reference){var req=await orders.SaveRequisitionAsync(actor,company,branch,Request(reference),ct);var quote=await orders.CreateQuotationAsync(actor,company,branch,new(Guid.NewGuid(),req,1,reference),ct);return(req,quote);}
        QuotationProposalInput Proposal(QuotationDetail d,Guid vendor,decimal price,Guid? id=null)=>new(Guid.NewGuid(),d.Cotacao.Id,d.Cotacao.Versao,id,vendor,"REF.SINTETICA",new(2100,1,2),new(2100,1,1),"Pagamento informado: 30 dias",d.Itens.Select(x=>new QuotationPriceInput(x.Id,price)).ToArray());
        var req=await orders.SaveRequisitionAsync(actor,company,branch,Request("COT.SERVICE"),ct);
        var opening=new QuotationInput(Guid.NewGuid(),req,1,"COT.SERVICE");var id=await orders.CreateQuotationAsync(actor,company,branch,opening,ct);
        Assert.Equal(id,await orders.CreateQuotationAsync(actor,company,branch,opening,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.CreateQuotationAsync(actor,company,branch,opening with{OperationId=Guid.NewGuid()},ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>orders.CreateQuotationAsync(actor,company,branch,opening with{Referencia="Outra cotação"},ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.QuotationDetailsAsync(requester,company,branch,id,1,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.QuotationDetailsAsync(actor,company,other,id,1,ct));
        var detail=await Detail(id);Assert.Equal(2,detail.Itens.Count);Assert.Equal(2.123456m,detail.Itens[0].Quantidade);
        var foreignCompany=Guid.NewGuid();var foreignSupplier=Guid.NewGuid();
        await owner.ExecuteAsync("INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'QUOTE.FOREIGN','Outra empresa sintética');INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor) VALUES(@Id,@Company,'QUOTE.FOREIGN.SUP','Fornecedor de outra empresa',true)",new{Company=foreignCompany,Id=foreignSupplier});
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,foreignSupplier,1),ct));
        var a=Proposal(detail,supplier,2.123456m);await orders.SaveQuotationProposalAsync(actor,company,branch,a,ct);
        Assert.Equal(id,await orders.SaveQuotationProposalAsync(actor,company,branch,a with{Precos=a.Precos.Select(x=>x with{PrecoUnitario=2.123456000m}).ToArray()},ct));
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,a with{OperationId=Guid.NewGuid()},ct));
        detail=await Detail(id);var b=Proposal(detail,supplier2,1.005m);await orders.SaveQuotationProposalAsync(actor,company,branch,b,ct);
        detail=await Detail(id);var proposalA=detail.Propostas.Single(x=>x.FornecedorId==supplier);var proposalB=detail.Propostas.Single(x=>x.FornecedorId==supplier2);
        Assert.Equal(PurchaseRules.Total(2.123456m,1.005m)+PurchaseRules.Total(1,1.005m),detail.Total(proposalB.Id));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier,1),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier,1,proposalA.Id) with{Precos=[new(Guid.NewGuid(),1)]},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier,0.0000001m,proposalA.Id),ct));
        for(var n=0;n<9;n++){detail=await Detail(id);await orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier,n+3,proposalA.Id),ct);}
        detail=await Detail(id);var page2=await Detail(id,2);Assert.Equal(10,detail.Historico.Count);Assert.True(detail.HasMoreHistory);Assert.Empty(detail.Historico.Select(x=>x.Versao).Intersect(page2.Historico.Select(x=>x.Versao)));
        var firstA=page2.Historico.Single(x=>x.Evento=="Proposta registrada"&&JsonDocument.Parse(x.Dados).RootElement.GetProperty("proposta").GetProperty("fornecedorId").GetGuid()==supplier);
        Assert.Equal(2.123456m,JsonDocument.Parse(firstA.Dados).RootElement.GetProperty("proposta").GetProperty("precos")[0].GetProperty("precoUnitario").GetDecimal());
        await orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier2,12,proposalB.Id) with{Validade=new(2000,1,1)},ct);
        detail=await Detail(id);Assert.True(detail.Propostas.Single(x=>x.Id==proposalB.Id).Vencida);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ChooseQuotationAsync(actor,company,branch,new(Guid.NewGuid(),id,detail.Cotacao.Versao,proposalB.Id,"Prazo atende à necessidade"),ct));
        await orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(detail,supplier2,12,proposalB.Id),ct);
        detail=await Detail(id);var choose=new QuotationChoice(Guid.NewGuid(),id,detail.Cotacao.Versao,proposalB.Id,"Entrega e condições atendem melhor, mesmo com preço maior");
        await owner.ExecuteAsync("UPDATE infra.parceiros SET ativo=false WHERE id=@Id",new{Id=supplier2});
        try{await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.ChooseQuotationAsync(actor,company,branch,choose,ct));}
        finally{await owner.ExecuteAsync("UPDATE infra.parceiros SET ativo=true WHERE id=@Id",new{Id=supplier2});}
        async Task<string> State()=>await owner.QuerySingleAsync<string>("""
            SELECT json_build_array((SELECT count(*) FROM compras.pedidos),(SELECT count(*) FROM compras.pedido_itens),
                (SELECT count(*) FROM compras.pedido_historico),(SELECT count(*) FROM compras.requisicao_pedidos),
                (SELECT count(*) FROM compras.requisicao_historico),(SELECT count(*) FROM compras.cotacao_historico),
                (SELECT count(*) FROM compras.cotacao_resultados),(SELECT count(*) FROM infra.operacoes_idempotentes),
                (SELECT count(*) FROM infra.auditoria),(SELECT count(*) FROM est.movimentos))::text
            """);
        var before=await State();
        await owner.ExecuteAsync("CREATE FUNCTION compras.test_quote_failure() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.pedido_id IS NOT NULL THEN RAISE EXCEPTION 'synthetic rollback' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;CREATE TRIGGER test_quote_failure BEFORE UPDATE ON compras.cotacoes FOR EACH ROW EXECUTE FUNCTION compras.test_quote_failure()");
        try{await Assert.ThrowsAsync<PostgresException>(()=>orders.ChooseQuotationAsync(actor,company,branch,choose,ct));Assert.Equal(before,await State());Assert.Null(await orders.QuotationStatusAsync(actor,company,branch,"compras.cotacao.escolher",choose.OperationId,id,null,ct));}
        finally{await owner.ExecuteAsync("DROP TRIGGER test_quote_failure ON compras.cotacoes;DROP FUNCTION compras.test_quote_failure()");}
        var results=await Task.WhenAll(orders.ChooseQuotationAsync(actor,company,branch,choose,ct),orders.ChooseQuotationAsync(actor,company,branch,choose,ct));Assert.Equal(results[0],results[1]);
        var order=await orders.DetailsAsync(actor,company,branch,results[0],ct);Assert.Equal(supplier2,order.Pedido.FornecedorId);Assert.All(order.Itens,x=>Assert.Equal(12,x.PrecoUnitario));Assert.Equal(2.123456m,order.Itens[0].Quantidade);Assert.Equal(detail.Total(proposalB.Id),order.Total);
        Assert.Equal(id,await orders.QuotationOriginAsync(actor,company,branch,order.Pedido.Id,ct));Assert.Equal(req,await orders.RequisitionOriginAsync(actor,company,branch,order.Pedido.Id,ct));
        Assert.Equal(order.Pedido.Id,(await orders.QuotationStatusAsync(actor,company,branch,"compras.cotacao.escolher",choose.OperationId,id,null,ct))!.ResourceId);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.ChooseQuotationAsync(actor,company,branch,choose with{OperationId=Guid.NewGuid()},ct));
        var actorId=AccessService.ActorId(actor);await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'compras.gerir') WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=actorId,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ChooseQuotationAsync(actor,company,branch,choose,ct));await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.QuotationStatusAsync(actor,company,branch,"compras.cotacao.escolher",choose.OperationId,id,null,ct));
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'compras.gerir') WHERE usuario_id=@Id AND estabelecimento_id=@Branch",new{Id=actorId,Branch=branch});
        var stale=await Create("COT.STALE");await orders.SaveRequisitionAsync(actor,company,branch,Request("COT.STALE.EDIT") with{Id=stale.Request,Versao=1},ct);
        var outdated=await Detail(stale.Quote);Assert.Equal("Requisição alterada",outdated.Cotacao.Situacao);await Assert.ThrowsAsync<CatalogValidationException>(()=>orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(outdated,supplier,1),ct));
        await orders.CancelQuotationAsync(actor,company,branch,stale.Quote,outdated.Cotacao.Versao,Guid.NewGuid(),"Requisição revisada",ct);
        await orders.CreateQuotationAsync(actor,company,branch,new(Guid.NewGuid(),stale.Request,2,"COT.REABERTA"),ct);
        async Task<bool> Try(Func<Task> action){try{await action();return true;}catch(Exception e)when(e is CatalogValidationException or CatalogConflictException){return false;}}
        async Task Race(string reference,Func<Guid,QuotationDetail,Task> competitor){
            var setup=await Create(reference);var d=await Detail(setup.Quote);await orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(d,supplier,1),ct);d=await Detail(setup.Quote);
            var pick=new QuotationChoice(Guid.NewGuid(),d.Cotacao.Id,d.Cotacao.Versao,d.Propostas[0].Id,"Condições conferidas na disputa");
            await using(var gate=await owner.BeginTransactionAsync(ct)){
                await owner.ExecuteAsync("SELECT 1 FROM compras.requisicoes WHERE id=@Id FOR UPDATE",new{Id=setup.Request},gate);
                var one=Try(async()=>{await orders.ChooseQuotationAsync(actor,company,branch,pick,ct);});var two=Try(()=>competitor(setup.Request,d));
                await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);Assert.Single(await Task.WhenAll(one,two),x=>x);
            }
            Assert.InRange(await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM compras.requisicao_pedidos WHERE requisicao_id=@Id",new{Id=setup.Request}),0,1);
        }
        await Race("COT.RACE.CANCEL",async(_,d)=>{await orders.CancelQuotationAsync(actor,company,branch,d.Cotacao.Id,d.Cotacao.Versao,Guid.NewGuid(),"Encerrar cotação",ct);});
        await Race("COT.RACE.EDIT",async(_,d)=>{await orders.SaveQuotationProposalAsync(actor,company,branch,Proposal(d,supplier,3,d.Propostas[0].Id),ct);});
        await Race("COT.RACE.DIRECT",async(r,d)=>{var rd=await orders.RequisitionDetailsAsync(actor,company,branch,r,1,ct);await orders.ConvertRequisitionAsync(actor,company,branch,new(Guid.NewGuid(),r,rd.Requisicao.Versao,supplier,new(2100,1,3),rd.Itens.Select(x=>new RequisitionPriceInput(x.Id,4)).ToArray()),ct);});
        await Race("COT.RACE.REQCANCEL",async(r,_)=>{await orders.CancelRequisitionAsync(actor,company,branch,r,1,Guid.NewGuid(),"Necessidade encerrada",ct);});
        await using var runtime=await source.OpenConnectionAsync(ct);
        foreach(var table in new[]{"compras.cotacao_historico","compras.cotacao_itens","compras.cotacao_resultados"})Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>runtime.ExecuteAsync($"DELETE FROM {table}"))).SqlState);
    }
}

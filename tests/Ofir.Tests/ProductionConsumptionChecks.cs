using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;

namespace Ofir.Tests;
internal static class ProductionConsumptionChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,ProductionOrderService production,ProductionCatalogService catalog,StockMovementService stock,ClaimsPrincipal actor,ClaimsPrincipal reader,Guid company,Guid branch,Guid phase,Guid station,Guid product,Guid raw,Guid lot,Guid outputLot,Guid depot,Guid address)
    {
        var ct=CancellationToken.None;var user=AccessService.ActorId(actor);
        var position=new StockPosition(depot,raw,lot,address);
        await stock.MoveAsync(actor,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,position,100,"Reposição sintética para consumo por fase"),ct);
        var before=await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw AND lote_id=@Lot",new {Company=company,Raw=raw,Lot=lot});
        var outputBefore=await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product});
        var plan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Consumo real em duas etapas",0,[new(raw,20,10),new(raw,1,20)],[new(10,phase,station,user),new(20,phase,station,user)]),ct);
        await catalog.PublishAsync(actor,company,branch,plan,1,ct);
        var contenders=new List<(Guid Order,Guid Step)>();
        foreach(var reference in new[]{"OP.EMPENHO.1","OP.EMPENHO.2"}){var op=await production.CreateAsync(actor,company,branch,new(Guid.NewGuid(),plan,reference,1,depot,address,outputLot),ct);contenders.Add((op,(await production.DetailsAsync(actor,company,branch,op,ct))!.Steps[0].Id));}
        async Task<bool> Compete((Guid Order,Guid Step) op){try{await production.ReserveAsync(actor,company,branch,new(Guid.NewGuid(),op.Order,op.Step,"Disputa sintética de empenho",[new(raw,depot,lot,address,60)]),ct);return true;}catch(StockInsufficientException){return false;}}
        bool[] winners;
        await using(var gate=await owner.BeginTransactionAsync(ct)){
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw AND lote_id=@Lot FOR UPDATE",new {Company=company,Raw=raw,Lot=lot},gate);
            var one=Compete(contenders[0]);var two=Compete(contenders[1]);await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);winners=await Task.WhenAll(one,two);Assert.Single(winners,ok=>ok);
        }
        var winner=contenders[Array.FindIndex(winners,ok=>ok)];await production.ReleaseAsync(actor,company,branch,new(Guid.NewGuid(),winner.Order,winner.Step,"Fim da disputa sintética"),ct);
        var order=await production.CreateAsync(actor,company,branch,new(Guid.NewGuid(),plan,"OP.CONSUMO.REAL",1,depot,address,outputLot),ct);
        async Task<OrderDetail> Detail()=>(await production.DetailsAsync(actor,company,branch,order,ct))!;
        var steps=(await Detail()).Steps;Assert.Equal(2,(await Detail()).Components.Count);
        var reserve=new CommitmentInput(Guid.NewGuid(),order,steps[0].Id,"Empenho previsto de 20 kg",[new(raw,depot,lot,address,20)]);
        var key=await production.ReserveAsync(actor,company,branch,reserve,ct);Assert.Equal(key,await production.ReserveAsync(actor,company,branch,reserve,ct));
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ReserveAsync(reader,company,branch,reserve,ct));
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[0].Id,"Início da preparação"),ct);
        var report=new ReportInput(Guid.NewGuid(),order,steps[0].Id,1,"Consumo excedente justificado",[new(raw,depot,lot,address,21)]);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(actor,company,branch,report with {Motivo=""},ct));
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));Assert.Empty((await Detail()).Consumption!);
        await owner.ExecuteAsync("""
            CREATE FUNCTION prod.test_fail_consumption() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.tipo='FaseApontada' THEN RAISE EXCEPTION 'Induced consumption failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_consumption BEFORE INSERT ON prod.outbox FOR EACH ROW EXECUTE FUNCTION prod.test_fail_consumption();
            """);
        await Assert.ThrowsAsync<PostgresException>(()=>production.ReportAsync(actor,company,branch,report,ct));
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));Assert.Empty((await Detail()).Consumption!);
        Assert.Equal(before,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw AND lote_id=@Lot",new {Company=company,Raw=raw,Lot=lot}));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_consumption ON prod.outbox;DROP FUNCTION prod.test_fail_consumption()");
        await Assert.ThrowsAsync<StockInsufficientException>(()=>production.ReportAsync(actor,company,branch,report with {Materials=[new(raw,depot,lot,address,200)]},ct));
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));Assert.Empty((await Detail()).Consumption!);
        var confirmed=await production.ReportAsync(actor,company,branch,report,ct);Assert.Equal(confirmed,await production.ReportAsync(actor,company,branch,report with {Materials=[new(raw,depot,lot,address,21.000000m)]},ct));
        Assert.Equal((20m,21m),((await Detail()).Consumption![0].Previsto,(await Detail()).Consumption![0].Realizado));
        Assert.Equal(0m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        Assert.Equal(outputBefore,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product}));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>production.ReportAsync(actor,company,branch,report with {Materials=[new(raw,depot,lot,address,22)]},ct));
        await production.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),order,confirmed,"Desfazer consumo excedente"),ct);
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));Assert.Empty((await Detail()).Consumption!);
        var less=report with {OperationId=Guid.NewGuid(),Materials=[new(raw,depot,lot,address,19)]};
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(actor,company,branch,less,ct));
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        var lesser=await production.ReportAsync(actor,company,branch,less with {LiberarRestante=true},ct);
        Assert.Equal(0m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        await production.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),order,lesser,"Desfazer consumo e liberação de sobra"),ct);
        Assert.Equal(20m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        await production.ReleaseAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[0].Id,"Liberação explícita antes de reempenhar"),ct);
        Assert.Equal(0m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        await production.ReserveAsync(actor,company,branch,reserve with {OperationId=Guid.NewGuid()},ct);
        await production.ReportAsync(actor,company,branch,report with {OperationId=Guid.NewGuid()},ct);
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[1].Id,"Início da finalização"),ct);
        await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[1].Id,1,"Finalização sem consumo adicional: justificativa sintética",[new(raw,Guid.Empty,null,null,0)]),ct);
        Assert.Equal("C",(await Detail()).Order.Estado);
        Assert.Equal(before-21,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw AND lote_id=@Lot",new {Company=company,Raw=raw,Lot=lot}));
        Assert.Equal(outputBefore+1,await owner.QuerySingleAsync<decimal>("SELECT saldo_atual FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=product}));
        Assert.Equal(0m,await owner.QuerySingleAsync<decimal>("SELECT saldo_reservado FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw AND lote_id=@Lot",new {Company=company,Raw=raw,Lot=lot}));
    }
}

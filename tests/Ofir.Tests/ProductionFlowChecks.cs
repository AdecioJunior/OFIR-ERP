using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Tests;

internal static class ProductionFlowChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,ProductionOrderService production,ProductionCatalogService catalog,StockMovementService stock,ClaimsPrincipal actor,ClaimsPrincipal reader,Guid company,Guid branch,Guid product,Guid raw,Guid lot,Guid outputLot,Guid depot,Guid address)
    {
        var ct=CancellationToken.None;var user=AccessService.ActorId(actor);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'estoque.qualidade') WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new {User=user,Company=company,Branch=branch});
        var first=await catalog.SavePhaseAsync(actor,company,branch,null,"F.CONS","Consumo configurado",true,0,ct,new(true,true,false,false));
        var last=await catalog.SavePhaseAsync(actor,company,branch,null,"F.QUAL","Final com qualidade",true,0,ct,new(false,true,true,true));
        var ordinary=await catalog.SavePhaseAsync(actor,company,branch,null,"F.SIMPLES","Fase sem controles especiais",true,0,ct);
        var station=await catalog.SaveStationAsync(actor,company,branch,null,"P.FLUXO","Posto fluxo",true,0,[ordinary,first,last],ct);
        var plan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Fluxo configurado",0,[new(raw,2,10)],[new(10,first,station,user),new(20,last,station,user)]),ct);
        await catalog.PublishAsync(actor,company,branch,plan,1,ct);
        var rawPosition=new StockPosition(depot,raw,lot,address);
        await stock.MoveAsync(actor,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,rawPosition,100,"Preparação do fluxo configurado"),ct);
        // Somente as fases com controles especiais precisam de opções: as demais seguem com andamento básico.
        var mixedPlan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Fases simples e com controles",0,[new(raw,2,10)],[new(5,ordinary,station,user),new(10,first,station,user),new(20,last,station,user)]),ct,usePhaseSettings:true);
        await catalog.PublishAsync(actor,company,branch,mixedPlan,1,ct);
        var mixedOrder=await production.CreateAsync(actor,company,branch,new(Guid.NewGuid(),mixedPlan,"OP.FASE.SIMPLES",1,depot,address,outputLot),ct);
        var mixedDetail=(await production.DetailsAsync(actor,company,branch,mixedOrder,ct))!;
        Assert.Equal(3,mixedDetail.Order.ModeloConsumo);var ordinaryStep=mixedDetail.Steps[0];
        Assert.False(ordinaryStep.ExigeConsumo);Assert.False(ordinaryStep.ControlaQuantidades);Assert.False(ordinaryStep.GeraEntrada);Assert.False(ordinaryStep.ExigeQualidade);
        Assert.False((await catalog.PhasesAsync(actor,company,branch,ct)).Single(p=>p.Id==ordinary).Configurada);
        var basicCompletion=new PhaseCommand(Guid.NewGuid(),mixedOrder,ordinaryStep.Id,"");
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.CompletePhaseAsync(actor,company,branch,basicCompletion,ct));
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),mixedOrder,ordinaryStep.Id,""),ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),mixedOrder,ordinaryStep.Id,1,"",[]),ct));
        var rawBasicBefore=await Balance(raw);var outputBasicBefore=await Balance(product);
        await owner.ExecuteAsync("""
            CREATE FUNCTION prod.test_fail_basic() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Falha sintética após conclusão de fase simples' USING ERRCODE='23514';END;$$;
            CREATE TRIGGER test_fail_basic BEFORE INSERT ON prod.outbox FOR EACH ROW EXECUTE FUNCTION prod.test_fail_basic();
            """);
        await Assert.ThrowsAsync<PostgresException>(()=>production.CompletePhaseAsync(actor,company,branch,basicCompletion,ct));
        var rolledBack=(await production.DetailsAsync(actor,company,branch,mixedOrder,ct))!;
        Assert.Equal("E",rolledBack.Steps[0].Estado);Assert.Equal(0m,rolledBack.Steps[0].Apontada);Assert.Empty(rolledBack.Reports);
        await owner.ExecuteAsync("DROP TRIGGER test_fail_basic ON prod.outbox;DROP FUNCTION prod.test_fail_basic()");
        var basicReport=await production.CompletePhaseAsync(actor,company,branch,basicCompletion,ct);
        Assert.Equal(basicReport,await production.CompletePhaseAsync(actor,company,branch,basicCompletion,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.CompletePhaseAsync(reader,company,branch,basicCompletion,ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>production.CompletePhaseAsync(actor,company,branch,basicCompletion with {Motivo="Outro conteúdo"},ct));
        var basicDetail=(await production.DetailsAsync(actor,company,branch,mixedOrder,ct))!;
        Assert.Equal("C",basicDetail.Steps[0].Estado);Assert.Equal(1m,basicDetail.Steps[1].Meta);Assert.Single(basicDetail.Reports);
        Assert.Equal(rawBasicBefore,await Balance(raw));Assert.Equal(outputBasicBefore,await Balance(product));
        await production.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),mixedOrder,basicReport,"Conferência do estorno da conclusão"),ct);
        Assert.Equal("E",(await production.DetailsAsync(actor,company,branch,mixedOrder,ct))!.Steps[0].Estado);
        await production.CompletePhaseAsync(actor,company,branch,basicCompletion with {OperationId=Guid.NewGuid()},ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.CompletePhaseAsync(actor,company,branch,new(Guid.NewGuid(),mixedOrder,mixedDetail.Steps[1].Id,""),ct));
        await production.CloseAsync(actor,company,branch,new(Guid.NewGuid(),mixedOrder,true,"Fim da conferência da fase simples"),ct);
        var rawBefore=await Balance(raw);var outputBefore=await Balance(product);
        var review=await production.ReviewMaterialsAsync(actor,company,branch,plan,10,ct);
        var reviewed=Assert.Single(review.Materials);Assert.Equal(20m,reviewed.Necessario);
        Assert.Equal(rawBefore.Physical-rawBefore.Reserved-rawBefore.Blocked,reviewed.Saldo.Disponivel);
        Assert.Equal(rawBefore,await Balance(raw));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ReviewMaterialsAsync(reader,company,branch,plan,10,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ReviewMaterialsAsync(actor,company,branch,Guid.NewGuid(),10,ct));
        var sharedMaterialPlan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Mesmo material em etapas distintas",0,[new(raw,2,10),new(raw,3,15)],[new(10,first,station,user),new(15,first,station,user),new(20,last,station,user)]),ct,usePhaseSettings:true);
        await catalog.PublishAsync(actor,company,branch,sharedMaterialPlan,1,ct);
        var repeated=Assert.Single((await production.ReviewMaterialsAsync(actor,company,branch,sharedMaterialPlan,3,ct)).Materials);
        Assert.Equal(5m,repeated.PorUnidade);Assert.Equal(15m,repeated.Necessario);
        await owner.ExecuteAsync("UPDATE est.lotes SET situacao_qualidade='B' WHERE id=@Lot",new {Lot=lot});
        var unavailable=Assert.Single((await production.ReviewMaterialsAsync(actor,company,branch,plan,10,ct)).Materials);
        Assert.Equal(0m,unavailable.Saldo.Disponivel);Assert.Equal(20m,unavailable.Falta);Assert.Equal(rawBefore.Physical-rawBefore.Reserved-rawBefore.Blocked,unavailable.Saldo.NaoUtilizavel);
        await owner.ExecuteAsync("UPDATE est.lotes SET situacao_qualidade='L' WHERE id=@Lot",new {Lot=lot});
        var create=new OrderInput(Guid.NewGuid(),plan,"OP.FLUXO",10,depot,address,outputLot);
        var order=await production.CreateAsync(actor,company,branch,create,ct);
        Assert.Equal(order,await production.CreateAsync(actor,company,branch,create,ct));
        async Task<OrderDetail> Detail()=>(await production.DetailsAsync(actor,company,branch,order,ct))!;
        var detail=await Detail();Assert.Equal(3,detail.Order.ModeloConsumo);Assert.Equal(20m,detail.Commitments!.Sum(r=>r.Aberta));
        Assert.Equal(rawBefore.Physical,(await Balance(raw)).Physical);Assert.Equal(rawBefore.Reserved+20,(await Balance(raw)).Reserved);
        var afterReservation=Assert.Single((await production.ReviewMaterialsAsync(actor,company,branch,plan,10,ct)).Materials);
        Assert.Equal(rawBefore.Reserved+20,afterReservation.Saldo.Reservado);
        Assert.Equal(reviewed.Saldo.Disponivel-20,afterReservation.Saldo.Disponivel);
        // Não altera a configuração copiada na ordem nem na versão liberada.
        await catalog.SavePhaseAsync(actor,company,branch,last,"F.QUAL","Final alterada",true,1,ct,new(false,false,true,false));
        Assert.True((await Detail()).Steps[1].ExigeQualidade);
        var steps=detail.Steps;
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.StartAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[1].Id,""),ct));
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[0].Id,""),ct);
        var partial=new ReportInput(Guid.NewGuid(),order,steps[0].Id,2,"",[new(raw,depot,lot,address,4)],Perdas:1,MotivoPerda:"Refugo de corte");
        var report=await production.ReportAsync(actor,company,branch,partial,ct);
        Assert.Equal(report,await production.ReportAsync(actor,company,branch,partial,ct));
        Assert.Equal(rawBefore.Physical-4,(await Balance(raw)).Physical);Assert.Equal(16m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        Assert.Equal(1m,(await Detail()).Steps[0].Aprovada);Assert.Equal(1m,(await Detail()).Steps[0].Perdas);
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>production.ReportAsync(actor,company,branch,partial with {Perdas=0},ct));
        await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[0].Id,8,"Consumo menor justificado",[new(raw,depot,lot,address,15)]),ct);
        detail=await Detail();Assert.Equal(9m,detail.Steps[1].Meta);Assert.Equal(0m,detail.Commitments!.Sum(r=>r.Aberta));
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[1].Id,""),ct);
        var finalCommand=new ReportInput(Guid.NewGuid(),order,steps[1].Id,4,"",[]);
        var beforeFinal=await Balance(product);
        await owner.ExecuteAsync("""
            CREATE FUNCTION prod.test_fail_quality() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.tipo='ProducaoConfirmada' THEN RAISE EXCEPTION 'Falha sintética após entrada bloqueada' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_quality BEFORE INSERT ON prod.outbox FOR EACH ROW EXECUTE FUNCTION prod.test_fail_quality();
            """);
        await Assert.ThrowsAsync<PostgresException>(()=>production.ReportAsync(actor,company,branch,finalCommand,ct));
        Assert.Equal(beforeFinal,await Balance(product));Assert.Empty((await Detail()).Quality!);
        await owner.ExecuteAsync("DROP TRIGGER test_fail_quality ON prod.outbox;DROP FUNCTION prod.test_fail_quality()");
        var finalReport=await production.ReportAsync(actor,company,branch,finalCommand,ct);
        Assert.Equal(outputBefore.Physical+4,(await Balance(product)).Physical);Assert.Equal(outputBefore.Blocked+4,(await Balance(product)).Blocked);
        Assert.Equal(4m,(await Detail()).Quality!.Single().Pendente);
        var approve=new QualityInput(Guid.NewGuid(),order,finalReport,2,"Inspeção aprovada");
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ApproveQualityAsync(reader,company,branch,approve,ct));
        var approval=await production.ApproveQualityAsync(actor,company,branch,approve,ct);
        Assert.Equal(approval,await production.ApproveQualityAsync(actor,company,branch,approve,ct));
        Assert.Equal(outputBefore.Blocked+2,(await Balance(product)).Blocked);Assert.Equal(2m,(await Detail()).Quality!.Single().Aprovada);
        var blocked=await Balance(product);
        await Assert.ThrowsAsync<StockInsufficientException>(()=>stock.MoveAsync(actor,company,branch,new(Guid.NewGuid(),StockMovementType.Saida,new(depot,product,outputLot,address),blocked.Physical-blocked.Reserved-blocked.Blocked+1,"Tentativa de uso do bloqueado"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ApproveQualityAsync(actor,company,branch,approve with {OperationId=Guid.NewGuid(),Quantidade=3},ct));
        // Estorno remove bloqueio remanescente e toda a entrada sem alterar outros bloqueios.
        await production.ReverseAsync(actor,company,branch,new(Guid.NewGuid(),order,finalReport,"Estorno da parcela com inspeção parcial"),ct);
        Assert.Equal(outputBefore,await Balance(product));Assert.True((await Detail()).Quality!.Single().Estornada);
        await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),order,steps[1].Id,9,"",[],Perdas:1,MotivoPerda:"Refugo final"),ct);
        Assert.Equal("C",(await Detail()).Order.Estado);Assert.Equal(outputBefore.Physical+8,(await Balance(product)).Physical);
        Assert.Equal(0m,(await Detail()).Commitments!.Sum(r=>r.Aberta));
        // Cancelamento de uma OP parcialmente consumida concilia o empenho sem devolver o consumido.
        var cancelOrder=await production.CreateAsync(actor,company,branch,create with {OperationId=Guid.NewGuid(),Referencia="OP.CANCELAR"},ct);
        var cancelSteps=(await production.DetailsAsync(actor,company,branch,cancelOrder,ct))!.Steps;
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),cancelOrder,cancelSteps[0].Id,""),ct);
        await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),cancelOrder,cancelSteps[0].Id,2,"",[new(raw,depot,lot,address,4)]),ct);
        var beforeCancel=await Balance(raw);
        var close=new CloseOrderInput(Guid.NewGuid(),cancelOrder,true,"Cancelamento com consumo preservado");
        var closed=await production.CloseAsync(actor,company,branch,close,ct);Assert.Equal(closed,await production.CloseAsync(actor,company,branch,close,ct));
        var canceled=(await production.DetailsAsync(actor,company,branch,cancelOrder,ct))!;
        Assert.Equal("X",canceled.Order.Estado);Assert.Equal(0m,canceled.Commitments!.Sum(r=>r.Aberta));
        Assert.Equal(beforeCancel.Physical,(await Balance(raw)).Physical);Assert.Equal(beforeCancel.Reserved-16,(await Balance(raw)).Reserved);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),cancelOrder,cancelSteps[0].Id,1,"",[new(raw,depot,lot,address,2)]),ct));
        var insufficient=create with {OperationId=Guid.NewGuid(),Referencia="OP.SEM.SALDO",Quantidade=1000000};
        await Assert.ThrowsAsync<StockInsufficientException>(()=>production.CreateAsync(actor,company,branch,insufficient,ct));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM prod.ordens WHERE empresa_id=@Company AND referencia=@Reference",new {Company=company,Reference=insufficient.Referencia}));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE empresa_id=@Company AND operacao_id=@Key",new {Company=company,Key=insufficient.OperationId}));

        // Falha posterior ao empenho reverte ordem, reservas e chave de liberação.
        await owner.ExecuteAsync("""
            CREATE FUNCTION prod.test_fail_release() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.tipo='OrdemLiberada' THEN RAISE EXCEPTION 'Falha sintética após empenho' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_release BEFORE INSERT ON prod.outbox FOR EACH ROW EXECUTE FUNCTION prod.test_fail_release();
            """);
        var failedCreate=create with {OperationId=Guid.NewGuid(),Referencia="OP.FALHA.EMPENHO"};var beforeFailure=await Balance(raw);
        await Assert.ThrowsAsync<PostgresException>(()=>production.CreateAsync(actor,company,branch,failedCreate,ct));
        Assert.Equal(beforeFailure,await Balance(raw));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_release ON prod.outbox;DROP FUNCTION prod.test_fail_release()");
        var retried=await production.CreateAsync(actor,company,branch,failedCreate,ct);
        await production.CloseAsync(actor,company,branch,new(Guid.NewGuid(),retried,false,"Encerramento sem consumo"),ct);
        Assert.Equal(beforeFailure,await Balance(raw));

        // Fase de entrada imediata, preservada numa nova versão.
        var immediatePlan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Entrada imediata",0,[new(raw,2,10)],[new(10,first,station,user),new(20,last,station,user)]),ct);
        await catalog.PublishAsync(actor,company,branch,immediatePlan,1,ct);
        var immediate=await production.CreateAsync(actor,company,branch,create with {OperationId=Guid.NewGuid(),Referencia="OP.IMEDIATA",RoteiroId=immediatePlan,Quantidade=1},ct);
        var immediateSteps=(await production.DetailsAsync(actor,company,branch,immediate,ct))!.Steps;
        foreach(var step in immediateSteps){await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),immediate,step.Id,""),ct);await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),immediate,step.Id,1,"",step.Sequencia==10?[new(raw,depot,lot,address,2)]:[]),ct);}
        Assert.Empty((await production.DetailsAsync(actor,company,branch,immediate,ct))!.Quality!);
        // A liberação concorrente disputa o saldo livre, sem invadir empenhos de outra OP.
        var balanceBeforeRace=await Balance(raw);var free=balanceBeforeRace.Physical-balanceBeforeRace.Reserved-balanceBeforeRace.Blocked;
        var raceQuantity=decimal.Floor(free/2); // Cada OP requer quase todo o livre.
        async Task<Guid?> Compete(string reference){try{return await production.CreateAsync(actor,company,branch,create with {OperationId=Guid.NewGuid(),Referencia=reference,Quantidade=raceQuantity},ct);}catch(StockInsufficientException){return null;}}
        Guid?[] winners;
        await using(var gate=await owner.BeginTransactionAsync(ct)){
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Raw FOR UPDATE",new {Company=company,Raw=raw},gate);
            var one=Compete("OP.AUTO.1");var two=Compete("OP.AUTO.2");await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);winners=await Task.WhenAll(one,two);
        }
        var winner=Assert.Single(winners,id=>id.HasValue)!.Value;
        await production.CloseAsync(actor,company,branch,new(Guid.NewGuid(),winner,true,"Fim da disputa de liberação"),ct);
        Assert.Equal(balanceBeforeRace,await Balance(raw));

        // Perda integral conclui as próximas etapas sem entrada fictícia ou apontamento zero.
        var totalLoss=await production.CreateAsync(actor,company,branch,create with {OperationId=Guid.NewGuid(),Referencia="OP.PERDA.TOTAL",Quantidade=1},ct);
        var lossSteps=(await production.DetailsAsync(actor,company,branch,totalLoss,ct))!.Steps;
        var beforeTotalLoss=await Balance(product);
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),totalLoss,lossSteps[0].Id,""),ct);
        await production.ReportAsync(actor,company,branch,new(Guid.NewGuid(),totalLoss,lossSteps[0].Id,1,"",[new(raw,depot,lot,address,2)],Perdas:1,MotivoPerda:"Perda integral sintética"),ct);
        await production.StartAsync(actor,company,branch,new(Guid.NewGuid(),totalLoss,lossSteps[1].Id,""),ct);
        Assert.Equal("C",(await production.DetailsAsync(actor,company,branch,totalLoss,ct))!.Order.Estado);
        Assert.Equal(beforeTotalLoss,await Balance(product));

        Assert.Equal(0,await owner.QuerySingleAsync<int>("""
            SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND s.saldo_bloqueado<>
            (SELECT coalesce(sum(q.pendente),0) FROM est.producao_qualidade q JOIN est.movimentos m ON m.empresa_id=q.empresa_id AND m.id=q.movimento_id
             WHERE q.empresa_id=s.empresa_id AND NOT q.estornada AND m.deposito_id=s.deposito_id AND m.produto_id=s.produto_id AND m.lote_id=s.lote_id AND m.endereco_id=s.endereco_id)
            """,new {Company=company}));

        async Task<(decimal Physical,decimal Reserved,decimal Blocked)> Balance(Guid p)
        {
            var b=await owner.QuerySingleAsync<BalanceRow>("SELECT coalesce(sum(saldo_atual),0) AS Physical,coalesce(sum(saldo_reservado),0) AS Reserved,coalesce(sum(saldo_bloqueado),0) AS Blocked FROM est.saldos_estoque WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND produto_id=@Product",new {Company=company,Branch=branch,Product=p});return (b.Physical,b.Reserved,b.Blocked);
        }
    }
    private sealed record BalanceRow(decimal Physical,decimal Reserved,decimal Blocked);
}

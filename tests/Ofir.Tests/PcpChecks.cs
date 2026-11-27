using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Estoque;
namespace Ofir.Tests;
internal static class PcpChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ProductionOrderService orders,ProductionCatalogService catalog,StockMovementService stock,ClaimsPrincipal actor,ClaimsPrincipal reader,Guid company,Guid branch,Guid product,Guid raw,Guid lot,Guid outputLot,Guid depot,Guid address)
    {
        var ct=CancellationToken.None;var pcp=new PcpService(source,new(source),new(source));var day=new DateOnly(2026,11,23);var user=AccessService.ActorId(actor);
        var phase=await catalog.SavePhaseAsync(actor,company,branch,null,"PCP.F","Etapa PCP",true,0,ct,new(true,true,true,false));
        var station=await catalog.SaveStationAsync(actor,company,branch,null,"PCP.P","Posto PCP",true,0,[phase],ct);
        var plan=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Plano PCP",0,[new(raw,2,10)],[new(10,phase,station,user)]),ct,usePhaseSettings:true);await catalog.PublishAsync(actor,company,branch,plan,1,ct);
        await stock.MoveAsync(actor,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,new(depot,raw,lot,address),2000,"Insumo sintético PCP"),ct);
        var demandInput=new DemandInput(null,"PCP.300",product,300,day,1,0);var demand=await pcp.SaveDemandAsync(actor,company,branch,demandInput,ct);
        var small=await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Referencia="PCP.150",Quantidade=150},ct);
        var first=new ScheduleInput(demand,1,plan,[new(10,day)]);var second=new ScheduleInput(small,1,plan,[new(10,day)]);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>pcp.SaveDemandAsync(reader,company,branch,demandInput,ct));
        var other=await owner.QuerySingleAsync<Guid>("SELECT id FROM infra.estabelecimentos WHERE empresa_id=@Company AND id<>@Branch LIMIT 1",new{Company=company,Branch=branch});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>pcp.DemandsAsync(actor,company,other,new(),ct));
        var missing=await pcp.SimulateAsync(actor,company,branch,[first],ct);Assert.False(missing.Completa);Assert.Contains(missing.Pendencias,x=>x.Contains("tempo desconhecido"));Assert.Null(Assert.Single(missing.Dias).Disponivel);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>pcp.SaveScheduleAsync(actor,company,branch,first,0,ct));
        var setup=Assert.Single(await pcp.PlanningSetupAsync(actor,company,branch,plan,ct));Assert.True(setup.Pendente);Assert.False(setup.CalendarioConfigurado);Assert.False(setup.TempoConfigurado);Assert.Contains("Etapa PCP",setup.Fase);Assert.Equal(station,setup.PostoId);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>pcp.PlanningSetupAsync(reader,company,branch,plan,ct));
        Assert.Empty(await pcp.PlanningSetupAsync(actor,company,branch,Guid.NewGuid(),ct));
        var calendar=new CalendarInput("America/Sao_Paulo",true,[new(1,[new(480,720),new(780,1020),new(500,600)])],[]);
        var calendarId=await pcp.SaveCalendarAsync(actor,company,branch,station,0,calendar,ct);
        var time=await pcp.SaveTimeAsync(actor,company,branch,plan,10,0,new(30,1,"U"),ct);
        Assert.False(Assert.Single(await pcp.PlanningSetupAsync(actor,company,branch,plan,ct)).Pendente);
        var scheduleId=await pcp.SaveScheduleAsync(actor,company,branch,first,0,ct);await pcp.SaveScheduleAsync(actor,company,branch,second,0,ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>pcp.SaveScheduleAsync(actor,company,branch,first,0,ct));
        async Task<(decimal Physical,decimal Reserved,int Orders,int Keys)> State()=>await owner.QuerySingleAsync<(decimal,decimal,int,int)>("SELECT (SELECT sum(saldo_atual) FROM est.saldos_estoque WHERE empresa_id=@Company),(SELECT sum(saldo_reservado) FROM est.saldos_estoque WHERE empresa_id=@Company),(SELECT count(*)::int FROM prod.ordens WHERE empresa_id=@Company),(SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE empresa_id=@Company)",new{Company=company});
        var before=await State();var simulation=await pcp.SimulateAsync(actor,company,branch,[first],ct);var load=Assert.Single(simulation.Dias);Assert.Equal(480,load.Disponivel);Assert.Equal(180,load.Comprometido);Assert.Equal(330,load.Selecionado);Assert.Equal(-30,load.Saldo);
        Assert.True(simulation.OrdensNaoProgramadas>0);Assert.False(simulation.Completa);
        var materials=await pcp.MaterialsAsync(actor,company,branch,[first,second],ct);var need=Assert.Single(materials.Materiais);Assert.Equal(900,need.Necessario);Assert.True(need.Disponivel>=2000);Assert.Equal(before,await State());
        await Assert.ThrowsAsync<CatalogValidationException>(()=>pcp.MaterialsAsync(actor,company,branch,[first,first],ct));
        await pcp.SaveCalendarAsync(actor,company,branch,station,1,calendar with{Excecoes=[new(day,[new(480,720),new(780,1020)],[new(540,600)])]},ct);
        var changed=await pcp.SimulateAsync(actor,company,branch,[first],ct);Assert.Equal(420,Assert.Single(changed.Dias).Disponivel);Assert.Contains(changed.Pendencias,x=>x.Contains("calendário revisado"));
        Assert.Equal(calendarId,(await pcp.ScheduleAsync(actor,company,branch,demand,ct))!.Snapshot.Etapas[0].CalendarioId);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>pcp.SaveCalendarAsync(actor,company,branch,station,1,calendar,ct));
        await pcp.SaveTimeAsync(actor,company,branch,plan,10,1,new(0,10,"L",100),ct);
        Assert.Equal(time,(await pcp.ScheduleAsync(actor,company,branch,demand,ct))!.Snapshot.Etapas[0].TempoId);
        var canceled=await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Referencia="PCP.CANCEL"},ct);await pcp.CancelDemandAsync(actor,company,branch,canceled,1,ct);Assert.Equal(before,await State());
        var edit=await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Referencia="PCP.EDIT"},ct);
        await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Id=edit,Referencia="PCP.NEW",Versao=1},ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>pcp.SaveDemandAsync(actor,company,branch,demandInput with{Id=edit,Versao=1},ct));
        var release=new DemandRelease(demand,1,scheduleId,new(Guid.NewGuid(),plan,"PCP.OP",300,depot,address,outputLot));
        // Falha posterior à criação da OP prova a atomicidade de todos os efeitos e da chave.
        await owner.ExecuteAsync("CREATE FUNCTION prod.pcp_fail_link() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.situacao='L' THEN RAISE EXCEPTION 'synthetic rollback' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;CREATE TRIGGER pcp_fail_link BEFORE UPDATE ON prod.demandas FOR EACH ROW EXECUTE FUNCTION prod.pcp_fail_link()");
        await Assert.ThrowsAsync<PostgresException>(()=>orders.ReleaseDemandAsync(actor,company,branch,release,ct));Assert.Equal(before,await State());
        Assert.Equal("A",(await pcp.DemandsAsync(actor,company,branch,new(Id:demand),ct)).Single().Situacao);
        await owner.ExecuteAsync("DROP TRIGGER pcp_fail_link ON prod.demandas;DROP FUNCTION prod.pcp_fail_link()");
        var ids=await Task.WhenAll(orders.ReleaseDemandAsync(actor,company,branch,release,ct),orders.ReleaseDemandAsync(actor,company,branch,release,ct));Assert.Equal(ids[0],ids[1]);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>orders.ReleaseDemandAsync(actor,company,branch,release with{Ordem=release.Ordem with{OperationId=Guid.NewGuid()}},ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>orders.ReleaseDemandAsync(actor,company,branch,release with{Ordem=release.Ordem with{Referencia="DIFFERENT"}},ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.ReleaseDemandAsync(reader,company,branch,release,ct));
        var after=await State();Assert.Equal(before.Physical,after.Physical);Assert.Equal(before.Reserved+600,after.Reserved);Assert.Equal(before.Orders+1,after.Orders);
        var current=await pcp.SimulateAsync(actor,company,branch,[],ct);Assert.Equal(510,Assert.Single(current.Dias).Comprometido); // origem convertida entra uma vez, com cálculo original.
        var insufficient=await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Referencia="PCP.SHORT",Quantidade=100000},ct);
        var insufficientPlan=await pcp.SaveScheduleAsync(actor,company,branch,new(insufficient,1,plan,[new(10,day)]),0,ct);var shortage=new DemandRelease(insufficient,1,insufficientPlan,new(Guid.NewGuid(),plan,"PCP.SHORT.OP",100000,depot,address,outputLot));
        before=await State();await Assert.ThrowsAsync<StockInsufficientException>(()=>orders.ReleaseDemandAsync(actor,company,branch,shortage,ct));Assert.Equal(before,await State());
        var racing=await pcp.SaveDemandAsync(actor,company,branch,demandInput with{Referencia="PCP.RACE",Quantidade=1},ct);
        var racePlan=await pcp.SaveScheduleAsync(actor,company,branch,new(racing,1,plan,[new(10,day)]),0,ct);
        async Task<Guid?> Convert(Guid key){try{return await orders.ReleaseDemandAsync(actor,company,branch,new(racing,1,racePlan,new(key,plan,"PCP.RACE.OP",1,depot,address,outputLot)),ct);}catch(CatalogConflictException){return null;}}
        var race=await Task.WhenAll(Convert(Guid.NewGuid()),Convert(Guid.NewGuid()));Assert.Single(race,x=>x.HasValue);
        Assert.NotNull(await orders.StatusAsync(actor,company,branch,"producao.demanda.liberar",release.Ordem.OperationId,demand,null,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>orders.StatusAsync(actor,company,branch,"producao.demanda.liberar",release.Ordem.OperationId,small,null,ct));
        await Assert.ThrowsAsync<CatalogConflictException>(()=>pcp.SaveTimeAsync(actor,company,branch,plan,10,1,new(0,1,"F"),ct));
        var ordinary=await catalog.SavePhaseAsync(actor,company,branch,null,"PCP.BASIC","Fase repetida sem controles",true,0,ct);
        await catalog.SaveStationAsync(actor,company,branch,station,"PCP.P","Posto PCP",true,1,[phase,ordinary],ct);
        var repeated=await catalog.SavePlanAsync(actor,company,branch,new(null,product,"Ocorrências repetidas",0,[new(raw,1,30)],[new(10,ordinary,station,user),new(20,ordinary,station,user),new(30,phase,station,user)]),ct,usePhaseSettings:true);await catalog.PublishAsync(actor,company,branch,repeated,1,ct);
        await pcp.SaveTimeAsync(actor,company,branch,repeated,10,0,new(0,10,"F"),ct);await pcp.SaveTimeAsync(actor,company,branch,repeated,20,0,new(0,20,"F"),ct);
        Assert.Equal(new[]{10m,20m},(await pcp.TimesAsync(actor,company,branch,repeated,ct)).Select(x=>x.Execucao).ToArray());
        Assert.All((await catalog.PlanAsync(actor,company,branch,repeated,ct))!.Steps.Take(2),x=>Assert.False(x.ControlaQuantidades));
        await using var app=await source.OpenConnectionAsync(ct);foreach(var table in new[]{"prod.calendarios","prod.tempos","prod.programacoes","prod.demanda_historico"})Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync($"DELETE FROM {table}"))).SqlState);
    }
}

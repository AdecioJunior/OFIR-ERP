using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;

namespace Ofir.Tests;
internal static class ProductionChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;var company=Guid.NewGuid();var branch=Guid.NewGuid();var other=Guid.NewGuid();var admin=Guid.NewGuid();var operatorId=Guid.NewGuid();var outsider=Guid.NewGuid();
        string[] permissions=["cadastros.consultar","cadastros.gerir","estoque.consultar","estoque.movimentar","estoque.estornar","producao.consultar","producao.gerir","producao.apontar","producao.estornar"];
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'PROD.TEST','Empresa sintética de produção');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz de produção','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Other,@Company,'F','Filial sem produção','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@Admin,'PROD.ADMIN','Responsável A sintético','unused'),(@Operator,'PROD.OP','Responsável B sintético','unused'),(@Outsider,'PROD.OUT','Sem acesso sintético','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@Admin,@Company,@Branch,@Permissions),(@Operator,@Company,@Branch,ARRAY['producao.consultar','producao.apontar']),(@Outsider,@Company,@Other,ARRAY['producao.consultar']);
            """,new {Company=company,Branch=branch,Other=other,Admin=admin,Operator=operatorId,Outsider=outsider,Permissions=permissions});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(admin);var b=Actor(operatorId);var stranger=Actor(outsider);var access=new AccessService(source);var tx=new ApplicationTransaction(source);var stock=new StockMovementService(source,access,tx);var stockContract=new ProductionStockService();
        var catalog=new ProductionCatalogService(source,access,tx);var production=new ProductionOrderService(source,access,tx,stockContract);var master=new StockCatalogService(source,access,tx);
        var unit=await master.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var raw1=await master.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"MP1","Insumo um",unit,true,0),ct);
        var raw2=await master.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"MP2","Insumo dois",unit,true,0),ct);
        var product=await master.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"PA","Produto fabricado",unit,true,0),ct);
        var lot1=await master.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"L1","Lote insumo um",raw1,false,0),ct);
        var lot2=await master.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"L2","Lote insumo dois",raw2,false,0),ct);
        var outputLot=await master.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"LP","Lote fabricado",product,false,0),ct);
        var depot=await master.SaveAsync(a,company,branch,CatalogKind.Deposito,new(null,"D","Depósito de produção",null,true,0),ct);
        var address=await master.SaveAsync(a,company,branch,CatalogKind.Endereco,new(null,"A","Posição de produção",depot,false,0),ct);
        StockPosition Position(Guid p,Guid l)=>new(depot,p,l,address);
        foreach(var p in new[]{Position(raw1,lot1),Position(raw2,lot2)})await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,p,30,"Saldo sintético para produção"),ct);
        var phase1=await catalog.SavePhaseAsync(a,company,branch,null,"10","Preparar",true,0,ct);var phase2=await catalog.SavePhaseAsync(a,company,branch,null,"20","Montar",true,0,ct);var phase3=await catalog.SavePhaseAsync(a,company,branch,null,"30","Conferir",true,0,ct);
        var station=await catalog.SaveStationAsync(a,company,branch,null,"P1","Bancada da matriz",true,0,[phase1,phase2,phase3],ct);
        Assert.Single(await catalog.StationsAsync(a,company,branch,ct));
        var planInput=new PlanInput(null,product,"Processo sintético",0,[new(raw1,2),new(raw2,3)],[new(10,phase1,station,admin),new(20,phase2,station,operatorId),new(30,phase3,station,admin)]);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SavePlanAsync(b,company,branch,planInput,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SavePlanAsync(a,company,branch,planInput with {Etapas=[new(10,phase1,station,admin),new(10,phase2,station,admin)]},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SavePlanAsync(a,company,branch,planInput with {Insumos=[new(product,1)]},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SavePlanAsync(a,company,branch,planInput with {Etapas=[new(10,phase1,station,outsider)]},ct));
        var plan=await catalog.SavePlanAsync(a,company,branch,planInput,ct);await catalog.PublishAsync(a,company,branch,plan,1,ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>catalog.SavePlanAsync(a,company,branch,planInput with {Id=plan,Versao=2},ct));
        var command=new OrderInput(Guid.NewGuid(),plan,"OP.TEST",5,depot,address,outputLot);
        var ids=await Task.WhenAll(production.CreateAsync(a,company,branch,command,ct),production.CreateAsync(a,company,branch,command,ct));Assert.Equal(ids[0],ids[1]);var id=ids[0];
        async Task<OrderDetail> Detail()=> (await production.DetailsAsync(a,company,branch,id,ct))!;
        async Task<decimal> Balance(Guid p)=>await owner.QuerySingleAsync<decimal>("SELECT coalesce(sum(saldo_atual),0) FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product",new {Company=company,Product=p});
        var detail=await Detail();Assert.Equal(3,detail.Steps.Count);Assert.Equal(0m,await Balance(product));
        var dashboard=Assert.Single(await production.DashboardAsync(a,company,branch,false,ct));Assert.Equal(id,dashboard.Id);Assert.Equal(0m,dashboard.Progresso);Assert.Equal(detail.Steps[0].Id,dashboard.EtapaId);
        Assert.Single(await production.DashboardAsync(a,company,branch,true,ct));Assert.Empty(await production.DashboardAsync(b,company,branch,true,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.DashboardAsync(stranger,company,branch,false,ct));Assert.Empty(await production.DashboardAsync(stranger,company,other,false,ct));
        await catalog.SavePhaseAsync(a,company,branch,phase1,"10","Preparação renomeada",true,1,ct);Assert.Contains("Preparar",(await Detail()).Steps[0].FaseDescricao);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.DetailsAsync(stranger,company,branch,id,ct));Assert.Null(await production.DetailsAsync(stranger,company,other,id,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.CreateAsync(a,company,other,command,ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>production.CreateAsync(a,company,branch,command with {Quantidade=6},ct));
        var steps=detail.Steps;
        await production.AssignAsync(a,company,branch,id,steps[0].Id,operatorId,1,ct);
        Assert.Empty(await production.DashboardAsync(a,company,branch,true,ct));Assert.Single(await production.DashboardAsync(b,company,branch,true,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.StartAsync(a,company,branch,new(Guid.NewGuid(),id,steps[0].Id,"Responsável alterado"),ct));
        await production.AssignAsync(a,company,branch,id,steps[0].Id,admin,2,ct);
        Assert.Equal(2,(await Detail()).PhaseEvents!.Count);
        PhaseCommand Start(Guid s)=>new(Guid.NewGuid(),id,s,"Início sintético");
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.StartAsync(b,company,branch,Start(steps[1].Id),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.StartAsync(a,company,branch,Start(steps[1].Id),ct));
        var start=Start(steps[0].Id) with {Motivo=""};var started=await production.StartAsync(a,company,branch,start,ct);Assert.Equal(started,await production.StartAsync(a,company,branch,start,ct));
        var firstReport=new ReportInput(Guid.NewGuid(),id,steps[0].Id,2,"",[]);var first=await production.ReportAsync(a,company,branch,firstReport,ct);Assert.Equal(first,await production.ReportAsync(a,company,branch,firstReport with {Quantidade=2.000000m},ct));
        Assert.InRange(Assert.Single(await production.DashboardAsync(a,company,branch,false,ct)).Progresso,13.33m,13.34m);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.StartAsync(b,company,branch,Start(steps[1].Id),ct));
        await production.ReportAsync(a,company,branch,firstReport with {OperationId=Guid.NewGuid(),Quantidade=3},ct);
        Assert.Equal(30m,await Balance(raw1));Assert.Equal(0m,await Balance(product));
        await production.StartAsync(b,company,branch,Start(steps[1].Id),ct);
        await production.ReportAsync(b,company,branch,new(Guid.NewGuid(),id,steps[1].Id,5,"Fase intermediária",[]),ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReverseAsync(a,company,branch,new(Guid.NewGuid(),id,first,"Estorno anterior bloqueado"),ct));
        await production.StartAsync(a,company,branch,Start(steps[2].Id),ct);
        var report=new ReportInput(Guid.NewGuid(),id,steps[2].Id,2,"Produto confirmado",[new(raw1,depot,lot1,address),new(raw2,depot,lot2,address)]);
        await using(var gate=await owner.BeginTransactionAsync(ct)){
            await owner.ExecuteAsync("UPDATE est.lotes SET situacao_qualidade='B' WHERE id=@Id",new {Id=lot1},gate);
            var waiting=production.ReportAsync(a,company,branch,report,ct);
            await StockMovementChecks.WaitForBlockedAsync(owner,gate,1);await gate.CommitAsync(ct);
            await Assert.ThrowsAsync<CatalogValidationException>(()=>waiting);
        }
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(a,company,branch,report,ct));Assert.Equal(0m,await Balance(product));
        await owner.ExecuteAsync("UPDATE est.lotes SET situacao_qualidade='L',validade=current_date-1 WHERE id=@Id",new {Id=lot1});
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReportAsync(a,company,branch,report,ct));await owner.ExecuteAsync("UPDATE est.lotes SET validade=NULL WHERE id=@Id",new {Id=lot1});
        await owner.ExecuteAsync("""
            CREATE FUNCTION prod.test_fail_report() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.tipo='ProducaoConfirmada' AND EXISTS(SELECT 1 FROM prod.apontamentos WHERE id=(NEW.dados->>'EventId')::uuid AND motivo='FAIL.PROD') THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_fail_report BEFORE INSERT ON prod.outbox FOR EACH ROW EXECUTE FUNCTION prod.test_fail_report();
            """);
        var failure=report with {Motivo="FAIL.PROD"};await Assert.ThrowsAsync<PostgresException>(()=>production.ReportAsync(a,company,branch,failure,ct));
        Assert.Null(await production.StatusAsync(a,company,branch,"producao.apontar",failure.OperationId,id,steps[2].Id,ct));
        Assert.Equal(30m,await Balance(raw1));Assert.Equal(30m,await Balance(raw2));Assert.Equal(0m,await Balance(product));Assert.Empty((await Detail()).Genealogy);Assert.Equal(0m,(await Detail()).Steps.Last().Apontada);
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Id",new {Id=failure.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_fail_report ON prod.outbox;DROP FUNCTION prod.test_fail_report()");
        var confirmed=await production.ReportAsync(a,company,branch,failure,ct);Assert.Equal(confirmed,await production.ReportAsync(a,company,branch,failure,ct));
        Assert.Equal((26m,24m,2m),(await Balance(raw1),await Balance(raw2),await Balance(product)));Assert.Equal(2,(await Detail()).Genealogy.Count);
        var stockMovement=await owner.QuerySingleAsync<Guid>("SELECT id FROM est.movimentos WHERE empresa_id=@Company AND producao_id=@Report AND tipo='E'",new {Company=company,Report=confirmed});
        await Assert.ThrowsAsync<CatalogValidationException>(()=>new StockReversalService(source,access,tx).ReverseAsync(a,company,branch,new(Guid.NewGuid(),stockMovement,1,"Estorno isolado proibido"),ct));
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>production.ReportAsync(a,company,branch,failure with {Quantidade=1},ct));
        var rest=report with {OperationId=Guid.NewGuid(),Quantidade=2};
        async Task<bool> Compete(){try{await production.ReportAsync(a,company,branch,rest with {OperationId=Guid.NewGuid()},ct);return true;}catch(CatalogValidationException){return false;}}
        await using(var gate=await owner.BeginTransactionAsync(ct)){
            await owner.ExecuteAsync("SELECT 1 FROM prod.ordens WHERE id=@Id FOR UPDATE",new {Id=id},gate);
            var firstAttempt=Compete();var secondAttempt=Compete();await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);
            Assert.Single(await Task.WhenAll(firstAttempt,secondAttempt),ok=>ok);
        }
        Assert.Equal(4m,(await Detail()).Steps.Last().Apontada);
        var last=await production.ReportAsync(a,company,branch,report with {OperationId=Guid.NewGuid(),Quantidade=1},ct);Assert.Equal("C",(await Detail()).Order.Estado);
        var reverse=new ReverseProductionInput(Guid.NewGuid(),id,last,"Correção do apontamento");
        await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Saida,Position(product,outputLot),5,"Consumo sintético posterior"),ct);
        await Assert.ThrowsAsync<StockInsufficientException>(()=>production.ReverseAsync(a,company,branch,reverse,ct));Assert.Equal("C",(await Detail()).Order.Estado);
        await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,Position(product,outputLot),5,"Reposição sintética"),ct);
        var reversed=await production.ReverseAsync(a,company,branch,reverse,ct);Assert.Equal(reversed,await production.ReverseAsync(a,company,branch,reverse,ct));Assert.Equal("E",(await Detail()).Order.Estado);Assert.Equal(4m,await Balance(product));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.ReverseAsync(a,company,branch,reverse with {OperationId=Guid.NewGuid()},ct));
        var simple=await catalog.SavePlanAsync(a,company,branch,planInput with {Insumos=[new(raw1,20)],Etapas=[new(10,phase1,station,admin)]},ct);await catalog.PublishAsync(a,company,branch,simple,1,ct);
        var races=new List<(Guid Order,Guid Step)>();
        foreach(var reference in new[]{"OP.RACE.1","OP.RACE.2"}){
            var op=await production.CreateAsync(a,company,branch,command with {OperationId=Guid.NewGuid(),RoteiroId=simple,Referencia=reference,Quantidade=1},ct);
            var stage=(await production.DetailsAsync(a,company,branch,op,ct))!.Steps.Single();await production.StartAsync(a,company,branch,new(Guid.NewGuid(),op,stage.Id,"Início para disputa"),ct);races.Add((op,stage.Id));
        }
        async Task<bool> Take((Guid Order,Guid Step) op){try{await production.ReportAsync(a,company,branch,new(Guid.NewGuid(),op.Order,op.Step,1,"Disputa de insumo",[new(raw1,depot,lot1,address)]),ct);return true;}catch(StockInsufficientException){return false;}}
        await using(var gate=await owner.BeginTransactionAsync(ct)){
            await owner.ExecuteAsync("SELECT 1 FROM est.saldos_estoque WHERE empresa_id=@Company AND produto_id=@Product FOR UPDATE",new {Company=company,Product=raw1},gate);
            var one=Take(races[0]);var two=Take(races[1]);await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);await gate.CommitAsync(ct);Assert.Single(await Task.WhenAll(one,two),ok=>ok);
        }
        Assert.Equal(2m,await Balance(raw1));
        await ProductionConsumptionChecks.VerifyAsync(owner,production,catalog,stock,a,b,company,branch,phase1,station,product,raw1,lot1,outputLot,depot,address);
        await ProductionFlowChecks.VerifyAsync(owner,production,catalog,stock,a,b,company,branch,product,raw1,lot1,outputLot,depot,address);
        await PcpChecks.VerifyAsync(owner,source,production,catalog,stock,a,b,company,branch,product,raw1,lot1,outputLot,depot,address);
        await PurchaseChecks.VerifyAsync(owner,source,a,b,company,branch,other,raw1,lot1,depot,address);
        await ResilienceChecks.VerifyAsync(owner,source,production,a,company,branch,failure,confirmed);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'producao.apontar') WHERE usuario_id=@User",new {User=admin});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ReportAsync(a,company,branch,failure,ct));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND s.saldo_atual<>(SELECT coalesce(sum(CASE m.tipo WHEN 'E' THEN m.quantidade ELSE -m.quantidade END),0) FROM est.movimentos m WHERE m.empresa_id=s.empresa_id AND m.deposito_id=s.deposito_id AND m.produto_id=s.produto_id AND m.lote_id=s.lote_id AND m.endereco_id=s.endereco_id)",new {Company=company}));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.saldos_estoque s WHERE s.empresa_id=@Company AND s.saldo_reservado<>(SELECT coalesce(sum(r.aberta),0) FROM est.empenhos_producao r WHERE r.empresa_id=s.empresa_id AND r.deposito_id=s.deposito_id AND r.produto_id=s.produto_id AND r.lote_id=s.lote_id AND r.endereco_id=s.endereco_id)",new {Company=company}));
        await using var app=await source.OpenConnectionAsync(ct);foreach(var sql in new[]{"UPDATE prod.apontamentos SET quantidade=1","DELETE FROM prod.genealogia","UPDATE prod.outbox SET dados='{}'::jsonb","UPDATE prod.ordens SET produto_descricao='Alterado'","UPDATE prod.apontamento_insumos SET realizado=0","DELETE FROM est.empenhos_producao","UPDATE est.empenho_producao_eventos SET quantidade=1","UPDATE est.producao_qualidade_eventos SET quantidade=1","DELETE FROM est.producao_qualidade","UPDATE prod.ordem_encerramentos SET motivo='Alterado'","UPDATE prod.ordem_etapas SET exige_qualidade=false"})Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql))).SqlState);
    }
}

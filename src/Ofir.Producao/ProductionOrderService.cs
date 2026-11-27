using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed partial class ProductionOrderService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions,ProductionStockService stock)
{
    public Task<Guid> CreateAsync(ClaimsPrincipal actor,Guid company,Guid branch,OrderInput input,CancellationToken ct)
    {
        var quantity=ProductionRules.Quantity(input.Quantidade);var reference=ProductionRules.Text(input.Referencia,80,"referência da ordem");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.RoteiroId,Reference=reference,Quantity=quantity,input.DepositoId,input.EnderecoId,input.LoteId});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.ordem.liberar",input.OperationId,hash,
            async(s,token)=>{
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id)",new {Company=company,Branch=branch,Id=input.RoteiroId},s.Transaction,cancellationToken:token)))throw new AccessDeniedException();
            },async(s,id,token)=>{
                await CreateInSessionAsync(s,actor,company,branch,input,quantity,reference,id,token);
            },ct);
    }
    // O chamador possui a transação; ambos os fluxos usam este núcleo.
    internal async Task CreateInSessionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,OrderInput input,decimal quantity,string reference,Guid id,CancellationToken token)
    {
                var plan=await s.Connection.QuerySingleOrDefaultAsync<PlanForOrder>(new CommandDefinition("SELECT produto_id AS Product,unidade_produto_id AS Unit,numero,descricao,modelo_consumo AS ModeloConsumo FROM prod.roteiros WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND situacao='L' FOR SHARE",new {Company=company,Branch=branch,Id=input.RoteiroId},s.Transaction,cancellationToken:token));
                if(plan is null)throw new CatalogValidationException("Selecione uma versão liberada do roteiro desta unidade.");
                var output=await stock.ResolveAsync(s,company,branch,new(input.DepositoId,plan.Product,input.LoteId,input.EnderecoId),token);if(output.UnidadeId!=plan.Unit)throw new CatalogValidationException("A unidade base mudou depois da liberação do roteiro. Prepare uma nova versão.");if(!output.Active)throw new CatalogValidationException("A posição de entrada do produto deve estar ativa.");
                var steps=(await s.Connection.QueryAsync<StepInput>(new CommandDefinition("SELECT sequencia,fase_id AS FaseId,posto_id AS PostoId,responsavel_id AS ResponsavelId FROM prod.roteiro_etapas WHERE empresa_id=@Company AND roteiro_id=@Id ORDER BY sequencia",new {Company=company,Id=input.RoteiroId},s.Transaction,cancellationToken:token))).AsList();
                if(steps.Count==0)throw new CatalogValidationException("Roteiro sem etapas.");
                foreach(var e in steps)await ProductionCatalogService.ValidateStepAsync(s,company,branch,e,token);
                var components=(await s.Connection.QueryAsync<ComponentForStock>(new CommandDefinition("SELECT produto_id AS Product,unidade_id AS Unit,por_unidade AS Factor,sequencia FROM prod.roteiro_insumos WHERE empresa_id=@Company AND roteiro_id=@Id ORDER BY produto_id",new {Company=company,Id=input.RoteiroId},s.Transaction,cancellationToken:token))).AsList();
                if(components.Count==0)throw new CatalogValidationException("Roteiro sem composição.");
                foreach(var component in components){var unit=await ProductionCatalogService.ValidateProductAsync(s,company,component.Product,token);if(unit!=component.Unit)throw new CatalogValidationException("A unidade base de um insumo mudou. Prepare uma nova versão do roteiro.");Multiply(component.Factor,quantity);}
                var args=new {Id=id,Company=company,Branch=branch,Plan=input.RoteiroId,Reference=reference,Quantity=quantity,Product=output.ProdutoId,Lot=output.LoteId,Unit=output.UnidadeId,Depot=output.DepositoId,Address=output.EnderecoId,Mode=plan.ModeloConsumo,Description=$"v{plan.Numero} — {plan.Descricao}"};
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO prod.ordens(id,empresa_id,estabelecimento_id,roteiro_id,referencia,produto_id,lote_id,unidade_id,deposito_id,endereco_id,produto_descricao,roteiro_descricao,quantidade,modelo_consumo)
                    SELECT @Id,@Company,@Branch,@Plan,@Reference,@Product,@Lot,@Unit,@Depot,@Address,p.codigo||' — '||p.nome,@Description,@Quantity,@Mode FROM est.produtos p WHERE p.empresa_id=@Company AND p.id=@Product;
                    INSERT INTO prod.ordem_etapas(id,empresa_id,estabelecimento_id,ordem_id,sequencia,fase_id,posto_id,fase_descricao,posto_descricao,responsavel_id,exige_consumo,controla_quantidades,gera_entrada,exige_qualidade)
                    SELECT gen_random_uuid(),e.empresa_id,@Branch,@Id,e.sequencia,e.fase_id,e.posto_id,f.codigo||' — '||f.nome,p.codigo||' — '||p.nome,e.responsavel_id,e.exige_consumo,e.controla_quantidades,e.gera_entrada,e.exige_qualidade FROM prod.roteiro_etapas e JOIN prod.fases f ON f.empresa_id=e.empresa_id AND f.id=e.fase_id JOIN prod.postos p ON p.empresa_id=e.empresa_id AND p.id=e.posto_id WHERE e.empresa_id=@Company AND e.roteiro_id=@Plan;
                    INSERT INTO prod.ordem_insumos(empresa_id,ordem_id,produto_id,unidade_id,produto_descricao,por_unidade,sequencia)
                    SELECT i.empresa_id,@Id,i.produto_id,i.unidade_id,p.codigo||' — '||p.nome,i.por_unidade,i.sequencia FROM prod.roteiro_insumos i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id WHERE i.empresa_id=@Company AND i.roteiro_id=@Plan;
                    """,args,s.Transaction,cancellationToken:token));
                if(plan.ModeloConsumo==3) {
                    var orderSteps=(await s.Connection.QueryAsync<StepAllocation>(new CommandDefinition("SELECT id,sequencia FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order ORDER BY sequencia",new {Company=company,Order=id},s.Transaction,cancellationToken:token))).AsList();
                    await stock.AllocateOrderAsync(s,actor,company,branch,id,components.Select(c=>new ProductionMaterialRequirement(orderSteps.Single(e=>e.Sequencia==c.Sequencia).Id,c.Product,c.Unit,Multiply(c.Factor,quantity))).ToArray(),token);
                }
                await OutboxAsync(s,company,branch,id,"OrdemLiberada",id,token);
    }
    private sealed record StepAllocation(Guid Id,int Sequencia);
    private sealed record PlanForOrder(Guid Product,Guid Unit,int Numero,string Descricao,int ModeloConsumo);
    public Task<Guid> StartAsync(ClaimsPrincipal actor,Guid company,Guid branch,PhaseCommand input,CancellationToken ct)
    {
        var reason=ProductionRules.Observations(input.Motivo);var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.apontar","producao.etapa.iniciar",input.OperationId,hash,
            (s,t)=>AuthorizeStepAsync(s,actor,company,branch,input.OrdemId,input.EtapaId,t),async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);var step=await StepAsync(s,company,order.Id,input.EtapaId,token);
                if(step.ResponsavelId!=AccessService.ActorId(actor))throw new AccessDeniedException();
                await RequirePreviousAsync(s,company,order.Id,step.Sequencia,token);
                if(order.Estado is "C" or "X" or "F" || step.Estado!="P")throw new CatalogValidationException("A fase já foi iniciada ou a ordem foi concluída.");
                if(order.ModeloConsumo==3 && await TargetAsync(s,company,order,step.Sequencia,token)==0) {
                    await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordem_etapas SET estado='C',versao=versao+1,iniciada_utc=clock_timestamp(),concluida_utc=clock_timestamp() WHERE empresa_id=@Company AND id=@Step",new {Company=company,Step=step.Id},s.Transaction,cancellationToken:token));
                    var final=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT NOT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND estado<>'C')",new {Company=company,Order=order.Id},s.Transaction,cancellationToken:token));
                    if(final)await stock.ReleaseOrderAsync(s,actor,company,branch,order.Id,null,"Conclusão sem saldo após perdas integrais",token);
                    await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordens SET estado=@State,versao=versao+1 WHERE empresa_id=@Company AND id=@Order",new {Company=company,Order=order.Id,State=final?"C":"E"},s.Transaction,cancellationToken:token));
                    await PhaseEventAsync(s,actor,company,branch,order.Id,step.Id,id,"I",step.ResponsavelId,"Etapa concluída sem saldo após perdas integrais",token);
                    await OutboxAsync(s,company,branch,order.Id,"FaseSemSaldoConcluida",id,token);return;
                }
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordem_etapas SET estado='E',versao=versao+1,iniciada_utc=clock_timestamp() WHERE empresa_id=@Company AND id=@Id; UPDATE prod.ordens SET estado='E',versao=versao+1 WHERE empresa_id=@Company AND id=@Order",new {Company=company,Id=step.Id,Order=order.Id},s.Transaction,cancellationToken:token));
                await PhaseEventAsync(s,actor,company,branch,order.Id,step.Id,id,"I",step.ResponsavelId,reason,token);
                await OutboxAsync(s,company,branch,order.Id,"FaseIniciada",id,token);
            },ct);
    }
    public Task<Guid> AssignAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid orderId,Guid stepId,Guid person,long version,CancellationToken ct)=>transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.etapa.responsavel",async(s,token)=>{
        var order=await LockOrderAsync(s,company,branch,orderId,token);if(order.Estado is "C" or "X" or "F")throw new CatalogValidationException("A ordem está encerrada.");var step=await StepAsync(s,company,orderId,stepId,token);
        await ProductionCatalogService.ValidateStepAsync(s,company,branch,new(step.Sequencia,step.FaseId,step.PostoId,person),token);
        if(step.Estado!="P" || step.Versao!=version)throw new CatalogConflictException();
        await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordem_etapas SET responsavel_id=@Person,versao=versao+1 WHERE empresa_id=@Company AND id=@Id",new {Person=person,Company=company,Id=stepId},s.Transaction,cancellationToken:token));await PhaseEventAsync(s,actor,company,branch,orderId,stepId,Guid.NewGuid(),"R",person,"Alteração do responsável planejado",token);return stepId;
    },ct,new AuditMetadata(TargetId:stepId,ParentId:person,Version:version));
    public Task<Guid> ReserveAsync(ClaimsPrincipal actor,Guid company,Guid branch,CommitmentInput input,CancellationToken ct)
    {
        var reason=ProductionRules.Text(input.Motivo,300,"motivo do empenho");
        if(input.Materials.Count is <1 or >100 || input.Materials.Select(m=>m.ProdutoId).Distinct().Count()!=input.Materials.Count)throw new CatalogValidationException("Informe os insumos sem duplicidade.");
        var materials=input.Materials.Select(m=>m with {Quantidade=m.Quantidade is null?throw new CatalogValidationException("Informe a quantidade a empenhar."):m.Quantidade==0?0:ProductionRules.Quantity(m.Quantidade.Value)}).OrderBy(m=>m.ProdutoId).ToArray();
        if(!materials.Any(m=>m.Quantidade>0))throw new CatalogValidationException("Informe ao menos uma quantidade positiva para empenhar.");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Materials=materials,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.empenhar",input.OperationId,hash,
            (s,t)=>AuthorizeOrderStepAsync(s,company,branch,input.OrdemId,input.EtapaId,t),async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);var step=await StepAsync(s,company,order.Id,input.EtapaId,token);
                if(order.ModeloConsumo<2 || step.Estado=="C" || order.Estado is "C" or "X" or "F")throw new CatalogValidationException("Empenho disponível em fases abertas de ordens com consumo por etapa.");
                var components=(await s.Connection.QueryAsync<ComponentForStock>(new CommandDefinition("SELECT produto_id AS Product,unidade_id AS Unit,por_unidade AS Factor,sequencia FROM prod.ordem_insumos WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia=@Sequence",new {Company=company,Order=order.Id,Sequence=step.Sequencia},s.Transaction,cancellationToken:token))).AsList();
                var effects=new List<ProductionStockEffect>();
                foreach(var m in materials){var component=components.SingleOrDefault(c=>c.Product==m.ProdutoId)??throw new CatalogValidationException("O insumo não pertence a esta etapa da ordem.");if(m.Quantidade>0)effects.Add(new(new(m.DepositoId,m.ProdutoId,m.LoteId,m.EnderecoId),m.Quantidade.Value,UnitId:component.Unit));}
                await stock.ReserveAsync(s,actor,company,branch,order.Id,step.Id,effects,reason,token);await OutboxAsync(s,company,branch,order.Id,"MateriaisEmpenhados",id,token);
            },ct);
    }
    public Task<Guid> ReleaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,PhaseCommand input,CancellationToken ct)
    {
        var reason=ProductionRules.Text(input.Motivo,300,"motivo da liberação");var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.empenho.liberar",input.OperationId,hash,
            (s,t)=>AuthorizeOrderStepAsync(s,company,branch,input.OrdemId,input.EtapaId,t),async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);if(order.Estado is "X" or "F")throw new CatalogValidationException("A ordem está encerrada.");await stock.ReleaseCommitmentsAsync(s,actor,company,branch,input.OrdemId,input.EtapaId,reason,token);await OutboxAsync(s,company,branch,input.OrdemId,"EmpenhosLiberados",id,token);
            },ct);
    }
    private static async Task AuthorizeOrderStepAsync(DbSession s,Guid company,Guid branch,Guid order,Guid step,CancellationToken ct)
    {
        if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND ordem_id=@Order AND id=@Step)",new {Company=company,Branch=branch,Order=order,Step=step},s.Transaction,cancellationToken:ct)))throw new AccessDeniedException();
    }
    public Task<Guid> ReportAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReportInput input,CancellationToken ct)
        =>ReportCoreAsync(actor,company,branch,input,false,ct);
    public Task<Guid> CompletePhaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,PhaseCommand input,CancellationToken ct)
        =>ReportCoreAsync(actor,company,branch,new(input.OperationId,input.OrdemId,input.EtapaId,0,input.Motivo,[]),true,ct);
    private Task<Guid> ReportCoreAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReportInput input,bool completeBasic,CancellationToken ct)
    {
        var quantity=completeBasic?0:ProductionRules.Quantity(input.Quantidade);var reason=ProductionRules.Observations(input.Motivo);
        var loss=input.Perdas==0?0:ProductionRules.Quantity(input.Perdas);var lossReason=ProductionRules.Observations(input.MotivoPerda);
        if(Ofir.Domain.ProductionQuantities.Approved(quantity,loss,lossReason).Error is {} lossError)throw new CatalogValidationException(lossError.Message);
        var stockReason=reason.Length==0?"Apontamento de produção":reason;
        if(input.Materials.Count>100 || input.Materials.Select(m=>m.ProdutoId).Distinct().Count()!=input.Materials.Count)throw new CatalogValidationException("Informe uma posição por componente, sem duplicidade.");
        var materials=input.Materials.Select(m=>m with {Quantidade=m.Quantidade is null?null:m.Quantidade==0?0:ProductionRules.Quantity(m.Quantidade.Value)}).OrderBy(m=>m.ProdutoId).ToArray();
        var hash=materials.All(m=>m.Quantidade is null) && !input.LiberarRestante?ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Quantity=quantity,Reason=reason,Materials=materials.Select(m=>new {m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId}).ToArray()}):ProductionRules.Hash(new {Version=2,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Quantity=quantity,Reason=reason,Materials=materials,input.LiberarRestante});
        if(loss>0 || lossReason.Length>0)hash=ProductionRules.Hash(new {Version=3,Company=company,Branch=branch,input.OrdemId,input.EtapaId,Quantity=quantity,Reason=reason,Materials=materials,input.LiberarRestante,Loss=loss,LossReason=lossReason});
        if(completeBasic)hash=ProductionRules.Hash(new {Version=4,Company=company,Branch=branch,input.OrdemId,input.EtapaId,CompletePhase=true,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.apontar","producao.apontar",input.OperationId,hash,
            (s,t)=>AuthorizeStepAsync(s,actor,company,branch,input.OrdemId,input.EtapaId,t),async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);var step=await StepAsync(s,company,order.Id,input.EtapaId,token);
                if(step.ResponsavelId!=AccessService.ActorId(actor))throw new AccessDeniedException();
                await RequirePreviousAsync(s,company,order.Id,step.Sequencia,token);
                var target=await TargetAsync(s,company,order,step.Sequencia,token);
                var basic=order.ModeloConsumo==3 && !step.ExigeConsumo && !step.ControlaQuantidades && !step.GeraEntrada && !step.ExigeQualidade;
                if(basic!=completeBasic)throw new CatalogValidationException(basic?"Esta fase não exige quantidade. Use Concluir fase.":"Esta fase exige apontamento de quantidade conforme seus controles.");
                // O saldo segue para a próxima etapa sem atribuir uma medição ao operador.
                if(completeBasic)quantity=ProductionRules.Quantity(target-step.Apontada);
                if(loss>0 && (order.ModeloConsumo!=3 || !step.ControlaQuantidades))throw new CatalogValidationException("Esta fase não controla perdas/refugos.");
                if(step.Estado!="E" || order.Estado is "C" or "X" or "F" || step.Apontada>target-quantity)throw new CatalogValidationException("Inicie a fase disponível e informe quantidade até o restante planejado.");
                var final=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT NOT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia>@Sequence)",new {Company=company,Order=order.Id,Sequence=step.Sequencia},s.Transaction,cancellationToken:token));
                var components=(await s.Connection.QueryAsync<ComponentForStock>(new CommandDefinition("SELECT produto_id AS Product,unidade_id AS Unit,por_unidade AS Factor,sequencia FROM prod.ordem_insumos WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia=@Sequence ORDER BY produto_id",new {Company=company,Order=order.Id,Sequence=step.Sequencia},s.Transaction,cancellationToken:token))).AsList();
                if(!components.Select(c=>c.Product).Order().SequenceEqual(materials.Select(m=>m.ProdutoId).Order()))throw new CatalogValidationException("Informe todos e somente os insumos previstos para esta etapa.");
                var effects=new List<ProductionStockEffect>();
                foreach(var component in components) {
                    var m=materials.Single(m=>m.ProdutoId==component.Product);var planned=Multiply(component.Factor,quantity);
                    var actual=order.ModeloConsumo==1?planned:m.Quantidade??planned;
                    if(order.ModeloConsumo>=2 && actual!=planned && reason.Length==0)throw new CatalogValidationException("Explique nas observações a diferença entre o consumo previsto e o realizado.");
                    if(order.ModeloConsumo==1 && m.Quantidade is {} entered && entered!=planned)throw new CatalogValidationException("Esta ordem preserva o modelo anterior de consumo proporcional na fase final.");
                    if(actual>0)effects.Add(new(new(m.DepositoId,m.ProdutoId,m.LoteId,m.EnderecoId),-actual,UnitId:component.Unit));
                }
                var generates=order.ModeloConsumo==3?step.GeraEntrada:final;
                if(generates && quantity>loss)effects.Add(new(new(order.DepositoId,order.ProdutoId,order.LoteId,order.EnderecoId),quantity-loss,UnitId:order.UnidadeId));
                var args=new {Id=id,Company=company,Branch=branch,Order=order.Id,Step=step.Id,Quantity=quantity,Reason=reason,Actor=AccessService.ActorId(actor),Key=input.OperationId,Approved=quantity-loss,Loss=loss,LossReason=lossReason};
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.apontamentos(id,empresa_id,estabelecimento_id,ordem_id,etapa_id,quantidade,motivo,usuario_id,operacao_id,aprovada,perdas,motivo_perda) VALUES(@Id,@Company,@Branch,@Order,@Step,@Quantity,@Reason,@Actor,@Key,@Approved,@Loss,@LossReason)",args,s.Transaction,cancellationToken:token));
                if(order.ModeloConsumo>=2) {
                    foreach(var component in components) {
                        var material=materials.Single(m=>m.ProdutoId==component.Product);var planned=Multiply(component.Factor,quantity);
                        await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.apontamento_insumos(empresa_id,apontamento_id,produto_id,previsto,realizado) VALUES(@Company,@Report,@Product,@Planned,@Actual)",new {Company=company,Report=id,Product=component.Product,Planned=planned,Actual=material.Quantidade??planned},s.Transaction,cancellationToken:token));
                    }
                    await stock.ConsumeCommitmentsAsync(s,actor,company,branch,order.Id,step.Id,id,effects,step.Apontada+quantity==target,order.ModeloConsumo==3 || input.LiberarRestante,stockReason,token);
                }
                if(effects.Count>0) {
                    var movements=await stock.ApplyAsync(s,actor,company,branch,id,effects,stockReason,false,token);
                    if(order.ModeloConsumo==3 && step.ExigeQualidade)foreach(var outputMovement in movements.Where(m=>m.Quantity>0))await stock.BlockProductionAsync(s,actor,company,branch,id,outputMovement,token);
                    foreach(var m in movements.Where(m=>m.Quantity<0))await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO prod.genealogia(empresa_id,apontamento_id,movimento_id,produto_insumo_id,lote_insumo_id,produto_gerado_id,lote_gerado_id,quantidade_consumida,unidade_id)
                        VALUES(@Company,@Report,@Movement,@Product,@Lot,@OutputProduct,@OutputLot,@Quantity,@Unit)
                        """,new {Company=company,Report=id,Movement=m.Id,Product=m.ProdutoId,Lot=m.LoteId,OutputProduct=order.ProdutoId,OutputLot=order.LoteId,Quantity=-m.Quantity,Unit=m.UnidadeId},s.Transaction,cancellationToken:token));
                }
                var complete=step.Apontada+quantity==target;
                if(order.ModeloConsumo==3 && final && complete)await stock.ReleaseOrderAsync(s,actor,company,branch,order.Id,id,stockReason,token);
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordem_etapas SET apontada=apontada+@Quantity,aprovada=aprovada+@Approved,perdas=perdas+@Loss,estado=@State,versao=versao+1,concluida_utc=CASE WHEN @Complete THEN clock_timestamp() ELSE NULL END WHERE empresa_id=@Company AND id=@Step; UPDATE prod.ordens SET estado=@OrderState,versao=versao+1 WHERE empresa_id=@Company AND id=@Order",new {Company=company,Quantity=quantity,Approved=quantity-loss,Loss=loss,State=complete?"C":"E",Complete=complete,Step=step.Id,Order=order.Id,OrderState=final && complete?"C":"E"},s.Transaction,cancellationToken:token));
                await OutboxAsync(s,company,branch,order.Id,final?"ProducaoConfirmada":"FaseApontada",id,token);
            },ct);
    }
    private sealed record ComponentForStock(Guid Product,Guid Unit,decimal Factor,int Sequencia);
    public Task<Guid> ReverseAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReverseProductionInput input,CancellationToken ct)
    {
        var reason=ProductionRules.Text(input.Motivo,300,"motivo do estorno");
        var hash=ProductionRules.Hash(new {Version=1,Company=company,Branch=branch,input.OrdemId,input.ApontamentoId,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.estornar","producao.estornar",input.OperationId,hash,
            async(s,token)=>{
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.apontamentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND ordem_id=@Order AND id=@Id)",new {Company=company,Branch=branch,Order=input.OrdemId,Id=input.ApontamentoId},s.Transaction,cancellationToken:token)))throw new AccessDeniedException();
            },async(s,id,token)=>{
                var order=await LockOrderAsync(s,company,branch,input.OrdemId,token);
                if(order.Estado is "X" or "F")throw new CatalogValidationException("Ordem encerrada/cancelada não admite estorno de apontamento.");
                var report=await s.Connection.QuerySingleAsync<ReportForReverse>(new CommandDefinition("SELECT etapa_id AS Step,quantidade,coalesce(aprovada,quantidade) AS Aprovada,perdas FROM prod.apontamentos WHERE empresa_id=@Company AND ordem_id=@Order AND id=@Id",new {Company=company,Order=order.Id,Id=input.ApontamentoId},s.Transaction,cancellationToken:token));
                var step=await StepAsync(s,company,order.Id,report.Step,token);
                if(await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia>@Sequence AND estado<>'P')",new {Company=company,Order=order.Id,Sequence=step.Sequencia},s.Transaction,cancellationToken:token)))throw new CatalogValidationException("Existe execução em fase posterior. Resolva o fluxo posterior antes deste estorno.");
                var last=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT a.id FROM prod.apontamentos a WHERE a.empresa_id=@Company AND a.ordem_id=@Order AND a.etapa_id=@Step AND NOT EXISTS(SELECT 1 FROM prod.estornos e WHERE e.empresa_id=a.empresa_id AND e.apontamento_id=a.id) ORDER BY a.instante_utc DESC,a.id DESC LIMIT 1",new {Company=company,Order=order.Id,Step=step.Id},s.Transaction,cancellationToken:token));
                if(last!=input.ApontamentoId)throw new CatalogValidationException("Estorne o último apontamento vigente desta fase. Um apontamento já estornado não pode ser repetido.");
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.estornos(id,empresa_id,apontamento_id,motivo,usuario_id,operacao_id) VALUES(@Id,@Company,@Report,@Reason,@Actor,@Key)",new {Id=id,Company=company,Report=input.ApontamentoId,Reason=reason,Actor=AccessService.ActorId(actor),Key=input.OperationId},s.Transaction,cancellationToken:token));
                var effects=await stock.ReversalEffectsAsync(s,company,branch,input.ApontamentoId,token);
                if(order.ModeloConsumo>=2)await stock.PrepareReversalAsync(s,company,branch,order.Id,input.ApontamentoId,effects,token);
                if(order.ModeloConsumo==3)await stock.ReverseProductionQualityAsync(s,actor,company,branch,input.ApontamentoId,reason,token);
                if(effects.Count>0)await stock.ApplyAsync(s,actor,company,branch,input.ApontamentoId,effects,reason,true,token);
                if(order.ModeloConsumo>=2)await stock.RestoreCommitmentsAsync(s,actor,company,branch,order.Id,input.ApontamentoId,reason,token);
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.ordem_etapas SET apontada=apontada-@Quantity,aprovada=aprovada-@Approved,perdas=perdas-@Loss,estado='E',concluida_utc=NULL,versao=versao+1 WHERE empresa_id=@Company AND id=@Step; UPDATE prod.ordens SET estado='E',versao=versao+1 WHERE empresa_id=@Company AND id=@Order",new {Company=company,Step=step.Id,Order=order.Id,Quantity=report.Quantidade,Approved=report.Aprovada,Loss=report.Perdas},s.Transaction,cancellationToken:token));
                await OutboxAsync(s,company,branch,order.Id,"ApontamentoEstornado",id,token);
            },ct);
    }
    private static Task PhaseEventAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid step,Guid id,string type,Guid person,string reason,CancellationToken ct)
        =>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.etapa_eventos(id,empresa_id,estabelecimento_id,ordem_id,etapa_id,tipo,usuario_id,responsavel_id,motivo) VALUES(@Id,@Company,@Branch,@Order,@Step,@Type,@Actor,@Person,@Reason)",new {Id=id,Company=company,Branch=branch,Order=order,Step=step,Type=type,Actor=AccessService.ActorId(actor),Person=person,Reason=reason},s.Transaction,cancellationToken:ct));
    private sealed record ReportForReverse(Guid Step,decimal Quantidade,decimal Aprovada,decimal Perdas);
    private static decimal Multiply(decimal factor,decimal quantity)
    {
        try{return ProductionRules.Quantity(checked(factor*quantity));}catch(OverflowException){throw new CatalogValidationException("Quantidade da composição ultrapassa o limite permitido.");}
    }
    private static async Task AuthorizeStepAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid order,Guid step,CancellationToken ct)
    {
        if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND ordem_id=@Order AND id=@Step AND responsavel_id=@Actor)",new {Company=company,Branch=branch,Order=order,Step=step,Actor=AccessService.ActorId(actor)},s.Transaction,cancellationToken:ct)))throw new AccessDeniedException();
    }
    private sealed record StepState(Guid Id,int Sequencia,Guid FaseId,Guid PostoId,Guid ResponsavelId,string Estado,decimal Apontada,long Versao,bool ExigeConsumo,bool ControlaQuantidades,bool GeraEntrada,bool ExigeQualidade);
    private static async Task<StepState> StepAsync(DbSession s,Guid company,Guid order,Guid step,CancellationToken ct)=>await s.Connection.QuerySingleOrDefaultAsync<StepState>(new CommandDefinition("SELECT id,sequencia,fase_id AS FaseId,posto_id AS PostoId,responsavel_id AS ResponsavelId,estado::text AS Estado,apontada,versao,exige_consumo AS ExigeConsumo,controla_quantidades AS ControlaQuantidades,gera_entrada AS GeraEntrada,exige_qualidade AS ExigeQualidade FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND id=@Step",new {Company=company,Order=order,Step=step},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    private static async Task RequirePreviousAsync(DbSession s,Guid company,Guid order,int sequence,CancellationToken ct)
    {
        if(await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM prod.ordem_etapas WHERE empresa_id=@Company AND ordem_id=@Order AND sequencia<@Sequence AND estado<>'C')",new {Company=company,Order=order,Sequence=sequence},s.Transaction,cancellationToken:ct)))throw new CatalogValidationException("Conclua integralmente a fase anterior antes de iniciar ou apontar esta fase.");
    }
    private const string OrderSql="SELECT id,referencia,produto_descricao AS ProdutoDescricao,roteiro_descricao AS RoteiroDescricao,quantidade,estado::text AS Estado,versao,produto_id AS ProdutoId,lote_id AS LoteId,unidade_id AS UnidadeId,deposito_id AS DepositoId,endereco_id AS EnderecoId,criada_utc AS CriadaUtc,(SELECT u.codigo FROM est.unidades u WHERE u.empresa_id=o.empresa_id AND u.id=o.unidade_id) AS Unidade,o.modelo_consumo AS ModeloConsumo FROM prod.ordens o WHERE empresa_id=@Company AND estabelecimento_id=@Branch";
    private static async Task<ProductionOrder> LockOrderAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)
        =>await s.Connection.QuerySingleOrDefaultAsync<ProductionOrder>(new CommandDefinition(OrderSql+" AND id=@Id FOR UPDATE",new {Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    private static Task OutboxAsync(DbSession s,Guid company,Guid branch,Guid order,string type,Guid eventId,CancellationToken ct)
        =>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.outbox(id,empresa_id,estabelecimento_id,ordem_id,tipo,dados) VALUES(@Id,@Company,@Branch,@Order,@Type,@Data::jsonb)",new {Id=Guid.NewGuid(),Company=company,Branch=branch,Order=order,Type=type,Data=JsonSerializer.Serialize(new {Version=1,OrderId=order,EventId=eventId})},s.Transaction,cancellationToken:ct));
    public async Task<IReadOnlyList<ProductionOrder>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);if(page<1 || page>100000)throw new CatalogValidationException("Página inválida.");await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<ProductionOrder>(new CommandDefinition(OrderSql+" ORDER BY criada_utc DESC,id DESC LIMIT 51 OFFSET @Skip",new {Company=company,Branch=branch,Skip=(page-1)*50},cancellationToken:ct))).AsList();
    }
    public async Task<IReadOnlyList<ProductionDashboardRow>> DashboardAsync(ClaimsPrincipal actor,Guid company,Guid branch,bool mine,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<ProductionDashboardRow>(new CommandDefinition("""
            SELECT o.id,o.referencia,o.produto_descricao AS Produto,u.codigo AS Unidade,o.quantidade,
                (SELECT avg(CASE WHEN e.estado='C' THEN 1.0 WHEN o.modelo_consumo=3 THEN coalesce(e.apontada/nullif(coalesce((SELECT p.aprovada FROM prod.ordem_etapas p WHERE p.empresa_id=e.empresa_id AND p.ordem_id=e.ordem_id AND p.sequencia<e.sequencia ORDER BY p.sequencia DESC LIMIT 1),o.quantidade),0),0) ELSE e.apontada/o.quantidade END)*100 FROM prod.ordem_etapas e WHERE e.empresa_id=o.empresa_id AND e.ordem_id=o.id) AS Progresso,
                next_phase.id AS EtapaId,next_phase.fase_descricao AS Fase,next_phase.posto_descricao AS Posto,
                next_phase.responsavel_id AS ResponsavelId,person.nome AS Responsavel,next_phase.estado::text AS Estado,next_phase.apontada
            FROM prod.ordens o
            JOIN est.unidades u ON u.empresa_id=o.empresa_id AND u.id=o.unidade_id
            CROSS JOIN LATERAL (SELECT e.* FROM prod.ordem_etapas e WHERE e.empresa_id=o.empresa_id AND e.ordem_id=o.id AND e.estado<>'C' ORDER BY e.sequencia LIMIT 1) next_phase
            JOIN infra.usuarios person ON person.id=next_phase.responsavel_id
            WHERE o.empresa_id=@Company AND o.estabelecimento_id=@Branch AND o.estado IN ('L','E')
                AND (NOT @Mine OR next_phase.responsavel_id=@Actor)
            ORDER BY o.criada_utc DESC,o.id DESC LIMIT 12
            """,new {Company=company,Branch=branch,Mine=mine,Actor=AccessService.ActorId(actor)},cancellationToken:ct))).AsList();
    }
    public async Task<OrderDetail?> DetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var args=new {Company=company,Branch=branch,Id=id};var order=await c.QuerySingleOrDefaultAsync<ProductionOrder>(new CommandDefinition(OrderSql+" AND id=@Id",args,tx,cancellationToken:ct));if(order is null)return null;
        var steps=(await c.QueryAsync<OrderStep>(new CommandDefinition("SELECT e.id,e.sequencia,e.fase_descricao AS FaseDescricao,e.posto_descricao AS PostoDescricao,e.responsavel_id AS ResponsavelId,u.nome AS Responsavel,e.estado::text AS Estado,e.apontada,e.versao,e.exige_consumo AS ExigeConsumo,e.controla_quantidades AS ControlaQuantidades,e.gera_entrada AS GeraEntrada,e.exige_qualidade AS ExigeQualidade,e.aprovada,e.perdas,CASE WHEN @Mode=3 THEN coalesce((SELECT p.aprovada FROM prod.ordem_etapas p WHERE p.empresa_id=e.empresa_id AND p.ordem_id=e.ordem_id AND p.sequencia<e.sequencia ORDER BY p.sequencia DESC LIMIT 1),@Quantity) ELSE @Quantity END AS Meta FROM prod.ordem_etapas e JOIN infra.usuarios u ON u.id=e.responsavel_id WHERE e.empresa_id=@Company AND e.ordem_id=@Id ORDER BY e.sequencia",new {Company=company,Id=id,Mode=order.ModeloConsumo,Quantity=order.Quantidade},tx,cancellationToken:ct))).AsList();
        var components=(await c.QueryAsync<PlanComponent>(new CommandDefinition("SELECT i.produto_id AS ProdutoId,i.unidade_id AS UnidadeId,i.produto_descricao AS Produto,u.codigo AS Unidade,i.por_unidade AS PorUnidade,i.sequencia FROM prod.ordem_insumos i JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id WHERE i.empresa_id=@Company AND i.ordem_id=@Id ORDER BY i.produto_descricao",args,tx,cancellationToken:ct))).AsList();
        var reports=(await c.QueryAsync<ProductionReport>(new CommandDefinition("SELECT a.id,a.etapa_id AS EtapaId,e.sequencia,a.quantidade,a.motivo,u.nome AS Responsavel,a.instante_utc AS InstanteUtc,EXISTS(SELECT 1 FROM prod.estornos s WHERE s.empresa_id=a.empresa_id AND s.apontamento_id=a.id) AS Estornado,coalesce(a.aprovada,a.quantidade) AS Aprovada,a.perdas,a.motivo_perda AS MotivoPerda FROM prod.apontamentos a JOIN prod.ordem_etapas e ON e.empresa_id=a.empresa_id AND e.id=a.etapa_id JOIN infra.usuarios u ON u.id=a.usuario_id WHERE a.empresa_id=@Company AND a.ordem_id=@Id ORDER BY a.instante_utc DESC,a.id DESC LIMIT 500",args,tx,cancellationToken:ct))).AsList();
        var genealogy=(await c.QueryAsync<GenealogyRow>(new CommandDefinition("SELECT g.apontamento_id AS ApontamentoId,p.codigo AS Insumo,l.codigo AS LoteInsumo,pr.codigo AS Produto,lr.codigo AS LoteProduto,g.quantidade_consumida AS QuantidadeConsumida,u.codigo AS Unidade,EXISTS(SELECT 1 FROM prod.estornos s WHERE s.empresa_id=g.empresa_id AND s.apontamento_id=g.apontamento_id) AS Estornado FROM prod.genealogia g JOIN prod.apontamentos a ON a.empresa_id=g.empresa_id AND a.id=g.apontamento_id JOIN est.produtos p ON p.empresa_id=g.empresa_id AND p.id=g.produto_insumo_id JOIN est.lotes l ON l.empresa_id=g.empresa_id AND l.id=g.lote_insumo_id JOIN est.produtos pr ON pr.empresa_id=g.empresa_id AND pr.id=g.produto_gerado_id JOIN est.lotes lr ON lr.empresa_id=g.empresa_id AND lr.id=g.lote_gerado_id JOIN est.unidades u ON u.empresa_id=g.empresa_id AND u.id=g.unidade_id WHERE g.empresa_id=@Company AND a.ordem_id=@Id ORDER BY a.instante_utc DESC,g.movimento_id LIMIT 500",args,tx,cancellationToken:ct))).AsList();
        var events=(await c.QueryAsync<ProductionPhaseEvent>(new CommandDefinition("SELECT e.sequencia,v.tipo::text AS Tipo,u.nome AS Executor,r.nome AS Responsavel,v.motivo,v.instante_utc AS InstanteUtc FROM prod.etapa_eventos v JOIN prod.ordem_etapas e ON e.empresa_id=v.empresa_id AND e.id=v.etapa_id JOIN infra.usuarios u ON u.id=v.usuario_id JOIN infra.usuarios r ON r.id=v.responsavel_id WHERE v.empresa_id=@Company AND v.ordem_id=@Id ORDER BY v.instante_utc DESC,v.id DESC LIMIT 500",args,tx,cancellationToken:ct))).AsList();
        var output=await c.QuerySingleAsync<string>(new CommandDefinition("SELECT d.codigo||' / '||e.codigo||' · Lote '||l.codigo FROM prod.ordens o JOIN est.depositos d ON d.empresa_id=o.empresa_id AND d.id=o.deposito_id JOIN est.enderecos e ON e.empresa_id=o.empresa_id AND e.id=o.endereco_id JOIN est.lotes l ON l.empresa_id=o.empresa_id AND l.id=o.lote_id WHERE o.empresa_id=@Company AND o.estabelecimento_id=@Branch AND o.id=@Id",args,tx,cancellationToken:ct));
        var commitments=await stock.CommitmentsAsync(new(c,tx),company,branch,id,ct);
        var consumption=(await c.QueryAsync<MaterialComparison>(new CommandDefinition("SELECT e.sequencia,i.produto_id AS ProdutoId,sum(i.previsto) AS Previsto,sum(i.realizado) AS Realizado FROM prod.apontamento_insumos i JOIN prod.apontamentos a ON a.empresa_id=i.empresa_id AND a.id=i.apontamento_id JOIN prod.ordem_etapas e ON e.empresa_id=a.empresa_id AND e.id=a.etapa_id WHERE a.empresa_id=@Company AND a.ordem_id=@Id AND NOT EXISTS(SELECT 1 FROM prod.estornos r WHERE r.empresa_id=a.empresa_id AND r.apontamento_id=a.id) GROUP BY e.sequencia,i.produto_id",args,tx,cancellationToken:ct))).AsList();
        var quality=await stock.ProductionQualityAsync(new(c,tx),company,branch,id,ct);
        var closure=await c.QuerySingleOrDefaultAsync<OrderClosure>(new CommandDefinition("SELECT e.motivo,u.nome AS Executor,e.instante_utc AS InstanteUtc,e.cancelar FROM prod.ordem_encerramentos e JOIN infra.usuarios u ON u.id=e.usuario_id WHERE e.empresa_id=@Company AND e.estabelecimento_id=@Branch AND e.ordem_id=@Id",args,tx,cancellationToken:ct));
        await tx.CommitAsync(ct);return new(order,steps,components,reports,genealogy,events,output,commitments,consumption,quality,closure);
    }
}

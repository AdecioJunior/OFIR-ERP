using System.Security.Claims;
using Dapper;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed partial class PurchaseOrderService
{
    public async Task<Guid> SaveRequisitionAsync(ClaimsPrincipal actor,Guid company,Guid branch,RequisitionInput input,CancellationToken ct)
    {
        input=input with{Referencia=PurchaseRules.Text(input.Referencia,80,"referência da requisição"),Justificativa=PurchaseRules.Text(input.Justificativa,300,"justificativa operacional")};
        if(input.Necessaria.Year is <2000 or >2199 || input.Itens.Count is <1 or >100 || input.Itens.Any(x=>x.ProdutoId==Guid.Empty))throw new CatalogValidationException("Informe a data da necessidade e de 1 a 100 materiais.");
        input=input with{Itens=input.Itens.Select(x=>x with{Quantidade=PurchaseRules.Quantity(x.Quantidade)}).ToArray()};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.Id,input.Versao,input.Referencia,input.Necessaria,input.Justificativa,input.Itens});
        var result=await transactions.ExecuteIdempotentAsync(actor,company,branch,RequisitionWrite,"compras.requisicao.salvar",input.OperationId,hash,
            async(s,t)=>{if(input.Id is {} id)await RequisitionHeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var id=input.Id??result;
                if(input.Id.HasValue){var h=await RequisitionHeaderAsync(s,company,branch,id,true,t);if(!h.Aberta||h.Versao!=input.Versao)throw new CatalogConflictException();}
                var args=new{Company=company,Branch=branch,Id=id,Reference=input.Referencia,Date=input.Necessaria.ToDateTime(TimeOnly.MinValue),Reason=input.Justificativa,Actor=AccessService.ActorId(actor)};
                if(input.Id is null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.requisicoes(id,empresa_id,estabelecimento_id,referencia,necessaria,justificativa,solicitante_id) VALUES(@Id,@Company,@Branch,@Reference,@Date,@Reason,@Actor)",args,s.Transaction,cancellationToken:t));
                else await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.requisicoes SET referencia=@Reference,necessaria=@Date,justificativa=@Reason,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",args,s.Transaction,cancellationToken:t));
                await s.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM compras.requisicao_itens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND requisicao_id=@Id",args,s.Transaction,cancellationToken:t));
                for(var i=0;i<input.Itens.Count;i++){
                    var line=input.Itens[i];var unit=await PurchaseProductDirectory.RequireActiveUnitAsync(s,company,line.ProdutoId,t);
                    await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO compras.requisicao_itens(id,empresa_id,estabelecimento_id,requisicao_id,sequencia,produto_id,unidade_id,quantidade)
                        VALUES(@Id,@Company,@Branch,@Request,@Sequence,@Product,@Unit,@Quantity)
                        """,new{Id=Guid.NewGuid(),Company=company,Branch=branch,Request=id,Sequence=i+1,Product=line.ProdutoId,Unit=unit,Quantity=line.Quantidade},s.Transaction,cancellationToken:t));
                }
                await RequisitionResultAsync(s,company,branch,result,id,null,t);
                await RequisitionHistoryAsync(s,actor,company,branch,id,input.Id is null?"Criada":"Alterada",null,t);
            },ct,additionalPermissions:[RequisitionRead]);
        return input.Id??result;
    }

    public Task<Guid> CancelRequisitionAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,Guid key,string reason,CancellationToken ct)
    {
        reason=PurchaseRules.Text(reason,300,"motivo do cancelamento da requisição");
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Id=id,Revision=version,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,RequisitionWrite,"compras.requisicao.cancelar",key,hash,
            async(s,t)=>{await RequisitionHeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var h=await RequisitionHeaderAsync(s,company,branch,id,true,t);if(!h.Aberta||h.Versao!=version)throw new CatalogConflictException();
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.requisicoes SET cancelada=true,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:t));
                await RequisitionResultAsync(s,company,branch,result,id,null,t);
                await RequisitionHistoryAsync(s,actor,company,branch,id,"Cancelada",reason,t);
            },ct,additionalPermissions:[RequisitionRead]);
    }

    public Task<Guid> ConvertRequisitionAsync(ClaimsPrincipal actor,Guid company,Guid branch,RequisitionOrderInput input,CancellationToken ct)
    {
        if(input.Precos.Count is <1 or >100 || input.Precos.Select(x=>x.ItemId).Distinct().Count()!=input.Precos.Count)throw new CatalogValidationException("Informe um preço para cada item da requisição, sem repetir linhas.");
        input=input with{Precos=input.Precos.Select(x=>x with{PrecoUnitario=PurchaseRules.Price(x.PrecoUnitario)}).OrderBy(x=>x.ItemId).ToArray()};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.RequisicaoId,input.Versao,input.FornecedorId,input.Prevista,input.Precos});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.requisicao.converter",input.OperationId,hash,
            async(s,t)=>{await RequisitionHeaderAsync(s,company,branch,input.RequisicaoId,false,t);},(s,orderId,t)=>ConvertRequisitionInSessionAsync(actor,company,branch,input,orderId,s,t),ct,additionalPermissions:[RequisitionRead,"compras.consultar"]);
    }

    private async Task ConvertRequisitionInSessionAsync(ClaimsPrincipal actor,Guid company,Guid branch,RequisitionOrderInput input,Guid orderId,DbSession s,CancellationToken t)
    {
                var h=await RequisitionHeaderAsync(s,company,branch,input.RequisicaoId,true,t);
                if(!h.Aberta||h.Versao!=input.Versao)throw new CatalogConflictException();
                var lines=await RequisitionLinesAsync(s,company,branch,h.Id,t);
                if(lines.Count!=input.Precos.Count || lines.Any(x=>!input.Precos.Any(p=>p.ItemId==x.Id)))throw new CatalogValidationException("Os preços devem corresponder exatamente aos itens atuais da requisição. Atualize a consulta.");
                foreach(var line in lines)if(await PurchaseProductDirectory.RequireActiveUnitAsync(s,company,line.ProdutoId,t)!=line.UnidadeId)throw new CatalogValidationException("Unidade base alterada. Revise a requisição antes de gerar o pedido.");
                var purchase=NormalizePurchase(new(input.OperationId,null,0,h.Referencia,input.FornecedorId,input.Prevista,
                    lines.Select(x=>new PurchaseItemInput(null,x.ProdutoId,x.Quantidade,input.Precos.Single(p=>p.ItemId==x.Id).PrecoUnitario)).ToArray()));
                await SaveInSessionAsync(actor,company,branch,purchase,orderId,s,t);
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO compras.requisicao_pedidos(empresa_id,estabelecimento_id,requisicao_id,pedido_id) VALUES(@Company,@Branch,@Id,@Order);
                    UPDATE compras.requisicoes SET versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id
                    """,new{Company=company,Branch=branch,Id=h.Id,Order=orderId},s.Transaction,cancellationToken:t));
                await RequisitionResultAsync(s,company,branch,orderId,h.Id,orderId,t);
                await RequisitionHistoryAsync(s,actor,company,branch,h.Id,"Pedido gerado",null,t);

    }

    public Task<OperationReceipt?> RequisitionStatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,Guid key,Guid? id,CancellationToken ct)
    {
        if(kind is not ("compras.requisicao.salvar" or "compras.requisicao.cancelar" or "compras.requisicao.converter"))throw new CatalogValidationException("Tipo de operação inválido.");
        var conversion=kind=="compras.requisicao.converter";
        return transactions.ReadConfirmedAsync(actor,company,branch,conversion?[RequisitionRead,"compras.consultar","compras.gerir"]:[RequisitionRead,RequisitionWrite],kind,key,
            async(s,t)=>{if(id is {} request)await RequisitionHeaderAsync(s,company,branch,request,false,t);},async(s,result,t)=>
                await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
                    SELECT CASE WHEN @Conversion THEN pedido_id ELSE requisicao_id END FROM compras.requisicao_resultados
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND resultado_id=@Result
                        AND (CAST(@Id AS uuid) IS NULL OR requisicao_id=@Id)
                    """,new{Company=company,Branch=branch,Result=result,Id=id,Conversion=conversion},s.Transaction,cancellationToken:t))??throw new AccessDeniedException(),ct);
    }
}

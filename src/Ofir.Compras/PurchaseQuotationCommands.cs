using System.Security.Claims;
using Dapper;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed partial class PurchaseOrderService
{
    public Task<Guid> CreateQuotationAsync(ClaimsPrincipal actor,Guid company,Guid branch,QuotationInput input,CancellationToken ct)
    {
        input=input with{Referencia=PurchaseRules.Text(input.Referencia,80,"referência da cotação")};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.RequisicaoId,input.RequisicaoVersao,input.Referencia});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.cotacao.criar",input.OperationId,hash,
            async(s,t)=>{await RequisitionHeaderAsync(s,company,branch,input.RequisicaoId,false,t);},async(s,id,t)=>{
                var req=await RequisitionHeaderAsync(s,company,branch,input.RequisicaoId,true,t);
                if(!req.Aberta||req.Versao!=input.RequisicaoVersao)throw new CatalogConflictException();
                var args=new{Company=company,Branch=branch,Id=id,Request=req.Id,Version=req.Versao,Reference=input.Referencia};
                if(await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM compras.cotacoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND requisicao_id=@Request AND NOT cancelada AND pedido_id IS NULL)",args,s.Transaction,cancellationToken:t)))throw new CatalogValidationException("Já existe uma cotação ativa desta requisição. Consulte-a; cancele a anterior com motivo para abrir outra.");
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.cotacoes(id,empresa_id,estabelecimento_id,referencia,requisicao_id,requisicao_versao) VALUES(@Id,@Company,@Branch,@Reference,@Request,@Version)",args,s.Transaction,cancellationToken:t));
                var lines=await RequisitionLinesAsync(s,company,branch,req.Id,t);
                foreach(var line in lines){
                    if(await PurchaseProductDirectory.RequireActiveUnitAsync(s,company,line.ProdutoId,t)!=line.UnidadeId)throw new CatalogValidationException("Unidade base alterada. Revise a requisição antes de cotar.");
                    await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO compras.cotacao_itens(id,empresa_id,estabelecimento_id,cotacao_id,origem_item_id,sequencia,produto_id,unidade_id,quantidade)
                        VALUES(@Id,@Company,@Branch,@Quote,@Origin,@Sequence,@Product,@Unit,@Quantity)
                        """,new{Id=Guid.NewGuid(),Company=company,Branch=branch,Quote=id,Origin=line.Id,Sequence=line.Sequencia,Product=line.ProdutoId,Unit=line.UnidadeId,Quantity=line.Quantidade},s.Transaction,cancellationToken:t));
                }
                await QuotationResultAsync(s,company,branch,id,id,null,t);await QuotationHistoryAsync(s,actor,company,branch,id,"Cotação aberta",null,null,t);
            },ct,additionalPermissions:["compras.consultar",RequisitionRead]);
    }
    private static string? QuotationOptionalText(string? text,int max,string field)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        return PurchaseRules.Text(text,max,field);
    }
    public async Task<Guid> SaveQuotationProposalAsync(ClaimsPrincipal actor,Guid company,Guid branch,QuotationProposalInput input,CancellationToken ct)
    {
        if(input.Precos.Count is <1 or >100 || input.Precos.Select(x=>x.ItemId).Distinct().Count()!=input.Precos.Count || input.FornecedorId==Guid.Empty || input.Prevista.Year is <2000 or >2199 || input.Validade is {} valid&&valid.Year is <2000 or >2199)throw new CatalogValidationException("Confira fornecedor, datas e preço de cada item da cotação.");
        input=input with{Referencia=QuotationOptionalText(input.Referencia,80,"referência da proposta"),Condicoes=QuotationOptionalText(input.Condicoes,300,"condições comerciais"),Precos=input.Precos.Select(x=>x with{PrecoUnitario=PurchaseRules.Price(x.PrecoUnitario)}).OrderBy(x=>x.ItemId).ToArray()};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.CotacaoId,input.Versao,input.Id,input.FornecedorId,input.Referencia,input.Prevista,input.Validade,input.Condicoes,input.Precos});
        await transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.cotacao.proposta.salvar",input.OperationId,hash,
            async(s,t)=>{await QuotationHeaderAsync(s,company,branch,input.CotacaoId,false,t);},async(s,result,t)=>{
                var h=await QuotationHeaderAsync(s,company,branch,input.CotacaoId,true,t);RequireQuotationAvailable(h,input.Versao);
                var lines=await QuotationLinesAsync(s,company,branch,h.Id,t);
                if(lines.Count!=input.Precos.Count||lines.Any(x=>!input.Precos.Any(p=>p.ItemId==x.Id)))throw new CatalogValidationException("Informe preço para todos os itens desta cotação, sem incluir linhas de outra origem.");
                var total=lines.Sum(x=>PurchaseRules.Total(x.Quantidade,input.Precos.Single(p=>p.ItemId==x.Id).PrecoUnitario));
                if(total>99999999999999.99m)throw new CatalogValidationException("Total comercial ultrapassa o limite permitido.");
                var supplier=await PartnerDirectory.ResolveAsync(s,company,input.FornecedorId,PartnerRole.Fornecedor,t);
                if(!supplier.Ativo)throw new CatalogValidationException("O fornecedor precisa estar ativo.");
                var proposals=await QuotationProposalsAsync(s,company,branch,h.Id,t);
                if(input.Id is {} existing&&!proposals.Any(p=>p.Id==existing&&p.FornecedorId==input.FornecedorId))throw new CatalogValidationException("Preserve o fornecedor da proposta existente.");
                if(input.Id is null&&(proposals.Count>=20||proposals.Any(p=>p.FornecedorId==input.FornecedorId)))throw new CatalogValidationException("Fornecedor já possui proposta ou limite de 20 fornecedores atingido. Use a edição da proposta existente.");
                var id=input.Id??result;
                var args=new{Company=company,Branch=branch,Id=id,Quote=h.Id,Supplier=input.FornecedorId,Reference=input.Referencia,Date=input.Prevista.ToDateTime(TimeOnly.MinValue),Validity=input.Validade?.ToDateTime(TimeOnly.MinValue),Terms=input.Condicoes};
                if(input.Id is null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.cotacao_propostas(id,empresa_id,estabelecimento_id,cotacao_id,fornecedor_id,referencia,prevista,validade,condicoes) VALUES(@Id,@Company,@Branch,@Quote,@Supplier,@Reference,@Date,@Validity,@Terms)",args,s.Transaction,cancellationToken:t));
                else await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.cotacao_propostas SET referencia=@Reference,prevista=@Date,validade=@Validity,condicoes=@Terms,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND cotacao_id=@Quote AND id=@Id",args,s.Transaction,cancellationToken:t));
                await s.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM compras.cotacao_precos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND cotacao_id=@Quote AND proposta_id=@Id",args,s.Transaction,cancellationToken:t));
                foreach(var price in input.Precos)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.cotacao_precos(empresa_id,estabelecimento_id,cotacao_id,proposta_id,item_id,preco_unitario) VALUES(@Company,@Branch,@Quote,@Proposal,@Item,@Price)",new{Company=company,Branch=branch,Quote=h.Id,Proposal=id,Item=price.ItemId,Price=price.PrecoUnitario},s.Transaction,cancellationToken:t));
                await IncrementQuotationAsync(s,company,branch,h.Id,t);
                await QuotationResultAsync(s,company,branch,result,h.Id,null,t);
                await QuotationHistoryAsync(s,actor,company,branch,h.Id,input.Id is null?"Proposta registrada":"Proposta revisada",null,id,t);
            },ct,additionalPermissions:["compras.consultar",RequisitionRead]);
        return input.CotacaoId;
    }
    private static Task IncrementQuotationAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.cotacoes SET versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct));
    public Task<Guid> CancelQuotationAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,Guid key,string reason,CancellationToken ct)
    {
        reason=PurchaseRules.Text(reason,300,"motivo do cancelamento da cotação");var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Id=id,Revision=version,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.cotacao.cancelar",key,hash,
            async(s,t)=>{await QuotationHeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var h=await QuotationHeaderAsync(s,company,branch,id,true,t);
                if(h.Cancelada||h.PedidoId.HasValue||h.Versao!=version)throw new CatalogConflictException();
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.cotacoes SET cancelada=true,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:t));
                await QuotationResultAsync(s,company,branch,result,id,null,t);await QuotationHistoryAsync(s,actor,company,branch,id,"Cotação cancelada",reason,null,t);
            },ct,additionalPermissions:["compras.consultar",RequisitionRead]);
    }
    public Task<Guid> ChooseQuotationAsync(ClaimsPrincipal actor,Guid company,Guid branch,QuotationChoice input,CancellationToken ct)
    {
        input=input with{Motivo=PurchaseRules.Text(input.Motivo,300,"motivo da escolha da proposta")};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.CotacaoId,input.Versao,input.PropostaId,input.Motivo});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.cotacao.escolher",input.OperationId,hash,
            async(s,t)=>{await QuotationHeaderAsync(s,company,branch,input.CotacaoId,false,t);},async(s,order,t)=>{
                var h=await QuotationHeaderAsync(s,company,branch,input.CotacaoId,true,t);RequireQuotationAvailable(h,input.Versao);
                var proposal=(await QuotationProposalsAsync(s,company,branch,h.Id,t)).SingleOrDefault(x=>x.Id==input.PropostaId)??throw new CatalogValidationException("Proposta não pertence a esta cotação.");
                if(proposal.Vencida)throw new CatalogValidationException("A validade desta proposta terminou. Registre uma revisão do fornecedor antes de escolher.");
                var lines=await QuotationLinesAsync(s,company,branch,h.Id,t);var prices=await QuotationPricesAsync(s,company,branch,h.Id,t);
                var command=new RequisitionOrderInput(input.OperationId,h.RequisicaoId,h.RequisicaoVersao,proposal.FornecedorId,DateOnly.FromDateTime(proposal.Prevista),lines.Select(x=>new RequisitionPriceInput(x.OrigemItemId,prices.Single(p=>p.PropostaId==proposal.Id&&p.ItemId==x.Id).PrecoUnitario)).ToArray());
                await ConvertRequisitionInSessionAsync(actor,company,branch,command,order,s,t);
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.cotacoes SET proposta_escolhida_id=@Proposal,pedido_id=@Order,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=h.Id,Proposal=proposal.Id,Order=order},s.Transaction,cancellationToken:t));
                await QuotationResultAsync(s,company,branch,order,h.Id,order,t);await QuotationHistoryAsync(s,actor,company,branch,h.Id,"Proposta escolhida",input.Motivo,proposal.Id,t);
            },ct,additionalPermissions:["compras.consultar",RequisitionRead]);
    }
}

using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;
using Ofir.Estoque;
namespace Ofir.Compras;
public sealed partial class PurchaseOrderService
{
    public async Task<Guid> SaveAsync(ClaimsPrincipal actor,Guid company,Guid branch,PurchaseInput input,CancellationToken ct)
    {
        input=NormalizePurchase(input);
        var reference=input.Referencia;
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.Id,input.Versao,Reference=reference,input.FornecedorId,input.Prevista,Items=input.Itens});
        var result=await transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.pedido.salvar",input.OperationId,hash,
            async(s,t)=>{if(input.Id is {} id)await HeaderAsync(s,company,branch,id,false,t);},(s,resultId,t)=>SaveInSessionAsync(actor,company,branch,input,resultId,s,t),ct);
        return input.Id??result;
    }
    private static PurchaseInput NormalizePurchase(PurchaseInput input)
    {
        var reference=PurchaseRules.Text(input.Referencia,80,"referência do pedido");
        if(input.FornecedorId==Guid.Empty || input.Prevista.Year is <2000 or >2199 || input.Itens.Count is <1 or >100 || input.Itens.Any(x=>x.ProdutoId==Guid.Empty||x.Id==Guid.Empty) || input.Itens.Where(x=>x.Id.HasValue).Select(x=>x.Id).Distinct().Count()!=input.Itens.Count(x=>x.Id.HasValue))throw new CatalogValidationException("Informe fornecedor, previsão válida e de 1 a 100 itens distintos por identificação de linha.");
        input=input with{Itens=input.Itens.Select(x=>x with{Quantidade=PurchaseRules.Quantity(x.Quantidade),PrecoUnitario=PurchaseRules.Price(x.PrecoUnitario)}).ToArray()};
        foreach(var i in input.Itens)PurchaseRules.Total(PurchaseRules.Quantity(i.Quantidade),PurchaseRules.Price(i.PrecoUnitario));
        if(input.Itens.Sum(i=>PurchaseRules.Total(i.Quantidade,i.PrecoUnitario))>99999999999999.99m)throw new CatalogValidationException("Total do pedido ultrapassa o limite permitido.");
        return input with{Referencia=reference};
    }
    // Pedido e origem confirmam na mesma transação, sem transação aninhada.
    private async Task SaveInSessionAsync(ClaimsPrincipal actor,Guid company,Guid branch,PurchaseInput input,Guid resultId,DbSession s,CancellationToken t)
    {
        var reference=input.Referencia;
                var id=input.Id??resultId;PurchaseDetail? previous=null;
                if(input.Id.HasValue){var h=await HeaderAsync(s,company,branch,id,true,t);if(!h.PodeEditar||h.Versao!=input.Versao)throw new CatalogConflictException();previous=await DetailAsync(s,company,branch,h,t);}
                var supplier=await PartnerDirectory.ResolveAsync(s,company,input.FornecedorId,PartnerRole.Fornecedor,t);
                if(!supplier.Ativo)throw new CatalogValidationException("O fornecedor precisa estar ativo.");
                var hasReceipts=previous?.Recebimentos.Count>0;
                if(hasReceipts && (input.FornecedorId!=previous!.Pedido.FornecedorId || input.Itens.Count!=previous.Itens.Count || input.Itens.Any(x=>!previous.Itens.Any(p=>p.Id==x.Id&&p.ProdutoId==x.ProdutoId))))throw new CatalogValidationException("Após receber, preserve fornecedor e linhas do pedido. Ajuste suas quantidades/preços; para encerrar o saldo, use Cancelar saldo.");
                var args=new{Id=id,Company=company,Branch=branch,Reference=reference,Supplier=input.FornecedorId,Date=input.Prevista.ToDateTime(TimeOnly.MinValue)};
                if(previous is null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.pedidos(id,empresa_id,estabelecimento_id,referencia,fornecedor_id,prevista) VALUES(@Id,@Company,@Branch,@Reference,@Supplier,@Date)",args,s.Transaction,cancellationToken:t));
                else await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedidos SET referencia=@Reference,fornecedor_id=@Supplier,prevista=@Date,aprovacao=CASE WHEN aprovacao='L' THEN 'L' ELSE 'R' END,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",args,s.Transaction,cancellationToken:t));
                if(!hasReceipts)await s.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM compras.pedido_itens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Id",args,s.Transaction,cancellationToken:t));
                for(var n=0;n<input.Itens.Count;n++){
                    var line=input.Itens[n];var unit=await PurchaseProductDirectory.RequireActiveUnitAsync(s,company,line.ProdutoId,t);var prior=hasReceipts?previous!.Itens.Single(x=>x.Id==line.Id):null;
                    if(prior is not null && (unit!=prior.UnidadeId || line.Quantidade<prior.Recebida))throw new CatalogValidationException("Preserve a unidade base e a quantidade já recebida líquida em cada linha.");
                    var parameters=new{Id=prior?.Id??Guid.NewGuid(),Company=company,Branch=branch,Order=id,Sequence=n+1,Product=line.ProdutoId,Unit=unit,Quantity=line.Quantidade,Price=line.PrecoUnitario};
                    if(prior is null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.pedido_itens(id,empresa_id,estabelecimento_id,pedido_id,sequencia,produto_id,unidade_id,quantidade,preco_unitario) VALUES(@Id,@Company,@Branch,@Order,@Sequence,@Product,@Unit,@Quantity,@Price)",parameters,s.Transaction,cancellationToken:t));
                    else await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedido_itens SET quantidade=@Quantity,preco_unitario=@Price WHERE empresa_id=@Company AND pedido_id=@Order AND id=@Id",parameters,s.Transaction,cancellationToken:t));
                }
                await ResultAsync(s,company,branch,resultId,id,t);
                await HistoryAsync(s,actor,company,branch,id,null,t);await PurchaseEventAsync(s,actor,company,branch,id,previous is null?"Rascunho criado":"Pedido alterado",null,t);

    }
    public Task<Guid> CancelAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,Guid key,string reason,CancellationToken ct)
    {
        reason=PurchaseRules.Text(reason,300,"motivo do cancelamento do saldo");var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Order=id,Revision=version,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.pedido.cancelar",key,hash,
            async(s,t)=>{await HeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var h=await HeaderAsync(s,company,branch,id,true,t);if(h.Cancelado||h.Versao!=version)throw new CatalogConflictException();
                var detail=await DetailAsync(s,company,branch,h,t);if(detail.Itens.All(x=>x.Pendente==0))throw new CatalogValidationException("O pedido não possui saldo pendente para cancelar.");
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedidos SET cancelado=true,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:t));
                await ResultAsync(s,company,branch,result,id,t);
                await HistoryAsync(s,actor,company,branch,id,reason,t);await PurchaseEventAsync(s,actor,company,branch,id,"Saldo cancelado",reason,t);
            },ct);
    }
    private static void ValidateReceipt(PurchaseDetail order,PurchaseReceive input)
    {
        if(order.Pedido.Cancelado)throw new CatalogValidationException("O saldo deste pedido foi cancelado.");
        if(!order.Pedido.PodeReceber)throw new CatalogValidationException("O pedido precisa estar aprovado antes de receber materiais.");
        if(input.Estoque.FornecedorId!=order.Pedido.FornecedorId || input.ItensPedido.Count!=input.Estoque.Items.Count || input.ItensPedido.Count is <1 or >100)throw new CatalogValidationException("Confira fornecedor e vínculos dos itens com o pedido.");
        foreach(var group in input.ItensPedido.Select((id,index)=>(Id:id,Line:input.Estoque.Items[index])).GroupBy(x=>x.Id)){
            var line=order.Itens.SingleOrDefault(x=>x.Id==group.Key)??throw new CatalogValidationException("Item não pertence ao pedido desta unidade.");
            foreach(var entry in group)if(entry.Line.ProdutoId!=line.ProdutoId)throw new CatalogValidationException("O material deve corresponder à linha do pedido.");
            var quantity=group.Sum(x=>PurchaseRules.Quantity(x.Line.Quantity));
            if(quantity>line.Pendente)throw new CatalogValidationException($"Item {line.Sequencia} — {line.Produto}: pedido {line.Quantidade:0.######}, recebido líquido {line.Recebida:0.######}, pendente {line.Pendente:0.######}, informado {quantity:0.######} {line.Unidade}. Excesso de {quantity-line.Pendente:0.######}; {(order.Pedido.Aprovacao=="A"?"registre outra compra para o adicional; o pedido aprovado é imutável":"ajuste o pedido antes de receber")}. Nenhum item desta tentativa foi registrado.");
        }
    }
    public async Task ReviewReceiptAsync(ClaimsPrincipal actor,Guid company,Guid branch,PurchaseReceive input,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"compras.receber",ct);await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var h=await HeaderAsync(s,company,branch,input.PedidoId,false,ct);var detail=await DetailAsync(s,company,branch,h,ct);ValidateReceipt(detail,input);
        await receipts.ReviewInSessionAsync(s,actor,company,branch,input.Estoque,detail.Itens.GroupBy(x=>x.ProdutoId).ToDictionary(x=>x.Key,x=>x.First().UnidadeId),ct);
    }
    public Task<Guid> ReceiveAsync(ClaimsPrincipal actor,Guid company,Guid branch,PurchaseReceive input,CancellationToken ct)
    {
        input=input with{Estoque=input.Estoque with{Items=input.Estoque.Items.Select(x=>x with{Quantity=PurchaseRules.Quantity(x.Quantity)}).ToArray()}};
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,input.PedidoId,input.Estoque.DepositoId,input.Estoque.FornecedorId,Document=string.IsNullOrWhiteSpace(input.Estoque.Documento)?null:input.Estoque.Documento.Trim(),Reason=input.Estoque.Reason?.Trim(),Items=input.Estoque.Items,Mapping=input.ItensPedido});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.receber","compras.receber",input.Estoque.OperationId,hash,
            async(s,t)=>{await HeaderAsync(s,company,branch,input.PedidoId,false,t);},async(s,id,t)=>{
                var h=await HeaderAsync(s,company,branch,input.PedidoId,true,t);var detail=await DetailAsync(s,company,branch,h,t);ValidateReceipt(detail,input);
                await receipts.ReceiveInSessionAsync(s,actor,company,branch,input.Estoque,id,detail.Itens.GroupBy(x=>x.ProdutoId).ToDictionary(x=>x.Key,x=>x.First().UnidadeId),t);
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.pedido_recebimentos(empresa_id,estabelecimento_id,pedido_id,recebimento_id) VALUES(@Company,@Branch,@Order,@Receipt)",new{Company=company,Branch=branch,Order=h.Id,Receipt=id},s.Transaction,cancellationToken:t));
                for(var n=0;n<input.ItensPedido.Count;n++)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.recebimento_itens(empresa_id,estabelecimento_id,pedido_id,recebimento_id,sequencia,item_id,preco_unitario) VALUES(@Company,@Branch,@Order,@Receipt,@Sequence,@Item,@Price)",new{Company=company,Branch=branch,Order=h.Id,Receipt=id,Sequence=n+1,Item=input.ItensPedido[n],Price=detail.Itens.Single(x=>x.Id==input.ItensPedido[n]).PrecoUnitario},s.Transaction,cancellationToken:t));
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedidos SET versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=h.Id},s.Transaction,cancellationToken:t));await HistoryAsync(s,actor,company,branch,h.Id,"Recebimento vinculado",t);await PurchaseEventAsync(s,actor,company,branch,h.Id,"Recebimento vinculado",null,t);
            },ct,additionalPermissions:["estoque.movimentar"]);
    }
    public Task<OperationReceipt?> ReceiptStatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid key,Guid order,CancellationToken ct)=>transactions.ReadConfirmedAsync(actor,company,branch,["compras.receber","estoque.movimentar"],"compras.receber",key,
        async(s,t)=>{await HeaderAsync(s,company,branch,order,false,t);},async(s,result,t)=>{
            if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM compras.pedido_recebimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Order AND recebimento_id=@Receipt)",new{Company=company,Branch=branch,Order=order,Receipt=result},s.Transaction,cancellationToken:t)))throw new AccessDeniedException();return result;
        },ct);
    private static Task ResultAsync(DbSession s,Guid company,Guid branch,Guid result,Guid order,CancellationToken ct)=>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.operacao_resultados(empresa_id,estabelecimento_id,resultado_id,pedido_id) VALUES(@Company,@Branch,@Result,@Order)",new{Company=company,Branch=branch,Result=result,Order=order},s.Transaction,cancellationToken:ct));
    public Task<OperationReceipt?> OrderStatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,Guid key,Guid? order,CancellationToken ct)
    {
        if(kind is not ("compras.pedido.salvar" or "compras.pedido.cancelar" or "compras.pedido.enviar" or "compras.pedido.aprovar" or "compras.pedido.reprovar" or "compras.pedido.copiar"))throw new CatalogValidationException("Tipo de operação inválido.");
        return transactions.ReadConfirmedAsync(actor,company,branch,kind is "compras.pedido.aprovar" or "compras.pedido.reprovar"?["compras.consultar","compras.aprovar"]:kind is "compras.pedido.enviar" or "compras.pedido.copiar"?["compras.consultar","compras.gerir"]:["compras.gerir"],kind,key,
            async(s,t)=>{if(order is {} id)await HeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>
                await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT pedido_id FROM compras.operacao_resultados WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND resultado_id=@Result AND (CAST(@Order AS uuid) IS NULL OR pedido_id=@Order OR (@Copy AND EXISTS(SELECT 1 FROM compras.pedido_copias cp WHERE cp.empresa_id=@Company AND cp.estabelecimento_id=@Branch AND cp.pedido_id=compras.operacao_resultados.pedido_id AND cp.origem_id=@Order)))",new{Company=company,Branch=branch,Result=result,Order=order,Copy=kind=="compras.pedido.copiar"},s.Transaction,cancellationToken:t))??throw new AccessDeniedException(),ct);
    }
}

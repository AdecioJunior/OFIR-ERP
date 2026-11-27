using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed record PurchaseCopy(Guid OrigemId,long OrigemVersao);
public sealed record PurchaseApprovedLine(Guid Id,int Sequencia,Guid ProdutoId,Guid UnidadeId,string Produto,string Unidade,decimal Quantidade,decimal PrecoUnitario);
public sealed record PurchaseApprovedDocument(Guid PedidoId,long Numero,long Versao,string Referencia,Guid FornecedorId,string Fornecedor,DateOnly Prevista,PurchaseCopy? Copia,IReadOnlyList<PurchaseApprovedLine> Itens);
public sealed record PurchaseApproval(long Versao,Guid UsuarioId,string Executor,DateTime InstanteUtc,string Assinatura,PurchaseApprovedDocument Documento);
public sealed record PurchaseEvent(long Versao,string Evento,string? Motivo,string Executor,DateTime InstanteUtc);

public sealed partial class PurchaseOrderService
{
    private sealed record ApprovalRow(long Versao,Guid UsuarioId,string Executor,DateTime InstanteUtc,string Assinatura,string Documento);
    private static async Task<PurchaseApproval?> ReadPurchaseApprovalAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        var row=await s.Connection.QuerySingleOrDefaultAsync<ApprovalRow>(new CommandDefinition("""
            SELECT a.versao,a.usuario_id AS UsuarioId,u.nome AS Executor,a.instante_utc AS InstanteUtc,a.assinatura::text AS Assinatura,a.documento::text AS Documento
            FROM compras.pedido_aprovacoes a JOIN infra.usuarios u ON u.id=a.usuario_id
            WHERE a.empresa_id=@Company AND a.estabelecimento_id=@Branch AND a.pedido_id=@Id
            """,new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct));
        return row is null?null:new(row.Versao,row.UsuarioId,row.Executor,row.InstanteUtc,row.Assinatura,JsonSerializer.Deserialize<PurchaseApprovedDocument>(row.Documento)!);
    }
    private static Task PurchaseEventAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid id,string action,string? reason,CancellationToken ct)=>
        s.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO compras.pedido_eventos(empresa_id,estabelecimento_id,pedido_id,versao,usuario_id,evento,motivo)
            SELECT empresa_id,estabelecimento_id,id,versao,@Actor,@Action,@Reason FROM compras.pedidos
            WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id
            """,new{Company=company,Branch=branch,Id=id,Actor=AccessService.ActorId(actor),Action=action,Reason=reason},s.Transaction,cancellationToken:ct));
    public Task<Guid> SubmitPurchaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,Guid key,CancellationToken ct)
    {
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Order=id,Revision=version});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.pedido.enviar",key,hash,
            async(s,t)=>{await HeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var h=await HeaderAsync(s,company,branch,id,true,t);
                if(h.Cancelado||h.Aprovacao is not ("R" or "N")||h.Versao!=version)throw new CatalogConflictException();
                await ValidateApprovableAsync(s,company,branch,h,t);
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedidos SET aprovacao='P',versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:t));
                await ResultAsync(s,company,branch,result,id,t);await HistoryAsync(s,actor,company,branch,id,"Enviado para aprovação",t);await PurchaseEventAsync(s,actor,company,branch,id,"Enviado para aprovação",null,t);
            },ct,additionalPermissions:["compras.consultar"]);
    }
    private async Task<PurchaseDetail> ValidateApprovableAsync(DbSession s,Guid company,Guid branch,PurchaseHeader header,CancellationToken ct)
    {
        var detail=await DetailAsync(s,company,branch,header,ct);
        var supplier=await PartnerDirectory.ResolveAsync(s,company,header.FornecedorId,PartnerRole.Fornecedor,ct);
        if(!supplier.Ativo)throw new CatalogValidationException("Fornecedor inativo. Revise o pedido antes de aprovar.");
        if(detail.Itens.Count==0)throw new CatalogValidationException("Pedido sem itens para aprovar.");
        foreach(var line in detail.Itens)if(await PurchaseProductDirectory.RequireActiveUnitAsync(s,company,line.ProdutoId,ct)!=line.UnidadeId)throw new CatalogValidationException("Unidade base alterada. Revise o pedido antes de aprovar.");
        return await DetailAsync(s,company,branch,header with{Fornecedor=supplier.Codigo+" — "+supplier.Nome},ct);
    }
    public Task<Guid> DecidePurchaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,Guid key,bool approve,string? reason,CancellationToken ct)
    {
        reason=approve?null:PurchaseRules.Text(reason,300,"motivo da reprovação");
        var operation=approve?"compras.pedido.aprovar":"compras.pedido.reprovar";
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Order=id,Revision=version,Approve=approve,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.aprovar",operation,key,hash,
            async(s,t)=>{await HeaderAsync(s,company,branch,id,false,t);},async(s,result,t)=>{
                var h=await HeaderAsync(s,company,branch,id,true,t);
                if(h.Cancelado||h.Aprovacao!="P"||h.Versao!=version)throw new CatalogConflictException();
                if(approve){
                    var d=await ValidateApprovableAsync(s,company,branch,h,t);
                    var document=new PurchaseApprovedDocument(h.Id,h.Numero,h.Versao+1,h.Referencia,h.FornecedorId,d.Pedido.Fornecedor,DateOnly.FromDateTime(h.Prevista),d.Copia,
                        d.Itens.Select(x=>new PurchaseApprovedLine(x.Id,x.Sequencia,x.ProdutoId,x.UnidadeId,x.Produto,x.Unidade,PurchaseRules.Quantity(x.Quantidade),PurchaseRules.Price(x.PrecoUnitario))).ToArray());
                    await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO compras.pedido_aprovacoes(empresa_id,estabelecimento_id,pedido_id,versao,usuario_id,assinatura,documento)
                        VALUES(@Company,@Branch,@Id,@Version,@Actor,@Hash,CAST(@Document AS jsonb))
                        """,new{Company=company,Branch=branch,Id=id,Version=document.Versao,Actor=AccessService.ActorId(actor),Hash=PurchaseRules.Hash(document),Document=JsonSerializer.Serialize(document)},s.Transaction,cancellationToken:t));
                }
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE compras.pedidos SET aprovacao=@State,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new{Company=company,Branch=branch,Id=id,State=approve?"A":"N"},s.Transaction,cancellationToken:t));
                await ResultAsync(s,company,branch,result,id,t);await HistoryAsync(s,actor,company,branch,id,reason??"Pedido aprovado",t);await PurchaseEventAsync(s,actor,company,branch,id,approve?"Pedido aprovado":"Pedido reprovado",reason,t);
            },ct,additionalPermissions:["compras.consultar"]);
    }
    public Task<Guid> CopyPurchaseAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid sourceId,long version,Guid key,CancellationToken ct)
    {
        var hash=PurchaseRules.Hash(new{Version=1,Company=company,Branch=branch,Source=sourceId,Revision=version});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"compras.gerir","compras.pedido.copiar",key,hash,
            async(s,t)=>{await HeaderAsync(s,company,branch,sourceId,false,t);},async(s,id,t)=>{
                var h=await HeaderAsync(s,company,branch,sourceId,true,t);if(h.Versao!=version)throw new CatalogConflictException();
                var detail=await DetailAsync(s,company,branch,h,t);
                var input=NormalizePurchase(new(key,null,0,h.Referencia,h.FornecedorId,DateOnly.FromDateTime(h.Prevista),detail.Itens.Select(x=>new PurchaseItemInput(null,x.ProdutoId,x.Quantidade,x.PrecoUnitario)).ToArray()));
                await SaveInSessionAsync(actor,company,branch,input,id,s,t);
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.pedido_copias(empresa_id,estabelecimento_id,pedido_id,origem_id,origem_versao) VALUES(@Company,@Branch,@Id,@Source,@Version)",new{Company=company,Branch=branch,Id=id,Source=sourceId,Version=h.Versao},s.Transaction,cancellationToken:t));
                // SaveInSession já registrou criação/resultados/histórico na mesma transação.
            },ct,additionalPermissions:["compras.consultar"]);
    }
}

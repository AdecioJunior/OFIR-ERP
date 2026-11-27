using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Compras;
public sealed record PurchaseItemInput(Guid? Id,Guid ProdutoId,decimal Quantidade,decimal PrecoUnitario);
public sealed record PurchaseInput(Guid OperationId,Guid? Id,long Versao,string Referencia,Guid FornecedorId,DateOnly Prevista,IReadOnlyList<PurchaseItemInput> Itens);
public sealed record PurchaseHeader(Guid Id,long Numero,string Referencia,Guid FornecedorId,string Fornecedor,DateTime Prevista,bool Cancelado,long Versao,string Aprovacao)
{
    public string EstadoAprovacao=>Aprovacao switch{"R"=>"Rascunho","P"=>"Aguardando aprovação","A"=>"Aprovado","N"=>"Reprovado",_=>"Anterior ao fluxo de aprovação"};
    public bool PodeEditar=>!Cancelado&&Aprovacao!="A";
    public bool PodeReceber=>!Cancelado&&Aprovacao is "A" or "L";
}
public sealed class PurchaseLine
{
    public Guid Id{get;init;} public Guid PedidoId{get;init;} public int Sequencia{get;init;} public Guid ProdutoId{get;init;} public Guid UnidadeId{get;init;}
    public string Produto{get;set;}="";public string Unidade{get;set;}="";public bool Controlado{get;init;}public decimal Quantidade{get;init;}public decimal PrecoUnitario{get;init;}
    public decimal Recebida{get;set;}public decimal Pendente{get;set;}public decimal Cancelada{get;set;}
    public decimal Total=>PurchaseRules.Total(Quantidade,PrecoUnitario);
}
public sealed record PurchaseReceipt(Guid Id,long Numero,DateTime InstanteUtc);
public sealed record PurchaseDetail(PurchaseHeader Pedido,IReadOnlyList<PurchaseLine> Itens,IReadOnlyList<PurchaseReceipt> Recebimentos)
{
    public decimal Total=>Itens.Sum(x=>x.Total);
    public string Situacao=>Pedido.Cancelado?"Cancelado":!Pedido.PodeReceber?Pedido.EstadoAprovacao:Itens.All(x=>x.Recebida>=x.Quantidade)?"Recebido":Itens.Any(x=>x.Recebida>0)?"Parcialmente recebido":"Em aberto";
    public PurchaseApproval? Aprovacao{get;init;}
    public PurchaseCopy? Copia{get;init;}
    public IReadOnlyList<PurchaseEvent> Historico{get;init;}=[];
    public bool HasMoreHistory{get;init;}public int HistoryPage{get;init;}=1;
}
public sealed record PurchaseListRow(PurchaseHeader Pedido,string Situacao,decimal Total);
public sealed record PurchasePage(IReadOnlyList<PurchaseListRow> Rows,bool HasMore,int Page);
public sealed record PurchaseReceive(Guid PedidoId,ReceiptInput Estoque,IReadOnlyList<Guid> ItensPedido);
public static class PurchaseRules
{
    public static decimal Quantity(decimal x){if(x<=0 || x>StockMovementService.MaxQuantity || decimal.Round(x,6)!=x)throw new CatalogValidationException("Informe quantidade positiva na unidade base, até seis casas decimais.");return decimal.Parse(x.ToString("0.######",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);}
    public static decimal Price(decimal x){if(x<0 || x>999999999.999999m || decimal.Round(x,6)!=x)throw new CatalogValidationException("Informe preço unitário não negativo em R$, até seis casas decimais e dentro do limite.");return decimal.Parse(x.ToString("0.######",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);}
    public static decimal Total(decimal quantity,decimal price){try{var result=decimal.Round(checked(quantity*price),2,MidpointRounding.AwayFromZero);if(result>99999999999999.99m)throw new OverflowException();return result;}catch(OverflowException){throw new CatalogValidationException("Valor comercial ultrapassa o limite permitido.");}}
    internal static string Text(string? s,int max,string field){var value=s?.Trim()??"";if(value.Length<1||value.Length>max)throw new CatalogValidationException($"Informe {field} com até {max} caracteres.");return value;}
    internal static string Hash(object value)=>Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
public sealed partial class PurchaseOrderService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions,StockReceiptService receipts)
{
    private const string HeaderSql="""
        SELECT p.id,p.numero,p.referencia,p.fornecedor_id AS FornecedorId,f.codigo||' — '||f.nome AS Fornecedor,
            p.prevista::timestamp AS Prevista,p.cancelado,p.versao,p.aprovacao::text AS Aprovacao
        FROM compras.pedidos p JOIN infra.parceiros f ON f.empresa_id=p.empresa_id AND f.id=p.fornecedor_id
        WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch
        """;
    private static async Task<PurchaseHeader> HeaderAsync(DbSession s,Guid company,Guid branch,Guid id,bool locked,CancellationToken ct)=>
        await s.Connection.QuerySingleOrDefaultAsync<PurchaseHeader>(new CommandDefinition(HeaderSql+" AND p.id=@Id"+(locked?" FOR UPDATE OF p":""),new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    private async Task<PurchaseDetail> DetailAsync(DbSession s,Guid company,Guid branch,PurchaseHeader header,CancellationToken ct)
    {
        var lines=(await s.Connection.QueryAsync<PurchaseLine>(new CommandDefinition("""
            SELECT i.id,i.pedido_id AS PedidoId,i.sequencia,i.produto_id AS ProdutoId,i.unidade_id AS UnidadeId,
                p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,p.controla_lote AS Controlado,i.quantidade,i.preco_unitario AS PrecoUnitario
            FROM compras.pedido_itens i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id
            JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id
            WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.pedido_id=@Id ORDER BY i.sequencia
            """,new{Company=company,Branch=branch,Id=header.Id},s.Transaction,cancellationToken:ct))).AsList();
        var links=(await s.Connection.QueryAsync<Allocation>(new CommandDefinition("SELECT recebimento_id AS Receipt,sequencia,item_id AS Item FROM compras.recebimento_itens WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Id",new{Company=company,Branch=branch,Id=header.Id},s.Transaction,cancellationToken:ct))).AsList();
        var balances=await ReceiptBalanceDirectory.ReadAsync(s,company,branch,links.Select(x=>x.Receipt).Distinct().ToArray(),ct);
        foreach(var line in lines){line.Recebida=links.Where(x=>x.Item==line.Id).Sum(x=>balances.Single(b=>b.RecebimentoId==x.Receipt&&b.Sequencia==x.Sequencia).Liquida);var remaining=Math.Max(0,line.Quantidade-line.Recebida);line.Pendente=header.Cancelado?0:remaining;line.Cancelada=header.Cancelado?remaining:0;}
        var received=await receipts.HeadersInSessionAsync(s,company,branch,links.Select(x=>x.Receipt).Distinct().ToArray(),ct);
        var approval=await ReadPurchaseApprovalAsync(s,company,branch,header.Id,ct);
        if(approval is not null){
            header=header with{Fornecedor=approval.Documento.Fornecedor};
            foreach(var line in lines){var frozen=approval.Documento.Itens.Single(x=>x.Id==line.Id);line.Produto=frozen.Produto;line.Unidade=frozen.Unidade;}
        }
        var copy=await s.Connection.QuerySingleOrDefaultAsync<PurchaseCopy>(new CommandDefinition("SELECT origem_id AS OrigemId,origem_versao AS OrigemVersao FROM compras.pedido_copias WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Id",new{Company=company,Branch=branch,Id=header.Id},s.Transaction,cancellationToken:ct));
        return new(header,lines,received.Select(x=>new PurchaseReceipt(x.Id,x.Numero,x.InstanteUtc)).ToArray()){Aprovacao=approval,Copia=copy};
    }
    private sealed record Allocation(Guid Receipt,int Sequencia,Guid Item);
    public async Task<PurchaseDetail> DetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct,string permission="compras.consultar",int historyPage=1)
    {
        if(permission is not ("compras.consultar" or "compras.gerir" or "compras.receber"))throw new AccessDeniedException();
        if(historyPage is <1 or >100000)throw new CatalogValidationException("Página de histórico inválida.");
        await access.RequireAsync(actor,company,branch,permission,ct);await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var header=await HeaderAsync(s,company,branch,id,false,ct);var detail=await DetailAsync(s,company,branch,header,ct);
        var history=(await c.QueryAsync<PurchaseEvent>(new CommandDefinition("SELECT e.versao,e.evento,e.motivo,u.nome AS Executor,e.instante_utc AS InstanteUtc FROM compras.pedido_eventos e JOIN infra.usuarios u ON u.id=e.usuario_id WHERE e.empresa_id=@Company AND e.estabelecimento_id=@Branch AND e.pedido_id=@Id ORDER BY e.versao DESC LIMIT 11 OFFSET @Offset",new{Company=company,Branch=branch,Id=id,Offset=(historyPage-1)*10},tx,cancellationToken:ct))).AsList();
        return detail with{Historico=history.Take(10).ToArray(),HasMoreHistory=history.Count>10,HistoryPage=historyPage};
    }
    public async Task<PurchasePage> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,string? text,Guid? supplier,bool? canceled,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"compras.consultar",ct);if(page is <1 or >100000 || text?.Length>150)throw new CatalogValidationException("Filtros inválidos.");
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var headers=(await c.QueryAsync<PurchaseHeader>(new CommandDefinition(HeaderSql+" AND (CAST(@Text AS text) IS NULL OR strpos(lower(p.referencia),lower(@Text))>0) AND (CAST(@Supplier AS uuid) IS NULL OR p.fornecedor_id=@Supplier) AND (CAST(@Canceled AS boolean) IS NULL OR p.cancelado=@Canceled) ORDER BY p.numero DESC LIMIT 51 OFFSET @Offset",new{Company=company,Branch=branch,Text=string.IsNullOrWhiteSpace(text)?null:text.Trim(),Supplier=supplier,Canceled=canceled,Offset=(page-1)*50},tx,cancellationToken:ct))).AsList();
        var result=new List<PurchaseListRow>();foreach(var h in headers.Take(50)){var d=await DetailAsync(s,company,branch,h,ct);result.Add(new(d.Pedido,d.Situacao,d.Total));}return new(result,headers.Count>50,page);
    }
    public async Task<Guid?> ReceiptOriginAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid receipt,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"compras.consultar",ct);await using var c=await source.OpenConnectionAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT pedido_id FROM compras.pedido_recebimentos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND recebimento_id=@Receipt",new{Company=company,Branch=branch,Receipt=receipt},cancellationToken:ct));
    }
    private static async Task HistoryAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid id,string? reason,CancellationToken ct)=>await s.Connection.ExecuteAsync(new CommandDefinition("""
        INSERT INTO compras.pedido_historico(empresa_id,estabelecimento_id,pedido_id,versao,usuario_id,dados)
        SELECT p.empresa_id,p.estabelecimento_id,p.id,p.versao,@Actor,jsonb_build_object('pedido',to_jsonb(p),'itens',
            (SELECT jsonb_agg(to_jsonb(i) ORDER BY i.sequencia) FROM compras.pedido_itens i WHERE i.empresa_id=p.empresa_id AND i.pedido_id=p.id),'motivo',@Reason)
        FROM compras.pedidos p WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND p.id=@Id
        """,new{Company=company,Branch=branch,Id=id,Actor=AccessService.ActorId(actor),Reason=reason??""},s.Transaction,cancellationToken:ct));
}

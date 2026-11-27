using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed partial class PurchaseOrderService
{
    private const string RequisitionRead="compras.requisicoes.consultar";
    private const string RequisitionWrite="compras.requisicoes.gerir";
    private const string RequisitionSql="""
        SELECT r.id,r.numero,r.referencia,r.necessaria::timestamp AS Necessaria,r.justificativa,
            r.solicitante_id AS SolicitanteId,r.cancelada,r.versao,v.pedido_id AS PedidoId
        FROM compras.requisicoes r LEFT JOIN compras.requisicao_pedidos v
            ON v.empresa_id=r.empresa_id AND v.estabelecimento_id=r.estabelecimento_id AND v.requisicao_id=r.id
        WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch
        """;

    private static async Task<RequisitionHeader> RequisitionHeaderAsync(DbSession s,Guid company,Guid branch,Guid id,bool locked,CancellationToken ct)
    {
        // O lock é obtido antes da projeção do vínculo: o snapshot READ COMMITTED
        // seguinte precisa observar a conversão que terminou durante a espera.
        if(locked && !await s.Connection.QuerySingleOrDefaultAsync<bool>(new CommandDefinition(
            "SELECT true FROM compras.requisicoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id FOR UPDATE",
            new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct)))throw new AccessDeniedException();
        return await s.Connection.QuerySingleOrDefaultAsync<RequisitionHeader>(new CommandDefinition(RequisitionSql+" AND r.id=@Id",
            new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    }

    private static async Task<IReadOnlyList<RequisitionLine>> RequisitionLinesAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>
        (await s.Connection.QueryAsync<RequisitionLine>(new CommandDefinition("""
            SELECT i.id,i.sequencia,i.produto_id AS ProdutoId,i.unidade_id AS UnidadeId,
                p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,i.quantidade
            FROM compras.requisicao_itens i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id
            JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id
            WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.requisicao_id=@Id ORDER BY i.sequencia
            """,new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))).AsList();

    public async Task<RequisitionDetail> RequisitionDetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,int historyPage,CancellationToken ct)
    {
        if(historyPage is <1 or >100000)throw new CatalogValidationException("Página de histórico inválida.");
        await access.RequireAsync(actor,company,branch,RequisitionRead,ct);
        await using var c=await source.OpenConnectionAsync(ct);
        await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var header=await RequisitionHeaderAsync(s,company,branch,id,false,ct);
        var lines=await RequisitionLinesAsync(s,company,branch,id,ct);
        var events=(await c.QueryAsync<RequisitionEvent>(new CommandDefinition("""
            SELECT h.versao,h.evento,h.usuario_id AS UsuarioId,h.instante_utc AS InstanteUtc,h.motivo,u.nome AS Executor
            FROM compras.requisicao_historico h JOIN infra.usuarios u ON u.id=h.usuario_id
            WHERE h.empresa_id=@Company AND h.estabelecimento_id=@Branch AND h.requisicao_id=@Id ORDER BY h.versao DESC LIMIT 11 OFFSET @Offset
            """,new{Company=company,Branch=branch,Id=id,Offset=(historyPage-1)*10},tx,cancellationToken:ct))).AsList();
        return new(header,lines,events.Take(10).ToArray(),events.Count>10,historyPage);
    }

    public async Task<RequisitionPage> RequisitionsAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,string? text,string? state,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,RequisitionRead,ct);
        if(page is <1 or >100000 || text?.Length>150 || state is not (null or "" or "Aberta" or "Cancelada" or "Convertida"))throw new CatalogValidationException("Filtros de requisição inválidos.");
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<RequisitionHeader>(new CommandDefinition(RequisitionSql+"""
             AND (CAST(@Text AS text) IS NULL OR strpos(lower(r.referencia),lower(@Text))>0)
             AND (CAST(@State AS text) IS NULL OR @State='Aberta' AND NOT r.cancelada AND v.pedido_id IS NULL
                OR @State='Cancelada' AND r.cancelada OR @State='Convertida' AND v.pedido_id IS NOT NULL)
             ORDER BY r.numero DESC LIMIT 51 OFFSET @Offset
            """,new{Company=company,Branch=branch,Text=string.IsNullOrWhiteSpace(text)?null:text.Trim(),State=string.IsNullOrEmpty(state)?null:state,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }

    public async Task<Guid?> RequisitionOriginAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid order,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,RequisitionRead,ct);
        await access.RequireAsync(actor,company,branch,"compras.consultar",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT requisicao_id FROM compras.requisicao_pedidos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Order",
            new{Company=company,Branch=branch,Order=order},cancellationToken:ct));
    }

    private static Task RequisitionResultAsync(DbSession s,Guid company,Guid branch,Guid result,Guid id,Guid? order,CancellationToken ct)=>
        s.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO compras.requisicao_resultados(empresa_id,estabelecimento_id,resultado_id,requisicao_id,pedido_id)
            VALUES(@Company,@Branch,@Result,@Id,@Order)
            """,new{Company=company,Branch=branch,Result=result,Id=id,Order=order},s.Transaction,cancellationToken:ct));

    private static Task RequisitionHistoryAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid id,string action,string? reason,CancellationToken ct)=>
        s.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO compras.requisicao_historico(empresa_id,estabelecimento_id,requisicao_id,versao,usuario_id,evento,motivo,dados)
            SELECT r.empresa_id,r.estabelecimento_id,r.id,r.versao,@Actor,@Action,@Reason,
                jsonb_build_object('requisicao',to_jsonb(r),'itens',
                    (SELECT jsonb_agg(to_jsonb(i) ORDER BY i.sequencia) FROM compras.requisicao_itens i WHERE i.empresa_id=r.empresa_id AND i.requisicao_id=r.id),
                    'pedidoId',(SELECT pedido_id FROM compras.requisicao_pedidos v WHERE v.empresa_id=r.empresa_id AND v.requisicao_id=r.id))
            FROM compras.requisicoes r WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.id=@Id
            """,new{Company=company,Branch=branch,Id=id,Actor=AccessService.ActorId(actor),Action=action,Reason=reason},s.Transaction,cancellationToken:ct));
}

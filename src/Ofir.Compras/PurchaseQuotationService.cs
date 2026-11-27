using System.Security.Claims;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Compras;

public sealed partial class PurchaseOrderService
{
    private const string QuotationSql="""
        SELECT c.id,c.numero,c.referencia,c.requisicao_id AS RequisicaoId,c.requisicao_versao AS RequisicaoVersao,
            r.referencia AS RequisicaoReferencia,r.versao AS RequisicaoVersaoAtual,(NOT r.cancelada AND rp.pedido_id IS NULL) AS RequisicaoAberta,
            c.cancelada,c.versao,c.proposta_escolhida_id AS PropostaEscolhidaId,c.pedido_id AS PedidoId
        FROM compras.cotacoes c JOIN compras.requisicoes r ON r.empresa_id=c.empresa_id AND r.estabelecimento_id=c.estabelecimento_id AND r.id=c.requisicao_id
        LEFT JOIN compras.requisicao_pedidos rp ON rp.empresa_id=r.empresa_id AND rp.estabelecimento_id=r.estabelecimento_id AND rp.requisicao_id=r.id
        WHERE c.empresa_id=@Company AND c.estabelecimento_id=@Branch
        """;
    private static async Task<QuotationHeader> QuotationHeaderAsync(DbSession s,Guid company,Guid branch,Guid id,bool locked,CancellationToken ct)
    {
        if(locked){
            var prior=await QuotationHeaderAsync(s,company,branch,id,false,ct);
            await RequisitionHeaderAsync(s,company,branch,prior.RequisicaoId,true,ct);
            await s.Connection.ExecuteAsync(new CommandDefinition("SELECT 1 FROM compras.cotacoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id FOR UPDATE",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct));
        }
        return await s.Connection.QuerySingleOrDefaultAsync<QuotationHeader>(new CommandDefinition(QuotationSql+" AND c.id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))??throw new AccessDeniedException();
    }
    private async Task RequireQuotationReadAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"compras.consultar",ct);
        await access.RequireAsync(actor,company,branch,RequisitionRead,ct);
    }
    public async Task<LookupPage> RequisitionChoicesAsync(ClaimsPrincipal actor,Guid company,Guid branch,LookupSearch search,CancellationToken ct)
    {
        await RequireQuotationReadAsync(actor,company,branch,ct);LookupRules.Validate(search);
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<LookupOption>(new CommandDefinition("""
            SELECT r.id,lpad(r.numero::text,6,'0')||' — '||r.referencia AS Label,NULL::uuid AS ParentId,NULL::text AS Unit,false AS Controlled
            FROM compras.requisicoes r WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND NOT r.cancelada
                AND NOT EXISTS(SELECT 1 FROM compras.requisicao_pedidos p WHERE p.empresa_id=r.empresa_id AND p.requisicao_id=r.id)
                AND (CAST(@Id AS uuid) IS NULL OR r.id=@Id) AND (CAST(@Text AS text) IS NULL OR strpos(lower(r.referencia||' '||r.numero::text),lower(@Text))>0)
            ORDER BY r.numero DESC LIMIT 51 OFFSET @Offset
            """,new{Company=company,Branch=branch,search.Id,Text=string.IsNullOrWhiteSpace(search.Text)?null:search.Text.Trim(),Offset=(search.Page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }
    private static void RequireQuotationAvailable(QuotationHeader h,long version)
    {
        if(h.Versao!=version)throw new CatalogConflictException();
        if(!h.Disponivel)throw new CatalogValidationException($"Cotação indisponível: {h.Situacao}. Consulte a requisição; cancele a cotação anterior e abra outra para a versão atual quando necessário.");
    }
    private static async Task<IReadOnlyList<QuotationLine>> QuotationLinesAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>
        (await s.Connection.QueryAsync<QuotationLine>(new CommandDefinition("""
            SELECT i.id,i.origem_item_id AS OrigemItemId,i.sequencia,i.produto_id AS ProdutoId,i.unidade_id AS UnidadeId,
                p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,i.quantidade
            FROM compras.cotacao_itens i JOIN est.produtos p ON p.empresa_id=i.empresa_id AND p.id=i.produto_id
            JOIN est.unidades u ON u.empresa_id=i.empresa_id AND u.id=i.unidade_id
            WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.cotacao_id=@Id ORDER BY i.sequencia
            """,new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))).AsList();
    private static async Task<IReadOnlyList<QuotationProposal>> QuotationProposalsAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>
        (await s.Connection.QueryAsync<QuotationProposal>(new CommandDefinition("""
            SELECT p.id,p.fornecedor_id AS FornecedorId,f.codigo||' — '||f.nome AS Fornecedor,f.ativo AS FornecedorAtivo,
                p.referencia,p.prevista::timestamp AS Prevista,p.validade::timestamp AS Validade,p.condicoes,p.versao,
                coalesce(p.validade<(CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo')::date,false) AS Vencida
            FROM compras.cotacao_propostas p JOIN infra.parceiros f ON f.empresa_id=p.empresa_id AND f.id=p.fornecedor_id
            WHERE p.empresa_id=@Company AND p.estabelecimento_id=@Branch AND p.cotacao_id=@Id ORDER BY f.codigo,p.id
            """,new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))).AsList();
    private static async Task<IReadOnlyList<QuotationPrice>> QuotationPricesAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>
        (await s.Connection.QueryAsync<QuotationPrice>(new CommandDefinition("SELECT proposta_id AS PropostaId,item_id AS ItemId,preco_unitario AS PrecoUnitario FROM compras.cotacao_precos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND cotacao_id=@Id",new{Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct))).AsList();
    public async Task<QuotationDetail> QuotationDetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,int historyPage,CancellationToken ct)
    {
        await RequireQuotationReadAsync(actor,company,branch,ct);
        if(historyPage is <1 or >100000)throw new CatalogValidationException("Página de histórico inválida.");
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);var s=new DbSession(c,tx);
        var header=await QuotationHeaderAsync(s,company,branch,id,false,ct);
        var lines=await QuotationLinesAsync(s,company,branch,id,ct);var proposals=await QuotationProposalsAsync(s,company,branch,id,ct);var prices=await QuotationPricesAsync(s,company,branch,id,ct);
        var history=(await c.QueryAsync<QuotationEvent>(new CommandDefinition("""
            SELECT h.versao,h.evento,u.nome AS Executor,h.instante_utc AS InstanteUtc,h.motivo,h.dados::text AS Dados
            FROM compras.cotacao_historico h JOIN infra.usuarios u ON u.id=h.usuario_id
            WHERE h.empresa_id=@Company AND h.estabelecimento_id=@Branch AND h.cotacao_id=@Id ORDER BY h.versao DESC LIMIT 11 OFFSET @Offset
            """,new{Company=company,Branch=branch,Id=id,Offset=(historyPage-1)*10},tx,cancellationToken:ct))).AsList();
        return new(header,lines,proposals,prices,history.Take(10).ToArray(),history.Count>10,historyPage);
    }
    public async Task<QuotationPage> QuotationsAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,string? text,Guid? requisition,CancellationToken ct)
    {
        await RequireQuotationReadAsync(actor,company,branch,ct);
        if(page is <1 or >100000||text?.Length>150)throw new CatalogValidationException("Filtros de cotação inválidos.");
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<QuotationHeader>(new CommandDefinition(QuotationSql+" AND (CAST(@Text AS text) IS NULL OR strpos(lower(c.referencia),lower(@Text))>0) AND (CAST(@Request AS uuid) IS NULL OR c.requisicao_id=@Request) ORDER BY c.numero DESC LIMIT 51 OFFSET @Offset",new{Company=company,Branch=branch,Request=requisition,Text=string.IsNullOrWhiteSpace(text)?null:text.Trim(),Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
    public async Task<Guid?> QuotationOriginAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid order,CancellationToken ct)
    {
        await RequireQuotationReadAsync(actor,company,branch,ct);await using var c=await source.OpenConnectionAsync(ct);
        return await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT id FROM compras.cotacoes WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND pedido_id=@Order",new{Company=company,Branch=branch,Order=order},cancellationToken:ct));
    }
    private static Task QuotationResultAsync(DbSession s,Guid company,Guid branch,Guid result,Guid id,Guid? order,CancellationToken ct)=>
        s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO compras.cotacao_resultados(empresa_id,estabelecimento_id,resultado_id,cotacao_id,pedido_id) VALUES(@Company,@Branch,@Result,@Id,@Order)",new{Company=company,Branch=branch,Result=result,Id=id,Order=order},s.Transaction,cancellationToken:ct));
    private static Task QuotationHistoryAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,Guid id,string action,string? reason,Guid? proposal,CancellationToken ct)=>
        s.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO compras.cotacao_historico(empresa_id,estabelecimento_id,cotacao_id,versao,usuario_id,evento,motivo,dados)
            SELECT c.empresa_id,c.estabelecimento_id,c.id,c.versao,@Actor,@Action,@Reason,
                jsonb_build_object('cotacao',to_jsonb(c),'proposta',(SELECT jsonb_build_object('id',p.id,'fornecedorId',p.fornecedor_id,
                    'referencia',p.referencia,'prevista',p.prevista,'validade',p.validade,'condicoes',p.condicoes,
                    'precos',(SELECT jsonb_agg(jsonb_build_object('itemId',v.item_id,'precoUnitario',v.preco_unitario) ORDER BY v.item_id)
                        FROM compras.cotacao_precos v WHERE v.empresa_id=p.empresa_id AND v.proposta_id=p.id))
                    FROM compras.cotacao_propostas p WHERE p.empresa_id=c.empresa_id AND p.cotacao_id=c.id AND p.id=@Proposal))
            FROM compras.cotacoes c WHERE c.empresa_id=@Company AND c.estabelecimento_id=@Branch AND c.id=@Id
            """,new{Company=company,Branch=branch,Id=id,Actor=AccessService.ActorId(actor),Action=action,Reason=reason,Proposal=proposal},s.Transaction,cancellationToken:ct));
    public Task<OperationReceipt?> QuotationStatusAsync(ClaimsPrincipal actor,Guid company,Guid branch,string kind,Guid key,Guid? id,Guid? requisition,CancellationToken ct)
    {
        if(kind is not ("compras.cotacao.criar" or "compras.cotacao.proposta.salvar" or "compras.cotacao.cancelar" or "compras.cotacao.escolher"))throw new CatalogValidationException("Tipo de operação inválido.");
        return transactions.ReadConfirmedAsync(actor,company,branch,["compras.consultar","compras.gerir",RequisitionRead],kind,key,
            async(s,t)=>{if(id is {} quote)await QuotationHeaderAsync(s,company,branch,quote,false,t);if(requisition is {} req)await RequisitionHeaderAsync(s,company,branch,req,false,t);},async(s,result,t)=>
                await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
                    SELECT CASE WHEN @Choice THEN v.pedido_id ELSE v.cotacao_id END FROM compras.cotacao_resultados v
                    JOIN compras.cotacoes c ON c.empresa_id=v.empresa_id AND c.estabelecimento_id=v.estabelecimento_id AND c.id=v.cotacao_id
                    WHERE v.empresa_id=@Company AND v.estabelecimento_id=@Branch AND v.resultado_id=@Result
                        AND (CAST(@Id AS uuid) IS NULL OR v.cotacao_id=@Id) AND (CAST(@Request AS uuid) IS NULL OR c.requisicao_id=@Request)
                    """,new{Company=company,Branch=branch,Result=result,Id=id,Request=requisition,Choice=kind=="compras.cotacao.escolher"},s.Transaction,cancellationToken:t))??throw new AccessDeniedException(),ct);
    }
}

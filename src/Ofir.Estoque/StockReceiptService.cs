using System.Globalization;
using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record ReceiptItemInput(Guid ProdutoId,decimal Quantity,Guid? DepositoId=null,Guid? LoteId=null,Guid? EnderecoId=null);
public sealed record ReceiptInput(Guid OperationId,Guid DepositoId,Guid? FornecedorId,string? Documento,string Reason,IReadOnlyList<ReceiptItemInput> Items);
public sealed record ReceiptRow(Guid Id,long Numero,string? Fornecedor,string? Documento,DateTime InstanteUtc,int Itens);
public sealed record ReceiptLine(int Sequencia,Guid MovimentoId,string Produto,string Unidade,string Deposito,string Lote,string Endereco,decimal Quantity,decimal Estornada);
public sealed record ReceiptActivity(Guid Id,string Kind,int? Item,Guid? MovementId,decimal? Quantity,string? Unit,string Actor,DateTime AtUtc);
public sealed record ReceiptDetail(ReceiptRow Receipt,string DepositoPadrao,string Reason,string Executor,IReadOnlyList<ReceiptLine> Items)
{
    public StockPage<ReceiptActivity> Activity{get;init;}=new([],false,1);
}

public sealed class StockReceiptService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public const int MaxItems=100;
    private sealed record Normalized(ReceiptInput Input,string Reason,string? Document);
    private sealed record Resolved(int Sequence,ReceiptItemInput Item,StockPositionInfo Position);
    private sealed record Resources(bool DefaultActive,PartnerRow? Supplier,IReadOnlyList<Resolved> Items);
    private static Normalized Normalize(ReceiptInput input)
    {
        if(input.OperationId==Guid.Empty || input.DepositoId==Guid.Empty || input.FornecedorId==Guid.Empty)throw new CatalogValidationException("Informe o depósito padrão e identificadores válidos para a entrada.");
        if(input.Items.Count is <1 or >MaxItems)throw new CatalogValidationException($"Inclua de 1 a {MaxItems} itens no recebimento.");
        var reason=StockLedger.Reason(input.Reason);var document=input.Documento?.Trim();if(string.IsNullOrEmpty(document))document=null;
        if(document?.Length>120)throw new CatalogValidationException("Informe uma referência de documento com até 120 caracteres.");
        for(var i=0;i<input.Items.Count;i++){
            var line=input.Items[i];
            if(line.ProdutoId==Guid.Empty || line.DepositoId==Guid.Empty || line.LoteId==Guid.Empty || line.EnderecoId==Guid.Empty)throw new CatalogValidationException($"Item {i+1}: selecione material e posição válidos.");
            try{StockLedger.Quantity(line.Quantity);}catch(CatalogValidationException e){throw new CatalogValidationException($"Item {i+1}: {e.Message}");}
        }
        return new(input,reason,document);
    }
    private static async Task<Resources> ResolveAsync(DbSession s,Guid company,Guid branch,Normalized normalized,CancellationToken ct)
    {
        var input=normalized.Input;
        var depotActive=await s.Connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition("SELECT ativo FROM est.depositos WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Depot FOR SHARE",new {Company=company,Branch=branch,Depot=input.DepositoId},s.Transaction,cancellationToken:ct));
        if(depotActive is null)throw new AccessDeniedException();
        var supplier=input.FornecedorId is {} supplierId?await PartnerDirectory.ResolveAsync(s,company,supplierId,PartnerRole.Fornecedor,ct):null;
        var resolved=new List<Resolved>();
        // Resolver e gravar posições em ordem estável, independente da ordem visual da nota.
        foreach(var pair in input.Items.Select((item,i)=>(Item:item,Sequence:i+1)).OrderBy(x=>x.Item.DepositoId??input.DepositoId).ThenBy(x=>x.Item.ProdutoId).ThenBy(x=>x.Item.LoteId).ThenBy(x=>x.Item.EnderecoId)){
            var line=pair.Item;
            var position=await StockPositionResolver.ResolveAsync(s,company,branch,new(line.DepositoId??input.DepositoId,line.ProdutoId,line.LoteId,line.EnderecoId),ct,$"Item {pair.Sequence}");
            resolved.Add(new(pair.Sequence,line,position));
        }
        return new(depotActive.Value,supplier,resolved);
    }
    private static void RequireActive(Resources resources)
    {
        if(!resources.DefaultActive)throw new CatalogValidationException("O depósito padrão precisa estar ativo.");
        if(resources.Supplier is {Ativo:false})throw new CatalogValidationException("O fornecedor precisa estar ativo para um novo recebimento.");
        foreach(var line in resources.Items)if(!line.Position.Active)throw new CatalogValidationException($"Item {line.Sequence}: os cadastros da posição precisam estar ativos.");
    }
    public async Task ReviewAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReceiptInput input,CancellationToken ct)
    {
        var normalized=Normalize(input);await access.RequireAsync(actor,company,branch,"estoque.movimentar",ct);
        await using var connection=await source.OpenConnectionAsync(ct);await using var tx=await connection.BeginTransactionAsync(ct);
        RequireActive(await ResolveAsync(new(connection,tx),company,branch,normalized,ct));
        // Prévia sem reivindicar chave, gravar dados ou prometer disponibilidade futura.
    }
    public Task<Guid> ReceiveAsync(ClaimsPrincipal actor,Guid company,Guid branch,ReceiptInput input,CancellationToken ct)
    {
        var normalized=Normalize(input);
        var hash=StockLedger.Hash(new {Version=1,Company=company,Branch=branch,input.DepositoId,input.FornecedorId,Documento=normalized.Document,Reason=normalized.Reason,
            Items=input.Items.Select((item,i)=>new {Sequence=i+1,item.ProdutoId,Quantity=StockLedger.Quantity(item.Quantity),item.DepositoId,item.LoteId,item.EnderecoId}).ToArray()});
        Resources? resources=null;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.movimentar","estoque.recebimento",input.OperationId,hash,
            async(s,t)=>{resources=await ResolveAsync(s,company,branch,normalized,t);},async(s,id,token)=>{
                RequireActive(resources!);
                await CreateReceiptAsync(s,actor,company,branch,input,normalized,resources!,id,token);
            },ct);
    }
    // O proprietário externo controla commit/rollback; nenhuma transação independente.
    public async Task ReceiveInSessionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,ReceiptInput input,Guid id,IReadOnlyDictionary<Guid,Guid> expectedUnits,CancellationToken ct)
    {
        await AccessService.RequireInSessionAsync(s,actor,company,branch,"estoque.movimentar",ct);
        var normalized=Normalize(input);var resources=await ResolveAsync(s,company,branch,normalized,ct);RequireActive(resources);
        foreach(var line in resources.Items)if(!expectedUnits.TryGetValue(line.Item.ProdutoId,out var unit)||line.Position.UnidadeId!=unit)throw new CatalogValidationException("Unidade base do material alterada. Confira o pedido antes de receber.");
        await CreateReceiptAsync(s,actor,company,branch,input,normalized,resources,id,ct);
    }
    public async Task ReviewInSessionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,ReceiptInput input,IReadOnlyDictionary<Guid,Guid> expectedUnits,CancellationToken ct)
    {
        await AccessService.RequireInSessionAsync(s,actor,company,branch,"estoque.movimentar",ct);
        var normalized=Normalize(input);var resources=await ResolveAsync(s,company,branch,normalized,ct);RequireActive(resources);
        foreach(var line in resources.Items)if(!expectedUnits.TryGetValue(line.Item.ProdutoId,out var unit)||line.Position.UnidadeId!=unit)throw new CatalogValidationException("Unidade base do material alterada. Confira o pedido antes de receber.");
    }
    private static async Task CreateReceiptAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,ReceiptInput input,Normalized normalized,Resources resources,Guid id,CancellationToken token)
    {
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.recebimentos(id,empresa_id,estabelecimento_id,deposito_padrao_id,fornecedor_id,documento_referencia,motivo,operacao_id,usuario_id)
                    VALUES(@Id,@Company,@Branch,@Depot,@Supplier,@Document,@Reason,@Key,@Actor)
                    """,new {Id=id,Company=company,Branch=branch,Depot=input.DepositoId,Supplier=input.FornecedorId,Document=normalized.Document,Reason=normalized.Reason,Key=input.OperationId,Actor=AccessService.ActorId(actor)},s.Transaction,cancellationToken:token));
                foreach(var line in resources.Items.OrderBy(x=>x.Position.DepositoId).ThenBy(x=>x.Position.ProdutoId).ThenBy(x=>x.Position.LoteId).ThenBy(x=>x.Position.EnderecoId).ThenBy(x=>x.Sequence)){
                    var p=line.Position;var movement=Guid.NewGuid();
                    var changed=await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual)
                        VALUES(@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Quantity)
                        ON CONFLICT(empresa_id,deposito_id,produto_id,lote_id,endereco_id) DO UPDATE
                            SET saldo_atual=est.saldos_estoque.saldo_atual+@Quantity,ultima_movimentacao_utc=clock_timestamp()
                            WHERE est.saldos_estoque.saldo_atual<=@Max-@Quantity
                        """,new {Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Quantity=line.Item.Quantity,Max=StockMovementService.MaxQuantity},s.Transaction,cancellationToken:token));
                    if(changed==0)throw new CatalogValidationException($"Item {line.Sequence}: a entrada ultrapassa o limite de saldo da posição. Nenhum item foi gravado.");
                    if(changed!=1)throw new InvalidOperationException("Violação da unicidade da posição de estoque.");
                    await StockLedger.MovementAsync(s,movement,company,branch,p,"E",line.Item.Quantity,normalized.Reason,AccessService.ActorId(actor),movement,null,null,token);
                    await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.recebimento_itens(empresa_id,estabelecimento_id,recebimento_id,sequencia,movimento_id) VALUES(@Company,@Branch,@Receipt,@Sequence,@Movement)",new {Company=company,Branch=branch,Receipt=id,line.Sequence,Movement=movement},s.Transaction,cancellationToken:token));
                    if(input.FornecedorId.HasValue || normalized.Document is not null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.entrada_origens(empresa_id,estabelecimento_id,movimento_id,fornecedor_id,documento_referencia) VALUES(@Company,@Branch,@Movement,@Supplier,@Document)",new {Company=company,Branch=branch,Movement=movement,Supplier=input.FornecedorId,Document=normalized.Document},s.Transaction,cancellationToken:token));
                }
    }
    private const string ReadHeader="""
        SELECT r.id,r.numero,p.codigo||' — '||p.nome AS Fornecedor,r.documento_referencia AS Documento,r.instante_utc AS InstanteUtc,
            (SELECT count(*)::int FROM est.recebimento_itens i WHERE i.empresa_id=r.empresa_id AND i.recebimento_id=r.id) AS Itens
        FROM est.recebimentos r LEFT JOIN infra.parceiros p ON p.empresa_id=r.empresa_id AND p.id=r.fornecedor_id
        WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch
        """;
    public async Task<IReadOnlyList<ReceiptRow>> HeadersInSessionAsync(DbSession s,Guid company,Guid branch,Guid[] ids,CancellationToken ct)=>
        (await s.Connection.QueryAsync<ReceiptRow>(new CommandDefinition(ReadHeader+" AND r.id=ANY(@Ids) ORDER BY r.numero",new{Company=company,Branch=branch,Ids=ids},s.Transaction,cancellationToken:ct))).AsList();
    public async Task<StockPage<ReceiptRow>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);if(page is <1 or >100000)throw new CatalogValidationException("Página inválida.");
        await using var connection=await source.OpenConnectionAsync(ct);
        var rows=(await connection.QueryAsync<ReceiptRow>(new CommandDefinition(ReadHeader+" ORDER BY r.numero DESC OFFSET @Offset LIMIT 51",new {Company=company,Branch=branch,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
    public async Task<ReceiptDetail?> DetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct,int historyPage=1)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        if(historyPage is <1 or >100000)throw new CatalogValidationException("Página de histórico inválida.");
        await using var connection=await source.OpenConnectionAsync(ct);await using var tx=await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var args=new {Company=company,Branch=branch,Id=id};
        var header=await connection.QuerySingleOrDefaultAsync<ReceiptRow>(new CommandDefinition(ReadHeader+" AND r.id=@Id",args,tx,cancellationToken:ct));if(header is null)return null;
        var info=await connection.QuerySingleAsync<ReceiptInfo>(new CommandDefinition("SELECT d.codigo||' — '||d.nome AS Depot,r.motivo AS Reason,u.nome AS Executor FROM est.recebimentos r JOIN est.depositos d ON d.empresa_id=r.empresa_id AND d.id=r.deposito_padrao_id JOIN infra.usuarios u ON u.id=r.usuario_id WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.id=@Id",args,tx,cancellationToken:ct));
        var lines=(await connection.QueryAsync<ReceiptLine>(new CommandDefinition("""
            SELECT i.sequencia,m.id AS MovimentoId,p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,d.codigo||' — '||d.nome AS Deposito,
                l.codigo||' — '||l.nome AS Lote,e.codigo||' — '||e.nome AS Endereco,m.quantidade AS Quantity,coalesce(c.quantidade_estornada,0) AS Estornada
            FROM est.recebimento_itens i JOIN est.movimentos m ON m.empresa_id=i.empresa_id AND m.id=i.movimento_id
            JOIN est.produtos p ON p.empresa_id=m.empresa_id AND p.id=m.produto_id JOIN est.unidades u ON u.empresa_id=m.empresa_id AND u.id=m.unidade_id
            JOIN est.depositos d ON d.empresa_id=m.empresa_id AND d.id=m.deposito_id JOIN est.lotes l ON l.empresa_id=m.empresa_id AND l.id=m.lote_id
            JOIN est.enderecos e ON e.empresa_id=m.empresa_id AND e.id=m.endereco_id LEFT JOIN est.controles_estorno c ON c.empresa_id=m.empresa_id AND c.movimento_id=m.id
            WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.recebimento_id=@Id ORDER BY i.sequencia
            """,args,tx,cancellationToken:ct))).AsList();
        var events=(await connection.QueryAsync<ReceiptActivity>(new CommandDefinition("""
            SELECT * FROM (
                SELECT r.id,'Confirmacao' AS Kind,CAST(NULL AS integer) AS Item,CAST(NULL AS uuid) AS MovementId,
                    CAST(NULL AS numeric) AS Quantity,CAST(NULL AS text) AS Unit,u.nome AS Actor,r.instante_utc AS AtUtc
                FROM est.recebimentos r JOIN infra.usuarios u ON u.id=r.usuario_id
                WHERE r.empresa_id=@Company AND r.estabelecimento_id=@Branch AND r.id=@Id
                UNION ALL
                SELECT m.id,'Estorno',i.sequencia,m.id,m.quantidade,un.codigo,u.nome,m.instante_utc
                FROM est.recebimento_itens i JOIN est.movimentos m ON m.empresa_id=i.empresa_id
                    AND m.estabelecimento_id=i.estabelecimento_id AND m.movimento_origem_id=i.movimento_id
                JOIN infra.usuarios u ON u.id=m.usuario_id JOIN est.unidades un ON un.empresa_id=m.empresa_id AND un.id=m.unidade_id
                WHERE i.empresa_id=@Company AND i.estabelecimento_id=@Branch AND i.recebimento_id=@Id
            ) events ORDER BY AtUtc DESC,id DESC OFFSET @Offset LIMIT 11
            """,new{Company=company,Branch=branch,Id=id,Offset=(historyPage-1)*10},tx,cancellationToken:ct))).AsList();
        return new(header,info.Depot,info.Reason,info.Executor,lines){Activity=new(events.Take(10).ToArray(),events.Count>10,historyPage)};
    }
    private sealed record ReceiptInfo(string Depot,string Reason,string Executor);
}

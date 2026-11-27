using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public enum StockMovementType { Entrada=1, Saida=2 }
public sealed record StockPosition(Guid DepositoId,Guid ProdutoId,Guid? LoteId,Guid? EnderecoId);
public sealed record StockEntryOrigin(Guid? FornecedorId=null,string? Documento=null);
public sealed record StockMovementInput(Guid OperationId,StockMovementType Type,StockPosition Position,decimal Quantity,string Reason,StockEntryOrigin? Origem=null);
public sealed class StockInsufficientException : Exception;
public sealed record StockFilter(Guid? DepositoId=null,Guid? ProdutoId=null,int Page=1,Guid? FornecedorId=null);
public sealed record StockPage<T>(IReadOnlyList<T> Rows,bool HasMore,int Page);
public sealed record StockPositionRow(Guid DepositoId,Guid ProdutoId,Guid LoteId,Guid EnderecoId,string Deposito,string Produto,
    string Lote,string Endereco,string Unidade,decimal Fisico,decimal Reservado,decimal Bloqueado,decimal Disponivel,string Qualidade,DateTime? Validade,bool Apto);
public sealed record StockMovementRow(Guid Id,Guid OperacaoId,string Tipo,decimal Quantidade,string Unidade,string Deposito,
    string Produto,string Lote,string Endereco,string Motivo,DateTime InstanteUtc,Guid? OrigemId,Guid? ReservaId,decimal Estornada,Guid? TransferenciaId,Guid? ProducaoId=null,decimal? SaldoFisico=null);
public sealed record StockProductOption(Guid Id,string Label,string Unidade,bool Controlado);
public sealed record StockDepotOption(Guid Id,string Label,bool Controlado);
public sealed record StockChildOption(Guid Id,Guid ParentId,string Label,bool Padrao);
public sealed record StockOptions(IReadOnlyList<StockProductOption> Products,IReadOnlyList<StockDepotOption> Depots,
    IReadOnlyList<StockChildOption> Lots,IReadOnlyList<StockChildOption> Addresses);

public sealed partial class StockMovementService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public const decimal MaxQuantity=99999999999999.999999m;
    public const int PageSize=50;

    public Task<Guid> MoveAsync(ClaimsPrincipal actor,Guid company,Guid branch,StockMovementInput input,CancellationToken ct)
    {
        if(!Enum.IsDefined(input.Type) || input.OperationId==Guid.Empty || input.Position.DepositoId==Guid.Empty || input.Position.ProdutoId==Guid.Empty)
            throw new CatalogValidationException("Informe tipo, depósito, produto e identificador válidos.");
        if(input.Quantity<=0 || input.Quantity>MaxQuantity || decimal.Round(input.Quantity,6)!=input.Quantity)
            throw new CatalogValidationException("Informe uma quantidade positiva com até seis casas decimais, dentro do limite permitido.");
        var reason=input.Reason.Trim();
        if(reason.Length is <1 or >300) throw new CatalogValidationException("Informe um motivo de até 300 caracteres, sem dados pessoais desnecessários.");
        var supplierId=input.Origem?.FornecedorId;var document=input.Origem?.Documento?.Trim();
        if(string.IsNullOrEmpty(document)) document=null;
        if(supplierId==Guid.Empty || document?.Length>120) throw new CatalogValidationException("Informe fornecedor válido e referência de documento de até 120 caracteres.");
        var hasOrigin=supplierId.HasValue || document is not null;
        if(hasOrigin && input.Type!=StockMovementType.Entrada) throw new CatalogValidationException("Fornecedor e documento de origem se aplicam somente a entradas.");
        // Contrato canônico v1: ordem dos campos e decimal textual invariável, sem depender de JSON recebido.
        var canonical=hasOrigin?JsonSerializer.Serialize(new { Version=2,Company=company,Branch=branch,Type=(int)input.Type,
            input.Position.DepositoId,input.Position.ProdutoId,input.Position.LoteId,input.Position.EnderecoId,
            Quantity=input.Quantity.ToString("0.######",CultureInfo.InvariantCulture),Reason=reason,FornecedorId=supplierId,Documento=document }):JsonSerializer.Serialize(new { Version=1,Company=company,Branch=branch,Type=(int)input.Type,
            input.Position.DepositoId,input.Position.ProdutoId,input.Position.LoteId,input.Position.EnderecoId,
            Quantity=input.Quantity.ToString("0.######",CultureInfo.InvariantCulture),Reason=reason });
        var hash=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        StockPositionInfo? position=null;
        PartnerRow? supplier=null;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.movimentar","estoque.movimento",input.OperationId,hash,
            async(s,token)=> {
                // Mesmo em reenvios: validar o recurso no escopo atual. Inatividade não impede consultar um resultado já confirmado.
                position=await StockPositionResolver.ResolveAsync(s,company,branch,input.Position,token);
                if(supplierId is {} supplierKey) supplier=await PartnerDirectory.ResolveAsync(s,company,supplierKey,PartnerRole.Fornecedor,token);
            },async(s,movementId,token)=> {
                var p=position!;
                if(supplier is {Ativo:false}) throw new CatalogValidationException("O fornecedor precisa estar ativo para uma nova entrada vinculada.");
                if(!p.Active) throw new CatalogValidationException("Os cadastros da posição precisam estar ativos para uma nova movimentação.");
                if(input.Type==StockMovementType.Saida && !p.Usable) throw new CatalogValidationException("O lote está vencido ou não está liberado pela qualidade. Saída não permitida.");
                var args=new { Id=movementId,Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,p.UnidadeId,
                    Quantity=input.Quantity,Max=MaxQuantity,Tipo=input.Type==StockMovementType.Entrada?"E":"S",Reason=reason,
                    input.OperationId,Actor=AccessService.ActorId(actor) };
                var sql=input.Type==StockMovementType.Entrada ? """
                    INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual)
                    VALUES(@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Quantity)
                    ON CONFLICT(empresa_id,deposito_id,produto_id,lote_id,endereco_id) DO UPDATE
                        SET saldo_atual=est.saldos_estoque.saldo_atual+@Quantity,ultima_movimentacao_utc=clock_timestamp()
                        WHERE est.saldos_estoque.saldo_atual<=@Max-@Quantity
                    """ : """
                    UPDATE est.saldos_estoque SET saldo_atual=saldo_atual-@Quantity,ultima_movimentacao_utc=clock_timestamp()
                    WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId
                        AND lote_id=@LoteId AND endereco_id=@EnderecoId AND saldo_atual-saldo_reservado-saldo_bloqueado>=@Quantity
                    """;
                var changed=await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token));
                if(changed==0 && input.Type==StockMovementType.Saida) throw new StockInsufficientException();
                if(changed==0) throw new CatalogValidationException("A entrada ultrapassa o limite de saldo permitido para a posição.");
                if(changed!=1) throw new InvalidOperationException("Violação da unicidade da posição de estoque.");
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.movimentos(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,tipo,
                        quantidade,unidade_id,motivo,operacao_id,usuario_id)
                    VALUES(@Id,@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Tipo,@Quantity,@UnidadeId,@Reason,@OperationId,@Actor)
                    """,args,s.Transaction,cancellationToken:token));
                if(hasOrigin) await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.entrada_origens(empresa_id,estabelecimento_id,movimento_id,fornecedor_id,documento_referencia)
                    VALUES(@Company,@Branch,@Movement,@Supplier,@Document)
                    """,new {Company=company,Branch=branch,Movement=movementId,Supplier=supplierId,Document=document},s.Transaction,cancellationToken:token));
            },ct);
    }

    public async Task<StockOptions> OptionsAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,Guid[]? selected=null)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        return await ReadOptionsAsync(company,branch,selected,ct);
    }
    public async Task<StockOptions> OptionsForProductionAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,Guid[]? selected=null)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);
        return await ReadOptionsAsync(company,branch,selected,ct);
    }
    public async Task<IReadOnlyList<StockProductOption>> ProductsForPurchasesAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid[] selected,CancellationToken ct,string permission="compras.consultar")
    {
        if(permission is not ("compras.consultar" or "compras.requisicoes.consultar"))throw new AccessDeniedException();
        await access.RequireAsync(actor,company,branch,permission,ct);if(selected.Length>500)throw new CatalogValidationException("Muitos materiais selecionados.");
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<StockProductOption>(new CommandDefinition("SELECT p.id,p.codigo||' — '||p.nome AS Label,u.codigo AS Unidade,p.controla_lote AS Controlado FROM est.produtos p JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id WHERE p.empresa_id=@Company AND p.ativo AND u.ativo ORDER BY (p.id=ANY(@Selected)) DESC,p.codigo,p.id LIMIT @Limit",new{Company=company,Selected=selected,Limit=50+selected.Length},cancellationToken:ct))).AsList();
    }
    private async Task<StockOptions> ReadOptionsAsync(Guid company,Guid branch,Guid[]? selected,CancellationToken ct)
    {
        await using var connection=await source.OpenConnectionAsync(ct);
        if(selected?.Length>500)throw new CatalogValidationException("Muitos itens selecionados.");
        using var rows=await connection.QueryMultipleAsync(new CommandDefinition("""
            SELECT p.id,p.codigo||' — '||p.nome AS Label,u.codigo AS Unidade,p.controla_lote AS Controlado
            FROM est.produtos p JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id
            WHERE p.empresa_id=@Company AND p.ativo AND u.ativo ORDER BY (p.id=ANY(@Selected)) DESC,p.codigo,p.id LIMIT @Limit;
            SELECT id,codigo||' — '||nome AS Label,controla_endereco AS Controlado FROM est.depositos
            WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND ativo ORDER BY (id=ANY(@Selected)) DESC,codigo,id LIMIT @Limit;
            SELECT l.id,l.produto_id AS ParentId,l.codigo||' — '||l.nome||
                CASE WHEN l.validade<(clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date THEN ' · Vencido'
                  WHEN l.situacao_qualidade='Q' THEN ' · Em quarentena' WHEN l.situacao_qualidade='B' THEN ' · Bloqueado'
                  WHEN l.situacao_qualidade='R' THEN ' · Reprovado' ELSE '' END AS Label,l.padrao FROM est.lotes l
            JOIN est.produtos p ON p.empresa_id=l.empresa_id AND p.id=l.produto_id
            WHERE l.empresa_id=@Company AND l.ativo AND p.ativo ORDER BY (l.id=ANY(@Selected)) DESC,l.codigo,l.id LIMIT @Limit;
            SELECT e.id,e.deposito_id AS ParentId,e.codigo||' — '||e.nome AS Label,e.padrao FROM est.enderecos e
            JOIN est.depositos d ON d.empresa_id=e.empresa_id AND d.id=e.deposito_id
            WHERE e.empresa_id=@Company AND d.estabelecimento_id=@Branch AND e.ativo AND d.ativo ORDER BY (e.id=ANY(@Selected)) DESC,e.codigo,e.id LIMIT @Limit;
            """,new { Company=company,Branch=branch,Selected=selected??[],Limit=50+(selected?.Length??0) },cancellationToken:ct));
        return new((await rows.ReadAsync<StockProductOption>()).AsList(),(await rows.ReadAsync<StockDepotOption>()).AsList(),
            (await rows.ReadAsync<StockChildOption>()).AsList(),(await rows.ReadAsync<StockChildOption>()).AsList());
    }

    public async Task<StockPage<StockPositionRow>> PositionsAsync(ClaimsPrincipal actor,Guid company,Guid branch,StockFilter filter,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        var offset=Offset(filter);
        await using var connection=await source.OpenConnectionAsync(ct);
        var rows=(await connection.QueryAsync<StockPositionRow>(new CommandDefinition("""
            SELECT s.deposito_id AS DepositoId,s.produto_id AS ProdutoId,s.lote_id AS LoteId,s.endereco_id AS EnderecoId,
                d.codigo AS Deposito,p.codigo||' — '||p.nome AS Produto,l.codigo AS Lote,e.codigo AS Endereco,u.codigo AS Unidade,
                s.saldo_atual AS Fisico,s.saldo_reservado AS Reservado,s.saldo_bloqueado AS Bloqueado,
                CASE WHEN l.situacao_qualidade='L' AND (l.validade IS NULL OR l.validade>=(clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date)
                    THEN s.saldo_atual-s.saldo_reservado-s.saldo_bloqueado ELSE 0 END AS Disponivel,
                l.situacao_qualidade::text AS Qualidade,l.validade::timestamp AS Validade,
                (l.situacao_qualidade='L' AND (l.validade IS NULL OR l.validade>=(clock_timestamp() AT TIME ZONE 'America/Sao_Paulo')::date)) AS Apto
            FROM est.saldos_estoque s JOIN est.depositos d ON d.empresa_id=s.empresa_id AND d.id=s.deposito_id
            JOIN est.produtos p ON p.empresa_id=s.empresa_id AND p.id=s.produto_id
            JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id
            JOIN est.lotes l ON l.empresa_id=s.empresa_id AND l.id=s.lote_id
            JOIN est.enderecos e ON e.empresa_id=s.empresa_id AND e.id=s.endereco_id
            WHERE s.empresa_id=@Company AND s.estabelecimento_id=@Branch
                AND (@Depot IS NULL OR s.deposito_id=@Depot) AND (@Product IS NULL OR s.produto_id=@Product)
            ORDER BY s.deposito_id,s.produto_id,s.lote_id,s.endereco_id OFFSET @Offset LIMIT 51
            """,new { Company=company,Branch=branch,Depot=filter.DepositoId,Product=filter.ProdutoId,Offset=offset },cancellationToken:ct))).AsList();
        return new(rows.Take(PageSize).ToArray(),rows.Count>PageSize,filter.Page);
    }

    public async Task<StockPage<StockMovementRow>> MovementsAsync(ClaimsPrincipal actor,Guid company,Guid branch,StockFilter filter,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);
        var offset=Offset(filter);
        await using var connection=await source.OpenConnectionAsync(ct);
        var rows=(await connection.QueryAsync<StockMovementRow>(new CommandDefinition("""
            WITH ledger AS (
                SELECT m.*,sum(CASE WHEN m.tipo='E' THEN m.quantidade ELSE -m.quantidade END) OVER (
                    PARTITION BY m.empresa_id,m.estabelecimento_id,m.deposito_id,m.produto_id,m.lote_id,m.endereco_id
                    ORDER BY m.instante_utc,m.id ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS saldo_fisico
                FROM est.movimentos m
                WHERE m.empresa_id=@Company AND m.estabelecimento_id=@Branch
                    AND (@Depot IS NULL OR m.deposito_id=@Depot) AND (@Product IS NULL OR m.produto_id=@Product)
            )
            SELECT m.id,m.operacao_id AS OperacaoId,m.tipo::text AS Tipo,m.quantidade,u.codigo AS Unidade,d.codigo AS Deposito,
                p.codigo||' — '||p.nome AS Produto,l.codigo AS Lote,e.codigo AS Endereco,m.motivo,m.instante_utc AS InstanteUtc,
                m.movimento_origem_id AS OrigemId,m.reserva_id AS ReservaId,coalesce(c.quantidade_estornada,(SELECT sum(r.quantidade) FROM est.movimentos r WHERE r.empresa_id=m.empresa_id AND r.movimento_origem_id=m.id AND r.producao_id IS NOT NULL),0) AS Estornada,m.transferencia_id AS TransferenciaId,m.producao_id AS ProducaoId,m.saldo_fisico AS SaldoFisico
            FROM ledger m JOIN est.depositos d ON d.empresa_id=m.empresa_id AND d.id=m.deposito_id
            JOIN est.produtos p ON p.empresa_id=m.empresa_id AND p.id=m.produto_id
            JOIN est.unidades u ON u.empresa_id=m.empresa_id AND u.id=m.unidade_id
            JOIN est.lotes l ON l.empresa_id=m.empresa_id AND l.id=m.lote_id
            JOIN est.enderecos e ON e.empresa_id=m.empresa_id AND e.id=m.endereco_id
            LEFT JOIN est.controles_estorno c ON c.empresa_id=m.empresa_id AND c.movimento_id=m.id
            WHERE (@Supplier IS NULL OR EXISTS(SELECT 1 FROM est.entrada_origens o WHERE o.empresa_id=m.empresa_id AND o.movimento_id=m.id AND o.fornecedor_id=@Supplier))
            ORDER BY m.instante_utc DESC,m.id DESC OFFSET @Offset LIMIT 51
            """,new { Company=company,Branch=branch,Depot=filter.DepositoId,Product=filter.ProdutoId,Offset=offset,Supplier=filter.FornecedorId },cancellationToken:ct))).AsList();
        return new(rows.Take(PageSize).ToArray(),rows.Count>PageSize,filter.Page);
    }

    private static int Offset(StockFilter filter)
    {
        if(filter.Page is <1 or >100000) throw new CatalogValidationException("Página de consulta inválida.");
        return (filter.Page-1)*PageSize;
    }
}

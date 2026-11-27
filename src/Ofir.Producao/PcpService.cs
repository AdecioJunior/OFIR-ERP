using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed record DemandInput(Guid? Id,string Referencia,Guid ProdutoId,decimal Quantidade,DateOnly Desejada,int Prioridade,long Versao);
public sealed record DemandRow(Guid Id,string Referencia,Guid ProdutoId,Guid UnidadeId,string Produto,string Unidade,decimal Quantidade,DateTime Desejada,int Prioridade,string Situacao,long Versao,Guid? OrdemId);
public sealed record DemandSearch(int Page=1,Guid? Product=null,DateTime? From=null,DateTime? Until=null,int? Priority=null,string? State=null,Guid? Id=null);

public sealed partial class PcpService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    internal const string DemandSql="""
        SELECT d.id,d.referencia,d.produto_id AS ProdutoId,d.unidade_id AS UnidadeId,p.codigo||' — '||p.nome AS Produto,u.codigo AS Unidade,
        d.quantidade,d.desejada::timestamp AS Desejada,d.prioridade,d.situacao::text AS Situacao,d.versao,d.ordem_id AS OrdemId
        FROM prod.demandas d JOIN est.produtos p ON p.empresa_id=d.empresa_id AND p.id=d.produto_id
        JOIN est.unidades u ON u.empresa_id=d.empresa_id AND u.id=d.unidade_id
        WHERE d.empresa_id=@Company AND d.estabelecimento_id=@Branch
        """;
    public async Task<IReadOnlyList<DemandRow>> DemandsAsync(ClaimsPrincipal actor,Guid company,Guid branch,DemandSearch search,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"producao.consultar",ct);
        if(search.Page<1 || search.Page>100000 || search.State is not (null or "A" or "X" or "L"))throw new CatalogValidationException("Filtros inválidos.");
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<DemandRow>(new CommandDefinition(DemandSql+"""
             AND (CAST(@Id AS uuid) IS NULL OR d.id=@Id) AND (CAST(@Product AS uuid) IS NULL OR d.produto_id=@Product)
             AND (CAST(@From AS date) IS NULL OR d.desejada>=@From) AND (CAST(@Until AS date) IS NULL OR d.desejada<=@Until)
             AND (CAST(@Priority AS integer) IS NULL OR d.prioridade=@Priority) AND (CAST(@State AS text) IS NULL OR d.situacao=@State)
             ORDER BY d.prioridade,d.desejada,d.criada_utc,d.id LIMIT 51 OFFSET @Offset
            """,new {Company=company,Branch=branch,search.Id,search.Product,search.From,search.Until,search.Priority,search.State,Offset=(search.Page-1)*50},cancellationToken:ct))).AsList();
    }
    public async Task<Guid> SaveDemandAsync(ClaimsPrincipal actor,Guid company,Guid branch,DemandInput input,CancellationToken ct,Guid? operationId=null)
    {
        var reference=ProductionRules.Text(input.Referencia,80,"referência operacional (sem dados pessoais)");var quantity=ProductionRules.Quantity(input.Quantidade);
        if(input.Prioridade is <1 or >5 || input.Desejada.Year is <2000 or >2199)throw new CatalogValidationException("Informe data entre 2000 e 2199 e prioridade de 1 (maior) a 5 (menor).");
        async Task<Guid> Save(DbSession s,Guid resultId,CancellationToken t){
            var unit=await ProductionCatalogService.ValidateProductAsync(s,company,input.ProdutoId,t);var id=input.Id??resultId;
            var args=new {Id=id,Company=company,Branch=branch,Reference=reference,Product=input.ProdutoId,Unit=unit,Quantity=quantity,Date=input.Desejada.ToDateTime(TimeOnly.MinValue),Priority=input.Prioridade,Version=input.Versao};
            if(input.Id is null)await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.demandas(id,empresa_id,estabelecimento_id,referencia,produto_id,unidade_id,quantidade,desejada,prioridade) VALUES(@Id,@Company,@Branch,@Reference,@Product,@Unit,@Quantity,@Date,@Priority)",args,s.Transaction,cancellationToken:t));
            else if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.demandas SET referencia=@Reference,produto_id=@Product,unidade_id=@Unit,quantidade=@Quantity,desejada=@Date,prioridade=@Priority,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND versao=@Version AND situacao='A'",args,s.Transaction,cancellationToken:t))!=1)throw new CatalogConflictException();
            await DemandHistoryAsync(s,company,branch,id,t);return id;
        }
        if(operationId is {} key){
            var hash=ProductionRules.Hash(new{Version=1,Company=company,Branch=branch,input.Id,Reference=reference,input.ProdutoId,Quantity=quantity,input.Desejada,input.Prioridade,input.Versao});
            var result=await transactions.ExecuteIdempotentAsync(actor,company,branch,"producao.gerir","producao.demanda.salvar",key,hash,
                async(s,t)=>{if(input.Id is {} id)await DemandAsync(s,company,branch,id,false,t);},
                async(s,id,t)=>{await Save(s,id,t);},ct);
            return input.Id??result;
        }
        return await transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.demanda.salvar",(s,t)=>Save(s,Guid.NewGuid(),t),ct,new(TargetId:input.Id,Version:input.Versao));
    }
    public Task<Guid> CancelDemandAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,CancellationToken ct)=>transactions.ExecuteAsync(actor,company,branch,"producao.gerir","producao.demanda.cancelar",async(s,t)=>{
        if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE prod.demandas SET situacao='X',versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND versao=@Version AND situacao='A'",new {Company=company,Branch=branch,Id=id,Version=version},s.Transaction,cancellationToken:t))!=1)throw new CatalogConflictException();
        await DemandHistoryAsync(s,company,branch,id,t);return id;
    },ct,new(TargetId:id,Version:version));
    internal static Task DemandHistoryAsync(DbSession s,Guid company,Guid branch,Guid id,CancellationToken ct)=>s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO prod.demanda_historico(empresa_id,estabelecimento_id,demanda_id,versao,dados) SELECT empresa_id,estabelecimento_id,id,versao,to_jsonb(d) FROM prod.demandas d WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id",new {Company=company,Branch=branch,Id=id},s.Transaction,cancellationToken:ct));
}

using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed record PrivacyCategory(string Code,string Name);
public sealed record PrivacyPolicyInput(string Category,long Version,string Purpose,string Basis,string StartEvent,
    int? Days,string Criterion,string Disposition,string ClientReference,bool Validated);
public sealed record PrivacyPolicy(Guid Id,string Category,long Version,Guid ResponsibleId,string Responsible,
    string Purpose,string Basis,string StartEvent,int? Days,string Criterion,string Disposition,string ClientReference,bool Validated,DateTime UpdatedUtc);
public sealed record PrivacyPolicyHistory(long Version,string Executor,DateTime AtUtc,string Definition);

public sealed class PrivacyPolicyService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public static readonly IReadOnlyList<PrivacyCategory> Categories=Array.AsReadOnly(new PrivacyCategory[] {
        new("CONTAS","Contas e permissões"),new("PARCEIROS","Parceiros"),new("OPERACOES","Produção e estoque"),
        new("AUDITORIA","Auditoria e idempotência"),new("LOGS","Logs e relatórios"),new("BACKUPS","Backups") });
    public static readonly IReadOnlyList<PrivacyCategory> Dispositions=Array.AsReadOnly(new PrivacyCategory[] {
        new("AVALIAR","Avaliar a destinação ao fim do prazo"),new("ELIMINAR","Eliminação prevista"),
        new("ANONIMIZAR","Anonimização prevista"),new("RESTRINGIR","Restrição de acesso prevista") });

    public async Task<IReadOnlyList<PrivacyPolicy>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"privacidade.gerir",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        await RequireMatrixAsync(c,null,company,branch,ct);
        return (await c.QueryAsync<PrivacyPolicy>(new CommandDefinition("""
            SELECT p.id,p.categoria AS Category,p.versao AS Version,p.responsavel_id AS ResponsibleId,u.nome AS Responsible,
                p.finalidade AS Purpose,p.fundamento AS Basis,p.inicio_contagem AS StartEvent,p.prazo_dias AS Days,
                p.criterio AS Criterion,p.destinacao AS Disposition,p.referencia_cliente AS ClientReference,
                p.validada AS Validated,p.atualizada_utc AS UpdatedUtc
            FROM infra.politicas_privacidade p JOIN infra.usuarios u ON u.id=p.responsavel_id
            WHERE p.empresa_id=@Company ORDER BY p.categoria
            """,new {Company=company},cancellationToken:ct))).AsList();
    }

    public async Task<IReadOnlyList<PrivacyPolicyHistory>> HistoryAsync(ClaimsPrincipal actor,Guid company,Guid branch,string category,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"privacidade.gerir",ct);
        if(page is <1 or >1000000 || !Categories.Any(c=>c.Code==category))throw new CatalogValidationException("Categoria ou página inválida.");
        await using var c=await source.OpenConnectionAsync(ct);
        await RequireMatrixAsync(c,null,company,branch,ct);
        return (await c.QueryAsync<PrivacyPolicyHistory>(new CommandDefinition("""
            SELECT h.versao AS Version,u.nome AS Executor,h.instante_utc AS AtUtc,h.definicao::text AS Definition
            FROM infra.politicas_privacidade_historico h
            JOIN infra.politicas_privacidade p ON p.empresa_id=h.empresa_id AND p.id=h.politica_id
            JOIN infra.usuarios u ON u.id=h.executor_id
            WHERE p.empresa_id=@Company AND p.categoria=@Category
            ORDER BY h.versao DESC OFFSET @Offset LIMIT 21
            """,new {Company=company,Category=category,Offset=(page-1)*20},cancellationToken:ct))).AsList();
    }

    public Task<Guid> SaveAsync(ClaimsPrincipal actor,Guid company,Guid branch,PrivacyPolicyInput input,CancellationToken ct)
    {
        input=Normalize(input);
        return transactions.ExecuteAsync(actor,company,branch,"privacidade.gerir","privacidade.politica.salvar",async(s,token)=>
        {
            await RequireMatrixAsync(s.Connection,s.Transaction,company,branch,token);
            var args=new {Company=company,Id=Guid.NewGuid(),Responsible=AccessService.ActorId(actor),input.Category,input.Version,
                input.Purpose,input.Basis,input.StartEvent,input.Days,input.Criterion,input.Disposition,input.ClientReference,input.Validated};
            var sql=input.Version==0?"""
                INSERT INTO infra.politicas_privacidade(id,empresa_id,categoria,responsavel_id,finalidade,fundamento,inicio_contagem,prazo_dias,criterio,destinacao,referencia_cliente,validada)
                VALUES(@Id,@Company,@Category,@Responsible,@Purpose,@Basis,@StartEvent,@Days,@Criterion,@Disposition,@ClientReference,@Validated)
                ON CONFLICT (empresa_id,categoria) DO NOTHING RETURNING id
                """:"""
                UPDATE infra.politicas_privacidade SET responsavel_id=@Responsible,finalidade=@Purpose,fundamento=@Basis,
                    inicio_contagem=@StartEvent,prazo_dias=@Days,criterio=@Criterion,destinacao=@Disposition,
                    referencia_cliente=@ClientReference,validada=@Validated,atualizada_utc=clock_timestamp(),versao=versao+1
                WHERE empresa_id=@Company AND categoria=@Category AND versao=@Version RETURNING id
                """;
            var id=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token));
            if(id is null)throw new CatalogConflictException();
            await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO infra.politicas_privacidade_historico(id,empresa_id,politica_id,versao,executor_id,definicao)
                VALUES(@Id,@Company,@Policy,@Version,@Actor,CAST(@Definition AS jsonb))
                """,new {Id=Guid.NewGuid(),Company=company,Policy=id.Value,Version=input.Version+1,Actor=AccessService.ActorId(actor),
                    Definition=JsonSerializer.Serialize(input with {Version=input.Version+1})},s.Transaction,cancellationToken:token));
            return id.Value;
        },ct,new AuditMetadata(Version:input.Version));
    }

    private static PrivacyPolicyInput Normalize(PrivacyPolicyInput input)
    {
        static string Text(string? text,int max) {var value=text?.Trim()??"";if(value.Length>max)throw new CatalogValidationException($"Respeite o limite de {max} caracteres do campo.");return value;}
        if(!Categories.Any(c=>c.Code==input.Category) || !Dispositions.Any(d=>d.Code==input.Disposition) || input.Version<0 || input.Days is <=0)
            throw new CatalogValidationException("Confira categoria, versão, destinação e prazo positivo em dias.");
        input=input with {Purpose=Text(input.Purpose,500),Basis=Text(input.Basis,500),StartEvent=Text(input.StartEvent,300),
            Criterion=Text(input.Criterion,500),ClientReference=Text(input.ClientReference,300)};
        if(input.Validated && (input.Purpose.Length==0 || input.Basis.Length==0 || input.StartEvent.Length==0 ||
            input.Days is null && input.Criterion.Length==0 || input.ClientReference.Length==0))
            throw new CatalogValidationException("Para confirmar, informe finalidade, fundamento, início da contagem, prazo ou critério e referência do acordo com o cliente.");
        return input;
    }
    private static async Task RequireMatrixAsync(NpgsqlConnection c,NpgsqlTransaction? tx,Guid company,Guid branch,CancellationToken ct)
    {
        if(!await c.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Branch AND tipo='M' AND ativo)",new {Company=company,Branch=branch},tx,cancellationToken:ct)))
            throw new AccessDeniedException();
    }
}

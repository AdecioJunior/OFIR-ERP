using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public static class IntegrationAccess
{
    public const string Scheme="IntegrationBearer";
    public static bool IsIntegration(ClaimsPrincipal actor)=>actor.Identity?.AuthenticationType==Scheme||actor.HasClaim(c=>c.Type=="ofir.integration.id");
    public static void ValidateScope(ClaimsPrincipal actor,Guid company,Guid branch,IEnumerable<string> permissions)
    {
        if(!IsIntegration(actor))return;
        if(!Guid.TryParse(actor.FindFirstValue("ofir.integration.company"),out var boundCompany)||boundCompany!=company||
            !Guid.TryParse(actor.FindFirstValue("ofir.integration.branch"),out var boundBranch)||boundBranch!=branch||
            !Guid.TryParse(actor.FindFirstValue("ofir.integration.id"),out _)||!long.TryParse(actor.FindFirstValue("ofir.integration.version"),out _)||
            permissions.Any(p=>!actor.HasClaim("ofir.integration.permission",p)))throw new AccessDeniedException();
    }
    internal static async Task RequireCredentialAsync(NpgsqlConnection c,NpgsqlTransaction? tx,ClaimsPrincipal actor,Guid company,Guid branch,string[] permissions,CancellationToken ct)
    {
        ValidateScope(actor,company,branch,permissions);if(!IsIntegration(actor))return;
        var found=await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
            SELECT id FROM infra.integracao_acessos WHERE empresa_id=@Company AND estabelecimento_id=@Branch
                AND id=@Id AND usuario_id=@Actor AND versao=@Version AND conta_versao_sessao=@SessionVersion
                AND ativo AND validade_utc>clock_timestamp() AND @Permissions <@ permissoes FOR SHARE
            """,new{Company=company,Branch=branch,Id=Guid.Parse(actor.FindFirstValue("ofir.integration.id")!),Actor=AccessService.ActorId(actor),
                Version=long.Parse(actor.FindFirstValue("ofir.integration.version")!),SessionVersion=AccessService.SessionVersion(actor),Permissions=permissions},tx,cancellationToken:ct));
        if(found is null)throw new AccessDeniedException();
    }
}

internal static class ApplicationAuthorization
{
    internal static async Task RequireAsync(NpgsqlConnection c,NpgsqlTransaction? tx,ClaimsPrincipal actor,Guid company,Guid branch,string[] permissions,CancellationToken ct)
    {
        var actorId=AccessService.ActorId(actor);
        await IntegrationAccess.RequireCredentialAsync(c,tx,actor,company,branch,permissions,ct);
        var granted=await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
            SELECT a.usuario_id FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
            JOIN infra.empresas e ON e.id=a.empresa_id
            JOIN infra.estabelecimentos s ON s.empresa_id=a.empresa_id AND s.id=a.estabelecimento_id
            WHERE a.usuario_id=@ActorId AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch
                AND @Permissions <@ a.permissoes AND u.ativo AND e.ativo AND s.ativo
                AND NOT u.trocar_senha AND u.versao_sessao=@SessionVersion
            FOR SHARE OF a,u,e,s
            """,new{ActorId=actorId,Company=company,Branch=branch,Permissions=permissions,SessionVersion=AccessService.SessionVersion(actor)},tx,cancellationToken:ct));
        if(granted is null)throw new AccessDeniedException();
    }
}

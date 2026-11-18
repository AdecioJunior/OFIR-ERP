using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed class BranchAccessService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private static string[] Allowed(IEnumerable<string> permissions)=>permissions.Where(p=>p!="organizacao.gerir" && UserAdministrationService.Permissions.Contains(p)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    public async Task<IReadOnlyList<BranchRow>> BranchesAsync(ClaimsPrincipal actor,Guid company,Guid matrix,CancellationToken ct)
    {
        await RequireAsync(actor,company,matrix,ct);
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<BranchRow>(new CommandDefinition("SELECT id,codigo,nome,tipo::text AS Tipo,ativo,versao FROM infra.estabelecimentos WHERE empresa_id=@Company AND matriz_id=@Matrix AND tipo='F' AND ativo ORDER BY codigo",new {Company=company,Matrix=matrix},cancellationToken:ct))).AsList();
    }
    public async Task<string[]> DelegableAsync(ClaimsPrincipal actor,Guid company,Guid matrix,Guid branch,CancellationToken ct)
    {
        await RequireAsync(actor,company,matrix,ct);
        await using var c=await source.OpenConnectionAsync(ct);
        await RequireTargetAsync(c,null,company,matrix,branch,ct);
        return Allowed(await c.QuerySingleAsync<string[]>(new CommandDefinition("SELECT permissoes FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Matrix",new {Actor=AccessService.ActorId(actor),Company=company,Matrix=matrix},cancellationToken:ct)));
    }
    public async Task<IReadOnlyList<ManagedUser>> ListAsync(ClaimsPrincipal actor,Guid company,Guid matrix,Guid branch,CancellationToken ct)
    {
        await RequireAsync(actor,company,matrix,ct);
        await using var c=await source.OpenConnectionAsync(ct);
        await RequireTargetAsync(c,null,company,matrix,branch,ct);
        return (await c.QueryAsync<ManagedUser>(new CommandDefinition("""
            SELECT u.id,u.login,u.nome,coalesce(a.permissoes,ARRAY[]::text[]) AS Permissoes,coalesce(a.versao,0) AS Versao
            FROM infra.usuarios u LEFT JOIN infra.acessos a ON a.usuario_id=u.id AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch
            WHERE u.ativo AND EXISTS(SELECT 1 FROM infra.acessos known WHERE known.usuario_id=u.id AND known.empresa_id=@Company)
            ORDER BY u.login
            """,new {Company=company,Branch=branch},cancellationToken:ct))).AsList();
    }
    public Task<Guid> SaveAsync(ClaimsPrincipal actor,Guid company,Guid matrix,Guid branch,Guid user,long version,string[] permissions,CancellationToken ct)
    {
        if(permissions.Any(p=>p=="organizacao.gerir" || !UserAdministrationService.Permissions.Contains(p)))throw new CatalogValidationException("Permissão inválida para uma filial.");
        permissions=Allowed(permissions);
        return transactions.ExecuteAsync(actor,company,matrix,"acessos.gerir","acesso.filial.permissoes.salvar",async(s,token)=>{
            var mine=await s.Connection.QuerySingleOrDefaultAsync<string[]>(new CommandDefinition("""
                SELECT a.permissoes FROM infra.acessos a JOIN infra.estabelecimentos e ON e.empresa_id=a.empresa_id AND e.id=a.estabelecimento_id
                WHERE a.usuario_id=@Actor AND a.empresa_id=@Company AND a.estabelecimento_id=@Matrix AND e.tipo='M' AND e.ativo
                AND 'organizacao.gerir'=ANY(a.permissoes) FOR SHARE OF a,e
                """,new {Actor=AccessService.ActorId(actor),Company=company,Matrix=matrix},s.Transaction,cancellationToken:token));
            if(mine is null || permissions.Except(Allowed(mine),StringComparer.Ordinal).Any())throw new AccessDeniedException();
            await RequireTargetAsync(s.Connection,s.Transaction,company,matrix,branch,token);
            var known=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
                SELECT u.id FROM infra.usuarios u WHERE u.id=@User AND u.ativo
                AND EXISTS(SELECT 1 FROM infra.acessos a WHERE a.usuario_id=u.id AND a.empresa_id=@Company) FOR SHARE OF u
                """,new {User=user,Company=company},s.Transaction,cancellationToken:token));
            if(known is null)throw new AccessDeniedException();
            var sql=version==0?"INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@User,@Company,@Branch,@Permissions) ON CONFLICT DO NOTHING":
                "UPDATE infra.acessos SET permissoes=@Permissions,versao=versao+1 WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch AND versao=@Version AND permissoes <@ @Mine";
            var count=await s.Connection.ExecuteAsync(new CommandDefinition(sql,new {User=user,Company=company,Branch=branch,Permissions=permissions,Version=version,Mine=Allowed(mine)},s.Transaction,cancellationToken:token));
            if(count!=1)throw new CatalogConflictException();
            return user;
        },ct,new AuditMetadata(TargetId:user,Version:version,Permissions:permissions,TargetBranchId:branch));
    }
    private async Task RequireAsync(ClaimsPrincipal actor,Guid company,Guid matrix,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,matrix,"acessos.gerir",ct);
        await access.RequireAsync(actor,company,matrix,"organizacao.gerir",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        if(!await c.QuerySingleAsync<bool>(new CommandDefinition("SELECT tipo='M' FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Matrix",new {Company=company,Matrix=matrix},cancellationToken:ct)))throw new AccessDeniedException();
    }
    private static async Task RequireTargetAsync(NpgsqlConnection c,NpgsqlTransaction? tx,Guid company,Guid matrix,Guid branch,CancellationToken ct)
    {
        var id=await c.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT id FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Branch AND matriz_id=@Matrix AND tipo='F' AND ativo FOR SHARE",new {Company=company,Matrix=matrix,Branch=branch},tx,cancellationToken:ct));
        if(id is null)throw new AccessDeniedException();
    }
}

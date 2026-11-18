using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed class IntegrationProfile
{
    public Guid Id{get;init;}public Guid UserId{get;init;}public string Description{get;init;}="";public string Issuer{get;init;}="";public string Subject{get;init;}="";
    public string[] Permissions{get;init;}=[];public DateTime ExpiresUtc{get;init;}public bool Active{get;init;}public long Version{get;init;}
}
public sealed class IntegrationIdentityService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private sealed class Resolved
    {
        public Guid Id{get;init;}public Guid UserId{get;init;}public Guid Company{get;init;}public Guid Branch{get;init;}
        public long Version{get;init;}public long SessionVersion{get;init;}public string[] Permissions{get;init;}=[];
    }
    public async Task<ClaimsPrincipal?> ResolveAsync(string issuer,string subject,Guid company,Guid branch,CancellationToken ct)
    {
        if(subject.Length is <1 or >200)return null;
        await using var c=await source.OpenConnectionAsync(ct);
        var row=await c.QuerySingleOrDefaultAsync<Resolved>(new CommandDefinition("""
            SELECT i.id,i.usuario_id AS UserId,i.empresa_id AS Company,i.estabelecimento_id AS Branch,i.versao AS Version,
                i.conta_versao_sessao AS SessionVersion,i.permissoes AS Permissions
            FROM infra.integracao_acessos i JOIN infra.usuarios u ON u.id=i.usuario_id
            JOIN infra.empresas e ON e.id=i.empresa_id
            JOIN infra.estabelecimentos s ON s.empresa_id=i.empresa_id AND s.id=i.estabelecimento_id
            JOIN infra.acessos a ON a.usuario_id=i.usuario_id AND a.empresa_id=i.empresa_id AND a.estabelecimento_id=i.estabelecimento_id
            WHERE i.emissor=@Issuer AND i.sujeito=@Subject AND i.empresa_id=@Company AND i.estabelecimento_id=@Branch
                AND i.ativo AND i.validade_utc>clock_timestamp() AND u.ativo AND e.ativo AND s.ativo AND NOT u.trocar_senha AND u.versao_sessao=i.conta_versao_sessao
            """,new{Issuer=issuer,Subject=subject,Company=company,Branch=branch},cancellationToken:ct));
        if(row is null)return null;
        return new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,row.UserId.ToString()),new Claim("ofir.session_version",row.SessionVersion.ToString()),
            new Claim("ofir.integration.id",row.Id.ToString()),new Claim("ofir.integration.version",row.Version.ToString()),new Claim("ofir.integration.company",row.Company.ToString()),
            new Claim("ofir.integration.branch",row.Branch.ToString())}.Concat(row.Permissions.Select(p=>new Claim("ofir.integration.permission",p))),IntegrationAccess.Scheme));
    }
    public async Task<IReadOnlyList<IntegrationProfile>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"integracoes.gerir",ct);if(page is <1 or >1000000)throw new CatalogValidationException("Página inválida.");
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<IntegrationProfile>(new CommandDefinition("""
            SELECT id,usuario_id AS UserId,descricao AS Description,emissor AS Issuer,sujeito AS Subject,permissoes AS Permissions,validade_utc AS ExpiresUtc,ativo AS Active,versao AS Version
            FROM infra.integracao_acessos WHERE empresa_id=@Company AND estabelecimento_id=@Branch ORDER BY criada_utc DESC,id DESC OFFSET @Offset LIMIT 51
            """,new{Company=company,Branch=branch,Offset=(page-1)*50},cancellationToken:ct))).AsList();
    }
    public Task<Guid> CreateAsync(ClaimsPrincipal actor,Guid company,Guid branch,string description,string issuer,string subject,string[] permissions,DateTime expires,CancellationToken ct)
    {
        description=description.Trim();subject=subject.Trim();issuer=issuer.Trim();permissions=permissions.Distinct().Order(StringComparer.Ordinal).ToArray();
        if(description.Length is <1 or >120 || issuer.Length is <1 or >300 || !Uri.TryCreate(issuer,UriKind.Absolute,out var issuerUri)||issuerUri.Scheme!="https" || subject.Length is <1 or >200 || subject.Any(char.IsControl) ||
            permissions.Length is <1 or >2 || permissions.Any(p=>p is not ("producao.consultar" or "producao.apontar")) || expires.Kind!=DateTimeKind.Utc ||
            expires<=DateTime.UtcNow || expires>DateTime.UtcNow.AddYears(1))throw new CatalogValidationException("Confira descrição, emissor, identificador técnico, permissões e validade futura de até um ano.");
        return transactions.ExecuteAsync(actor,company,branch,"integracoes.gerir","integracao.acesso.criar",async(s,token)=>
        {
            await ApplicationAuthorization.RequireAsync(s.Connection,s.Transaction,actor,company,branch,permissions,token);
            var id=Guid.NewGuid();
            await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO infra.integracao_acessos(id,empresa_id,estabelecimento_id,usuario_id,emissor,sujeito,descricao,permissoes,conta_versao_sessao,validade_utc)
                VALUES(@Id,@Company,@Branch,@User,@Issuer,@Subject,@Description,@Permissions,@SessionVersion,@Expires)
                """,new{Id=id,Company=company,Branch=branch,User=AccessService.ActorId(actor),Issuer=issuer,Subject=subject,Description=description,Permissions=permissions,SessionVersion=AccessService.SessionVersion(actor),Expires=expires},s.Transaction,cancellationToken:token));
            return id;
        },ct);
    }
    public Task<Guid> RevokeAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,CancellationToken ct)
        =>transactions.ExecuteAsync(actor,company,branch,"integracoes.gerir","integracao.acesso.revogar",async(s,token)=>
        {
            if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE infra.integracao_acessos SET ativo=false,versao=versao+1 WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND id=@Id AND versao=@Version AND ativo",new{Company=company,Branch=branch,Id=id,Version=version},s.Transaction,cancellationToken:token))!=1)throw new CatalogConflictException();
            return id;
        },ct,new AuditMetadata(TargetId:id,Version:version,Active:false));
}

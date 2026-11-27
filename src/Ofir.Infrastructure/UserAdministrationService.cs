using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed class ManagedUser
{
    public Guid Id { get; init; }
    public string Login { get; init; } = "";
    public string Nome { get; init; } = "";
    public string[] Permissoes { get; init; } = [];
    public long Versao { get; init; }
}

public sealed class UserAdministrationService(NpgsqlDataSource source, AccessService access, ApplicationTransaction transactions)
{
    public static readonly IReadOnlyList<string> Permissions = Array.AsReadOnly(new[] {
        "cadastros.consultar", "cadastros.gerir", "organizacao.gerir", "acessos.gerir", "privacidade.gerir", "integracoes.gerir", "estoque.consultar", "estoque.movimentar", "estoque.reservar", "estoque.estornar",
        "estoque.expedir", "estoque.receber", "estoque.destinar", "estoque.qualidade", "producao.consultar", "producao.gerir", "producao.apontar", "producao.estornar", "compras.aprovar", "compras.consultar", "compras.gerir", "compras.receber", "compras.requisicoes.consultar", "compras.requisicoes.gerir"
    });

    public async Task<IReadOnlyList<ManagedUser>> ListAsync(ClaimsPrincipal actor, Guid company, Guid branch, CancellationToken ct)
    {
        await access.RequireAsync(actor, company, branch, "acessos.gerir", ct);
        await using var connection = await source.OpenConnectionAsync(ct);
        // Só revela contas já vinculadas a unidades que o administrador pode gerir.
        return (await connection.QueryAsync<ManagedUser>(new CommandDefinition("""
            SELECT u.id,u.login,u.nome,coalesce(target.permissoes,ARRAY[]::text[]) AS Permissoes,
                coalesce(target.versao,0) AS Versao
            FROM infra.usuarios u
            LEFT JOIN infra.acessos target ON target.usuario_id=u.id AND target.empresa_id=@Company AND target.estabelecimento_id=@Branch
            WHERE u.ativo AND EXISTS (
                SELECT 1 FROM infra.acessos known JOIN infra.acessos mine
                    ON mine.empresa_id=known.empresa_id AND mine.estabelecimento_id=known.estabelecimento_id
                JOIN infra.estabelecimentos s ON s.empresa_id=mine.empresa_id AND s.id=mine.estabelecimento_id
                WHERE known.usuario_id=u.id AND known.empresa_id=@Company AND mine.usuario_id=@Actor
                    AND 'acessos.gerir'=ANY(mine.permissoes) AND s.ativo)
            ORDER BY u.login
            """, new { Company=company, Branch=branch, Actor=AccessService.ActorId(actor) }, cancellationToken:ct))).AsList();
    }

    public async Task<string[]> DelegableAsync(ClaimsPrincipal actor, Guid company, Guid branch, CancellationToken ct)
    {
        await access.RequireAsync(actor, company, branch, "acessos.gerir", ct);
        await using var connection = await source.OpenConnectionAsync(ct);
        return await connection.QuerySingleAsync<string[]>(new CommandDefinition("""
            SELECT permissoes FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Branch
            """, new { Actor=AccessService.ActorId(actor), Company=company, Branch=branch },cancellationToken:ct));
    }

    public Task<Guid> CreateAsync(ClaimsPrincipal actor, Guid company, Guid branch, string login, string name,
        string password, string[] permissions, CancellationToken ct)
    {
        login=login.Trim().ToUpperInvariant(); name=name.Trim();
        if (login.Length is <1 or >80 || name.Length is <1 or >120 || login.Any(char.IsWhiteSpace))
            throw new CatalogValidationException("Informe login sem espaços (até 80 caracteres) e nome (até 120).");
        ValidatePassword(password);
        permissions=NormalizePermissions(permissions);
        var id=Guid.NewGuid();
        var hash=new PasswordHasher<string>().HashPassword(login,password);
        return transactions.ExecuteAsync(actor,company,branch,"acessos.gerir","acesso.usuario.criar",async(s,token)=> {
            await RequireDelegationAsync(s,actor,company,branch,permissions,token);
            await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO infra.usuarios(id,login,nome,senha_hash,trocar_senha) VALUES(@Id,@Login,@Name,@Hash,true);
                INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
                    VALUES(@Id,@Company,@Branch,@Permissions)
                """,new { Id=id,Login=login,Name=name,Hash=hash,Company=company,Branch=branch,Permissions=permissions },s.Transaction,cancellationToken:token));
            return id;
        },ct,new AuditMetadata(TargetId:id,Permissions:permissions));
    }

    public Task<Guid> SavePermissionsAsync(ClaimsPrincipal actor, Guid company, Guid branch, Guid user, long version,
        string[] permissions, CancellationToken ct)
    {
        if (user==AccessService.ActorId(actor)) throw new CatalogValidationException("Não é permitido alterar o próprio acesso nesta tela.");
        permissions=NormalizePermissions(permissions);
        return transactions.ExecuteAsync(actor,company,branch,"acessos.gerir","acesso.permissoes.salvar",async(s,token)=> {
            var mine=await RequireDelegationAsync(s,actor,company,branch,permissions,token);
            // Conhecer um UUID ou login não concede acesso a uma conta de outra empresa/unidade.
            var known=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("""
                SELECT EXISTS(SELECT 1 FROM infra.acessos a JOIN infra.acessos mine
                    ON mine.empresa_id=a.empresa_id AND mine.estabelecimento_id=a.estabelecimento_id
                    JOIN infra.usuarios u ON u.id=a.usuario_id
                    JOIN infra.estabelecimentos e ON e.empresa_id=a.empresa_id AND e.id=a.estabelecimento_id
                    WHERE a.usuario_id=@User AND a.empresa_id=@Company AND mine.usuario_id=@Actor
                        AND 'acessos.gerir'=ANY(mine.permissoes) AND u.ativo AND e.ativo)
                """,new { User=user,Company=company,Actor=AccessService.ActorId(actor) },s.Transaction,cancellationToken:token));
            if (!known) throw new AccessDeniedException();
            var sql=version==0 ? """
                INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES(@User,@Company,@Branch,@Permissions) ON CONFLICT DO NOTHING
                """ : """
                    UPDATE infra.acessos SET permissoes=@Permissions,versao=versao+1
                    WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                        AND versao=@Version AND permissoes <@ @Mine
                    """;
            var count=await s.Connection.ExecuteAsync(new CommandDefinition(sql,
                new { User=user,Company=company,Branch=branch,Permissions=permissions,Version=version,Mine=mine },s.Transaction,cancellationToken:token));
            if (count!=1) throw new CatalogConflictException();
            return user;
        },ct,new AuditMetadata(TargetId:user,Version:version,Permissions:permissions));
    }

    private static async Task<string[]> RequireDelegationAsync(DbSession s, ClaimsPrincipal actor, Guid company, Guid branch, string[] permissions, CancellationToken ct)
    {
        var mine=await s.Connection.QuerySingleAsync<string[]>(new CommandDefinition("""
            SELECT permissoes FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Branch
            """,new { Actor=AccessService.ActorId(actor),Company=company,Branch=branch },s.Transaction,cancellationToken:ct));
        if (permissions.Except(mine,StringComparer.Ordinal).Any()) throw new AccessDeniedException();
        return mine;
    }

    private static string[] NormalizePermissions(string[] permissions)
    {
        if (permissions.Any(p=>!Permissions.Contains(p))) throw new CatalogValidationException("Permissão inválida.");
        return permissions.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    public static void ValidatePassword(string password)
    {
        if (password.Length is <12 or >256 || string.IsNullOrWhiteSpace(password))
            throw new CatalogValidationException("A senha deve ter de 12 a 256 caracteres e não pode conter somente espaços.");
    }
}

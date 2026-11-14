using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed record AccessScope(Guid EmpresaId, Guid EstabelecimentoId, string Empresa, string Estabelecimento, string Tipo);
public sealed record LocalUser(Guid Id, string Login, string Nome, string SenhaHash, bool Ativo, bool Bloqueado);
public sealed class AccessDeniedException : Exception;

// Identidade e escopo organizacional são serviços compartilhados da aplicação.
// A UI e os endpoints devem passar a identidade autenticada, nunca um ID livre vindo do comando.
public sealed class AccessService(NpgsqlDataSource source)
{
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("dummy", Guid.NewGuid().ToString());

    public async Task<ClaimsPrincipal?> LoginAsync(string login, string password, CancellationToken cancellationToken)
    {
        if (login.Length > 80 || password.Length > 256) return null;
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        var user = await connection.QuerySingleOrDefaultAsync<LocalUser>(new CommandDefinition("""
            SELECT id, login, nome, senha_hash AS SenhaHash, ativo,
                coalesce(bloqueado_ate > clock_timestamp(), false) AS Bloqueado
            FROM infra.usuarios WHERE login = @Login
            """, new { Login = login.Trim().ToUpperInvariant() }, cancellationToken: cancellationToken));
        var verification = Hasher.VerifyHashedPassword(user?.Login ?? "dummy", user?.SenhaHash ?? DummyHash, password);
        if (user is null || !user.Ativo || user.Bloqueado) return null;
        if (verification == PasswordVerificationResult.Failed)
        {
            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE infra.usuarios SET falhas = falhas + 1,
                    bloqueado_ate = CASE WHEN falhas + 1 >= 5 THEN clock_timestamp() + interval '5 minutes' ELSE bloqueado_ate END
                WHERE id = @Id
                """, new { user.Id }, cancellationToken: cancellationToken));
            return null;
        }
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE infra.usuarios SET falhas = 0, bloqueado_ate = NULL, senha_hash = @Hash WHERE id = @Id
            """, new { user.Id, Hash = verification == PasswordVerificationResult.SuccessRehashNeeded
                ? Hasher.HashPassword(user.Login, password) : user.SenhaHash }, cancellationToken: cancellationToken));
        return new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Nome)
        ], "Cookies"));
    }

    public async Task<IReadOnlyList<AccessScope>> ListScopesAsync(ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var actorId = ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<AccessScope>(new CommandDefinition("""
            SELECT a.empresa_id AS EmpresaId, a.estabelecimento_id AS EstabelecimentoId,
                e.nome AS Empresa, s.nome AS Estabelecimento, s.tipo::text AS Tipo
            FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
            JOIN infra.empresas e ON e.id=a.empresa_id
            JOIN infra.estabelecimentos s ON s.empresa_id=a.empresa_id AND s.id=a.estabelecimento_id
            WHERE a.usuario_id=@ActorId AND u.ativo AND e.ativo AND s.ativo
            ORDER BY e.nome, s.tipo DESC, s.nome
            """, new { ActorId = actorId }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task RequireAsync(ClaimsPrincipal actor, Guid empresaId, Guid estabelecimentoId, string permission, CancellationToken cancellationToken)
    {
        var actorId = ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        var allowed = await connection.QuerySingleAsync<bool>(new CommandDefinition("""
            SELECT EXISTS (
                SELECT 1 FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
                JOIN infra.empresas e ON e.id=a.empresa_id
                JOIN infra.estabelecimentos s ON s.empresa_id=a.empresa_id AND s.id=a.estabelecimento_id
                WHERE a.usuario_id=@ActorId AND a.empresa_id=@EmpresaId AND a.estabelecimento_id=@EstabelecimentoId
                  AND @Permission=ANY(a.permissoes) AND u.ativo AND e.ativo AND s.ativo)
            """, new { ActorId = actorId, EmpresaId = empresaId, EstabelecimentoId = estabelecimentoId, Permission = permission }, cancellationToken: cancellationToken));
        if (!allowed) throw new AccessDeniedException();
    }

    public static Guid ActorId(ClaimsPrincipal actor)
    {
        if (actor.Identity?.IsAuthenticated != true || !Guid.TryParse(actor.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            throw new AccessDeniedException();
        return id;
    }
}

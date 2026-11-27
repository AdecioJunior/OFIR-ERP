using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed record AccessScope(Guid EmpresaId, Guid EstabelecimentoId, string Empresa, string Estabelecimento, string Tipo,
    bool CanConsultCatalogs, bool CanManageOrganization, bool CanManageAccess,bool CanConsultStock,bool CanMoveStock,
    bool CanReserveStock,bool CanReverseStock,bool CanDispatchStock,bool CanReceiveStock,bool CanResolveStock,
    bool CanConsultProduction=false,bool CanManageProduction=false,bool CanReportProduction=false,bool CanReverseProduction=false,bool CanManagePrivacy=false,bool CanManageIntegrations=false,bool CanConsultPurchases=false,bool CanManagePurchases=false,bool CanReceivePurchases=false,bool CanConsultRequisitions=false,bool CanManageRequisitions=false,bool CanApprovePurchases=false);
public sealed record LocalUser(Guid Id, string Login, string Nome, string SenhaHash, bool Ativo, bool Bloqueado, bool TrocarSenha, long VersaoSessao);
public sealed class AccessDeniedException : Exception;

// Identidade e escopo organizacional são serviços compartilhados da aplicação.
// A UI e os endpoints devem passar a identidade autenticada, nunca um ID livre vindo do comando.
public sealed class AccessService(NpgsqlDataSource source)
{
    public static Task RequireInSessionAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,string permission,CancellationToken ct)=>ApplicationAuthorization.RequireAsync(s.Connection,s.Transaction,actor,company,branch,[permission],ct);

    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("dummy", Guid.NewGuid().ToString());

    public async Task<ClaimsPrincipal?> LoginAsync(string login, string password, CancellationToken cancellationToken)
    {
        if (login.Length > 80 || password.Length > 256) return null;
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        var user = await connection.QuerySingleOrDefaultAsync<LocalUser>(new CommandDefinition("""
            SELECT id, login, nome, senha_hash AS SenhaHash, ativo,
                coalesce(bloqueado_ate > clock_timestamp(), false) AS Bloqueado,
                trocar_senha AS TrocarSenha, versao_sessao AS VersaoSessao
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
        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE infra.usuarios SET falhas = 0, bloqueado_ate = NULL, senha_hash = @Hash
            WHERE id = @Id AND ativo AND versao_sessao=@Version AND senha_hash=@OldHash
                AND (bloqueado_ate IS NULL OR bloqueado_ate <= clock_timestamp())
            """, new { user.Id, Version=user.VersaoSessao, OldHash=user.SenhaHash, Hash = verification == PasswordVerificationResult.SuccessRehashNeeded
                ? Hasher.HashPassword(user.Login, password) : user.SenhaHash }, cancellationToken: cancellationToken));
        if (updated != 1) return null;
        return new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Nome),
            new Claim("ofir.session_version", user.VersaoSessao.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("ofir.change_password", user.TrocarSenha ? "true" : "false")
        ], "Cookies"));
    }

    public async Task<IReadOnlyList<AccessScope>> ListScopesAsync(ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if(IntegrationAccess.IsIntegration(actor))throw new AccessDeniedException();
        var actorId = ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<AccessScope>(new CommandDefinition("""
            SELECT a.empresa_id AS EmpresaId, a.estabelecimento_id AS EstabelecimentoId,
                e.nome AS Empresa, s.nome AS Estabelecimento, s.tipo::text AS Tipo,
                'cadastros.consultar'=ANY(a.permissoes) AS CanConsultCatalogs,
                (s.tipo='M' AND 'organizacao.gerir'=ANY(a.permissoes)) AS CanManageOrganization,
                'acessos.gerir'=ANY(a.permissoes) AS CanManageAccess,
                'estoque.consultar'=ANY(a.permissoes) AS CanConsultStock,
                'estoque.movimentar'=ANY(a.permissoes) AS CanMoveStock,
                'estoque.reservar'=ANY(a.permissoes) AS CanReserveStock,
                'estoque.estornar'=ANY(a.permissoes) AS CanReverseStock,
                'estoque.expedir'=ANY(a.permissoes) AS CanDispatchStock,
                'estoque.receber'=ANY(a.permissoes) AS CanReceiveStock,
                'estoque.destinar'=ANY(a.permissoes) AS CanResolveStock,
                'producao.consultar'=ANY(a.permissoes) AS CanConsultProduction,
                'producao.gerir'=ANY(a.permissoes) AS CanManageProduction,
                'producao.apontar'=ANY(a.permissoes) AS CanReportProduction,
                'producao.estornar'=ANY(a.permissoes) AS CanReverseProduction,
                (s.tipo='M' AND 'privacidade.gerir'=ANY(a.permissoes)) AS CanManagePrivacy,
                'integracoes.gerir'=ANY(a.permissoes) AS CanManageIntegrations,
                'compras.consultar'=ANY(a.permissoes) AS CanConsultPurchases,
                'compras.gerir'=ANY(a.permissoes) AS CanManagePurchases,
                'compras.receber'=ANY(a.permissoes) AS CanReceivePurchases,
                'compras.requisicoes.consultar'=ANY(a.permissoes) AS CanConsultRequisitions,
                'compras.requisicoes.gerir'=ANY(a.permissoes) AS CanManageRequisitions,
                'compras.aprovar'=ANY(a.permissoes) AS CanApprovePurchases
            FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
            JOIN infra.empresas e ON e.id=a.empresa_id
            JOIN infra.estabelecimentos s ON s.empresa_id=a.empresa_id AND s.id=a.estabelecimento_id
            WHERE a.usuario_id=@ActorId AND u.ativo AND e.ativo AND s.ativo AND cardinality(a.permissoes)>0
                AND NOT u.trocar_senha AND u.versao_sessao=@SessionVersion
            ORDER BY e.nome, s.tipo DESC, s.nome
            """, new { ActorId = actorId, SessionVersion = SessionVersion(actor) }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task RequireAsync(ClaimsPrincipal actor, Guid empresaId, Guid estabelecimentoId, string permission, CancellationToken cancellationToken)
    {
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await ApplicationAuthorization.RequireAsync(connection,null,actor,empresaId,estabelecimentoId,[permission],cancellationToken);
    }

    public static Guid ActorId(ClaimsPrincipal actor)
    {
        if (actor.Identity?.IsAuthenticated != true || !Guid.TryParse(actor.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            throw new AccessDeniedException();
        return id;
    }

    public static long SessionVersion(ClaimsPrincipal actor) =>
        long.TryParse(actor.FindFirstValue("ofir.session_version"), out var version) ? version : 0;

    public static bool MustChangePassword(ClaimsPrincipal actor) => actor.FindFirstValue("ofir.change_password") == "true";

    public async Task<bool> IsSessionValidAsync(ClaimsPrincipal actor, CancellationToken ct)
    {
        var id = ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(ct);
        return await connection.QuerySingleAsync<bool>(new CommandDefinition("""
            SELECT EXISTS(SELECT 1 FROM infra.usuarios WHERE id=@Id AND ativo AND versao_sessao=@Version)
            """, new { Id=id, Version=SessionVersion(actor) }, cancellationToken:ct));
    }

    public async Task ChangePasswordAsync(ClaimsPrincipal actor, string currentPassword, string newPassword, CancellationToken ct)
    {
        if(IntegrationAccess.IsIntegration(actor))throw new AccessDeniedException();
        var id = ActorId(actor);
        UserAdministrationService.ValidatePassword(newPassword);
        if (currentPassword == newPassword) throw new CatalogValidationException("Escolha uma senha diferente da atual.");
        await using var connection = await source.OpenConnectionAsync(ct);
        var login = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT login FROM infra.usuarios WHERE id=@Id AND ativo AND versao_sessao=@Version",
            new { Id=id, Version=SessionVersion(actor) }, cancellationToken:ct));
        if (login is null) throw new AccessDeniedException();
        var verified = await LoginAsync(login, currentPassword, ct);
        if (verified is null || SessionVersion(verified) != SessionVersion(actor))
            throw new CatalogValidationException("Senha atual inválida ou acesso temporariamente bloqueado.");
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE infra.usuarios SET senha_hash=@Hash,trocar_senha=false,versao_sessao=versao_sessao+1,
                falhas=0,bloqueado_ate=NULL WHERE id=@Id AND ativo AND versao_sessao=@Version
            """, new { Id=id, Version=SessionVersion(actor), Hash=Hasher.HashPassword(login,newPassword) }, transaction,cancellationToken:ct));
        if (updated != 1) throw new AccessDeniedException();
        // Evento mínimo em cada vínculo, sem senha, hash ou identificação textual.
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO infra.auditoria(id,empresa_id,estabelecimento_id,usuario_id,operacao,dados,origem)
            SELECT gen_random_uuid(),empresa_id,estabelecimento_id,@Id,'acesso.senha.alterar','{}'::jsonb,'UI'
            FROM infra.acessos WHERE usuario_id=@Id
            """, new { Id=id },transaction,cancellationToken:ct));
        await transaction.CommitAsync(ct);
    }
}

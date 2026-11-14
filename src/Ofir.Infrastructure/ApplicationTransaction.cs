using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Microsoft.Extensions.Logging;

namespace Ofir.Infrastructure;

public sealed record DbSession(NpgsqlConnection Connection, NpgsqlTransaction Transaction);
public sealed class CatalogValidationException(string message) : Exception(message);
public sealed class CatalogConflictException : Exception;

public sealed class ApplicationTransaction(NpgsqlDataSource source,ILogger<ApplicationTransaction>? logger=null)
{
    public async Task<T> ExecuteAsync<T>(ClaimsPrincipal actor, Guid company, Guid branch, string permission,
        string operation, Func<DbSession,CancellationToken,Task<T>> action, CancellationToken cancellationToken, object? auditData = null)
    {
        var correlation=Guid.NewGuid();
        for(var attempt=0;;attempt++)
        {
            try {
                var result=await ExecuteOnceAsync(actor,company,branch,permission,operation,action,cancellationToken,auditData,correlation);
                logger?.LogInformation("Operação {Operation} confirmada. Empresa {Company} unidade {Branch} correlação {Correlation}",operation,company,branch,correlation);
                return result;
            }
            catch(PostgresException e) when(attempt<2 && e.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure)
            {
                logger?.LogWarning("Retentativa de {Operation}. SQLSTATE {SqlState} correlação {Correlation}",operation,e.SqlState,correlation);
                await Task.Delay(TimeSpan.FromMilliseconds(50*(attempt+1)+Random.Shared.Next(50)),cancellationToken);
            }
            catch(Exception e) {
                // Não registrar SQL, parâmetros, payloads ou mensagens de exceção que possam conter dados.
                logger?.LogWarning("Operação {Operation} não confirmada. Tipo {ErrorType} correlação {Correlation}",operation,e.GetType().Name,correlation);
                throw;
            }
        }
    }

    private async Task<T> ExecuteOnceAsync<T>(ClaimsPrincipal actor, Guid company, Guid branch, string permission,
        string operation, Func<DbSession,CancellationToken,Task<T>> action, CancellationToken cancellationToken, object? auditData,Guid correlation)
    {
        var actorId = AccessService.ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var session = new DbSession(connection, transaction);
        // Locks de leitura preservam usuário, escopo e permissão durante a gravação.
        var granted = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
            SELECT a.usuario_id FROM infra.acessos a JOIN infra.usuarios u ON u.id=a.usuario_id
            JOIN infra.empresas e ON e.id=a.empresa_id
            JOIN infra.estabelecimentos s ON s.empresa_id=a.empresa_id AND s.id=a.estabelecimento_id
            WHERE a.usuario_id=@ActorId AND a.empresa_id=@Company AND a.estabelecimento_id=@Branch
                AND @Permission=ANY(a.permissoes) AND u.ativo AND e.ativo AND s.ativo
            FOR SHARE OF a,u,e,s
            """, new { ActorId=actorId, Company=company, Branch=branch, Permission=permission }, transaction, cancellationToken:cancellationToken));
        if (granted is null) throw new AccessDeniedException();
        var result = await action(session, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO infra.auditoria(id,empresa_id,estabelecimento_id,usuario_id,operacao,dados,origem,correlacao_id)
            VALUES(@Id,@Company,@Branch,@ActorId,@Operation,CAST(@Data AS jsonb),'UI',@Correlation)
            """, new { Id=Guid.NewGuid(), Company=company, Branch=branch, ActorId=actorId,
                Operation=operation, Data=JsonSerializer.Serialize(new { result, changes = auditData }), Correlation=correlation }, transaction, cancellationToken:cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

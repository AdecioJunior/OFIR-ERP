using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Ofir.Infrastructure;

public sealed record DbSession(NpgsqlConnection Connection, NpgsqlTransaction Transaction);
public sealed class CatalogValidationException(string message) : Exception(message);
public sealed class CatalogConflictException : Exception;
public sealed class IdempotencyConflictException : Exception;
public sealed record OperationReceipt(Guid ResultId,Guid ResourceId,DateTime ConfirmedUtc);
public sealed record AuditMetadata(Guid? TargetId = null, long? Version = null, bool? Active = null,
    Guid? ParentId = null, bool? Controlled = null, bool? GrantAccess = null, string[]? Permissions = null, bool? GrantAdministration = null,
    Guid? OperationId = null,string[]? PartnerRoles=null,string? ProductType=null,Guid? TargetBranchId=null);

public sealed class ApplicationTransaction(NpgsqlDataSource source,ILogger<ApplicationTransaction>? logger=null,ApplicationAvailability? availability=null)
{
    public async Task<OperationReceipt?> ReadConfirmedAsync(ClaimsPrincipal actor,Guid company,Guid branch,string[] permissions,string operation,Guid key,
        Func<DbSession,CancellationToken,Task> authorizeResource,Func<DbSession,Guid,CancellationToken,Task<Guid>> authorizeResult,CancellationToken ct)
    {
        if(key==Guid.Empty)throw new CatalogValidationException("Identificador da operação inválido.");
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);var s=new DbSession(c,tx);
        await ApplicationAuthorization.RequireAsync(c,tx,actor,company,branch,permissions,ct);
        await authorizeResource(s,ct);
        var confirmed=await c.QuerySingleOrDefaultAsync<ReceiptRow>(new CommandDefinition("""
            SELECT resultado_id AS ResultId,instante_utc AS ConfirmedUtc FROM infra.operacoes_idempotentes
            WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND tipo_operacao=@Operation AND operacao_id=@Key
            """,new{Company=company,Branch=branch,Operation=operation,Key=key},tx,cancellationToken:ct));
        OperationReceipt? result=null;
        if(confirmed is not null)result=new(confirmed.ResultId,await authorizeResult(s,confirmed.ResultId,ct),confirmed.ConfirmedUtc);
        await tx.CommitAsync(ct);return result;
    }
    private sealed record ReceiptRow(Guid ResultId,DateTime ConfirmedUtc);
    private sealed record IdempotentOperation(Guid Key,string Hash,Guid ResultId,Func<DbSession,CancellationToken,Task> AuthorizeResource);
    private sealed record ConfirmedOperation(Guid EstabelecimentoId,string HashComando,Guid ResultadoId);

    public Task<T> ExecuteAsync<T>(ClaimsPrincipal actor, Guid company, Guid branch, string permission,
        string operation, Func<DbSession,CancellationToken,Task<T>> action, CancellationToken cancellationToken, AuditMetadata? auditData = null)
        => ExecuteCoreAsync(actor,company,branch,permission,operation,action,cancellationToken,auditData,null);

    public Task<Guid> ExecuteIdempotentAsync(ClaimsPrincipal actor,Guid company,Guid branch,string permission,string operation,
        Guid key,string commandHash,Func<DbSession,CancellationToken,Task> authorizeResource,
        Func<DbSession,Guid,CancellationToken,Task> action,CancellationToken ct,string[]? additionalPermissions=null)
    {
        if(key==Guid.Empty || commandHash.Length!=64 || commandHash.Any(c=>!char.IsAsciiHexDigit(c) || char.IsUpper(c)))
            throw new CatalogValidationException("Identificador da operação inválido.");
        var resultId=Guid.NewGuid();
        return ExecuteCoreAsync(actor,company,branch,permission,operation,async(s,token)=> {
            await action(s,resultId,token);
            return resultId;
        },ct,new AuditMetadata(OperationId:key),new IdempotentOperation(key,commandHash,resultId,authorizeResource),additionalPermissions);
    }

    private async Task<T> ExecuteCoreAsync<T>(ClaimsPrincipal actor, Guid company, Guid branch, string permission,
        string operation, Func<DbSession,CancellationToken,Task<T>> action, CancellationToken cancellationToken, AuditMetadata? auditData,IdempotentOperation? idempotency,string[]? additionalPermissions=null)
    {
        using var admission=availability?.Enter();
        var correlation=OperationCorrelation.Current??Guid.NewGuid();
        var timer=Stopwatch.StartNew();
        var success=false;
        try
        {
        for(var attempt=0;;attempt++)
        {
            try {
                var permissions=new[]{permission}.Concat(additionalPermissions??[]).Distinct(StringComparer.Ordinal).ToArray();
                var result=await ExecuteOnceAsync(actor,company,branch,permissions,operation,action,cancellationToken,auditData,correlation,idempotency);
                logger?.LogInformation("Operação {Operation} confirmada. Empresa {Company} unidade {Branch} correlação {Correlation}",operation,company,branch,correlation);
                success=true;
                return result;
            }
            catch(PostgresException e) when(attempt<2 && e.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure)
            {
                logger?.LogWarning("Retentativa de {Operation}. SQLSTATE {SqlState} correlação {Correlation}",operation,e.SqlState,correlation);
                await Task.Delay(TimeSpan.FromMilliseconds(50*(1<<attempt)+Random.Shared.Next(25)),cancellationToken);
            }
            catch(Exception e) {
                // Não registrar SQL, parâmetros, payloads ou mensagens de exceção que possam conter dados.
                if(e is CatalogValidationException or CatalogConflictException or IdempotencyConflictException or AccessDeniedException)
                    logger?.LogWarning("Operação {Operation} não confirmada. Tipo {ErrorType} correlação {Correlation}",operation,e.GetType().Name,correlation);
                else logger?.LogError(e,"Operação {Operation} falhou. Tipo {ErrorType} correlação {Correlation}",operation,e.GetType().Name,correlation);
                throw;
            }
        }
        }
        finally { OfirMetrics.RecordOperation(operation,success,timer.Elapsed); }
    }

    private async Task<T> ExecuteOnceAsync<T>(ClaimsPrincipal actor, Guid company, Guid branch, string[] permissions,
        string operation, Func<DbSession,CancellationToken,Task<T>> action, CancellationToken cancellationToken, AuditMetadata? auditData,Guid correlation,IdempotentOperation? idempotency)
    {
        var actorId = AccessService.ActorId(actor);
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var session = new DbSession(connection, transaction);
        await ApplicationAuthorization.RequireAsync(connection,transaction,actor,company,branch,permissions,cancellationToken);
        if(idempotency is not null)
        {
            // Autorização de empresa/unidade E recurso ocorre antes de recuperar qualquer resultado.
            await idempotency.AuthorizeResource(session,cancellationToken);
            var args=new { Company=company,Branch=branch,Operation=operation,idempotency.Key,idempotency.Hash,idempotency.ResultId };
            var claimed=await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO infra.operacoes_idempotentes(empresa_id,tipo_operacao,operacao_id,estabelecimento_id,hash_comando,resultado_id)
                VALUES(@Company,@Operation,@Key,@Branch,@Hash,@ResultId) ON CONFLICT DO NOTHING
                """,args,transaction,cancellationToken:cancellationToken));
            if(claimed==0)
            {
                var confirmed=await connection.QuerySingleAsync<ConfirmedOperation>(new CommandDefinition("""
                    SELECT estabelecimento_id AS EstabelecimentoId,hash_comando::text AS HashComando,resultado_id AS ResultadoId
                    FROM infra.operacoes_idempotentes WHERE empresa_id=@Company AND tipo_operacao=@Operation AND operacao_id=@Key
                    """,args,transaction,cancellationToken:cancellationToken));
                if(confirmed.EstabelecimentoId!=branch) throw new AccessDeniedException();
                if(!string.Equals(confirmed.HashComando,idempotency.Hash,StringComparison.Ordinal)) throw new IdempotencyConflictException();
                await transaction.CommitAsync(cancellationToken);
                // Somente ExecuteIdempotentAsync, cujo resultado é Guid, utiliza este protocolo.
                return (T)(object)confirmed.ResultadoId;
            }
        }
        var result = await action(session, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO infra.auditoria(id,empresa_id,estabelecimento_id,usuario_id,operacao,dados,origem,correlacao_id)
            VALUES(@Id,@Company,@Branch,@ActorId,@Operation,CAST(@Data AS jsonb),@Origin,@Correlation)
            """, new { Id=Guid.NewGuid(), Company=company, Branch=branch, ActorId=actorId,
                Operation=operation, Origin=IntegrationAccess.IsIntegration(actor)?"API":"UI", Data=JsonSerializer.Serialize(new { TargetId = auditData?.TargetId ?? (result is Guid id ? id : (Guid?)null), Changes = auditData }), Correlation=correlation }, transaction, cancellationToken:cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

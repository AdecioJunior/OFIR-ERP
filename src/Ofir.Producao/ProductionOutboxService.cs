using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed record OutboxSettings(bool Enabled=false,int LeaseSeconds=30,int MaxAttempts=5,int RetryBaseSeconds=2,int PollMilliseconds=1000,int DeliveryTimeoutSeconds=10)
{
    public void Validate()
    {
        if(LeaseSeconds is <3 or >300 || MaxAttempts is <1 or >20 || RetryBaseSeconds is <1 or >60 || PollMilliseconds is <100 or >60000 || DeliveryTimeoutSeconds<1 || DeliveryTimeoutSeconds>=LeaseSeconds)
            throw new InvalidOperationException("OFIR_OUTBOX_CONFIG_INVALID: confira limites de entrega, tentativas e reivindicação.");
    }
}
public sealed record OutboxClaim(Guid Id,Guid EmpresaId,Guid EstabelecimentoId,Guid OrdemId,string Tipo,string Dados,Guid LeaseId,DateTime LeaseUntil,int Tentativa,int Total);
public sealed record OutboxDelivery(Guid Id,Guid OrdemId,string Referencia,string Tipo,DateTime CriadaUtc,string Estado,int Tentativas,int Total,DateTime ProximaUtc,DateTime? LeaseUntil,DateTime? EntregueUtc,string? Erro,long Versao,int Duplicatas);
public sealed record OutboxAttempt(string Tipo,DateTime InstanteUtc,int Tentativa,string? Codigo);
public sealed record OutboxPage(IReadOnlyList<OutboxDelivery> Rows,bool HasMore,int Page);

public sealed class ProductionOutboxService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public const string Destination="simulador-local-v1";
    public async Task<OutboxClaim?> ClaimAsync(OutboxSettings settings,CancellationToken ct)
    {
        settings.Validate();
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            INSERT INTO prod.outbox_entregas(empresa_id,estabelecimento_id,evento_id,destino)
            SELECT o.empresa_id,o.estabelecimento_id,o.id,@Destination FROM prod.outbox o
            WHERE NOT EXISTS(SELECT 1 FROM prod.outbox_entregas p WHERE p.evento_id=o.id AND p.destino=@Destination)
            ORDER BY o.criada_utc,o.id LIMIT 100 ON CONFLICT DO NOTHING;
            WITH expired AS (
                UPDATE prod.outbox_entregas SET estado='F',reivindicacao_id=NULL,reivindicada_ate=NULL,erro_codigo='LEASE_EXHAUSTED',versao=versao+1
                WHERE destino=@Destination AND estado='L' AND reivindicada_ate<=clock_timestamp() AND tentativas_ciclo>=@MaxAttempts
                RETURNING empresa_id,estabelecimento_id,evento_id,destino,total_tentativas
            ) INSERT INTO prod.outbox_tentativas(id,empresa_id,estabelecimento_id,evento_id,destino,total_tentativa,tipo,codigo)
              SELECT gen_random_uuid(),empresa_id,estabelecimento_id,evento_id,destino,total_tentativas,'EXPIRADA','LEASE_EXHAUSTED' FROM expired
            """,new{Destination,settings.MaxAttempts},tx,cancellationToken:ct));
        var claim=await c.QuerySingleOrDefaultAsync<OutboxClaim>(new CommandDefinition("""
            WITH candidate AS (
                SELECT p.empresa_id,p.estabelecimento_id,p.evento_id,p.destino FROM prod.outbox_entregas p
                JOIN prod.outbox o ON o.id=p.evento_id AND o.empresa_id=p.empresa_id AND o.estabelecimento_id=p.estabelecimento_id
                WHERE p.destino=@Destination AND p.tentativas_ciclo<@MaxAttempts AND
                    ((p.estado='P' AND p.proxima_utc<=clock_timestamp()) OR (p.estado='L' AND p.reivindicada_ate<=clock_timestamp()))
                ORDER BY o.criada_utc,o.id FOR UPDATE OF p SKIP LOCKED LIMIT 1
            ), claimed AS (
                UPDATE prod.outbox_entregas p SET estado='L',reivindicacao_id=gen_random_uuid(),reivindicada_ate=clock_timestamp()+make_interval(secs=>@LeaseSeconds),
                    tentativas_ciclo=tentativas_ciclo+1,total_tentativas=total_tentativas+1,erro_codigo=NULL,versao=versao+1
                FROM candidate q WHERE p.empresa_id=q.empresa_id AND p.estabelecimento_id=q.estabelecimento_id AND p.evento_id=q.evento_id AND p.destino=q.destino
                RETURNING p.*
            ) SELECT o.id,o.empresa_id AS EmpresaId,o.estabelecimento_id AS EstabelecimentoId,o.ordem_id AS OrdemId,o.tipo,o.dados::text AS Dados,
                p.reivindicacao_id AS LeaseId,p.reivindicada_ate AS LeaseUntil,p.tentativas_ciclo AS Tentativa,p.total_tentativas AS Total
              FROM claimed p JOIN prod.outbox o ON o.id=p.evento_id
            """,new{Destination,settings.MaxAttempts,settings.LeaseSeconds},tx,cancellationToken:ct));
        if(claim is not null)await Attempt(c,tx,claim,"REIVINDICADA",null,ct);
        await tx.CommitAsync(ct);return claim;
    }

    public async Task<bool> AcknowledgeAsync(OutboxClaim claim,CancellationToken ct)
    {
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        var changed=await c.ExecuteAsync(new CommandDefinition("""
            UPDATE prod.outbox_entregas SET estado='E',entregue_utc=clock_timestamp(),reivindicacao_id=NULL,reivindicada_ate=NULL,erro_codigo=NULL,versao=versao+1
            WHERE empresa_id=@EmpresaId AND estabelecimento_id=@EstabelecimentoId AND evento_id=@Id AND destino=@Destination
                AND estado='L' AND reivindicacao_id=@LeaseId AND reivindicada_ate>clock_timestamp()
            """,new{claim.EmpresaId,claim.EstabelecimentoId,claim.Id,claim.LeaseId,Destination},tx,cancellationToken:ct));
        if(changed==1)await Attempt(c,tx,claim,"RECEBIDA",null,ct);
        await tx.CommitAsync(ct);return changed==1;
    }

    public async Task<bool> FailAsync(OutboxClaim claim,OutboxSettings settings,string code,bool permanent,CancellationToken ct)
    {
        settings.Validate();
        if(code is not ("DELIVERY_FAILED" or "DELIVERY_TIMEOUT" or "EVENT_SCHEMA_INVALID" or "EVENT_TYPE_UNSUPPORTED" or "EVENT_CONTENT_CHANGED"))code="DELIVERY_FAILED";
        var terminal=permanent||claim.Tentativa>=settings.MaxAttempts;
        var seconds=Math.Min(300,settings.RetryBaseSeconds*Math.Pow(2,Math.Min(claim.Tentativa-1,8)))+Random.Shared.NextDouble();
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        var changed=await c.ExecuteAsync(new CommandDefinition("""
            UPDATE prod.outbox_entregas SET estado=@State,proxima_utc=clock_timestamp()+make_interval(secs=>@Seconds),
                reivindicacao_id=NULL,reivindicada_ate=NULL,erro_codigo=@Code,versao=versao+1
            WHERE empresa_id=@EmpresaId AND estabelecimento_id=@EstabelecimentoId AND evento_id=@Id AND destino=@Destination
                AND estado='L' AND reivindicacao_id=@LeaseId AND reivindicada_ate>clock_timestamp()
            """,new{claim.EmpresaId,claim.EstabelecimentoId,claim.Id,claim.LeaseId,Destination,State=terminal?"F":"P",Seconds=seconds,Code=code},tx,cancellationToken:ct));
        if(changed==1)await Attempt(c,tx,claim,"FALHA",code,ct);
        await tx.CommitAsync(ct);return changed==1;
    }

    private static Task Attempt(NpgsqlConnection c,NpgsqlTransaction tx,OutboxClaim claim,string type,string? code,CancellationToken ct)=>c.ExecuteAsync(new CommandDefinition("""
        INSERT INTO prod.outbox_tentativas(id,empresa_id,estabelecimento_id,evento_id,destino,total_tentativa,tipo,codigo)
        VALUES(@AttemptId,@EmpresaId,@EstabelecimentoId,@Id,@Destination,@Total,@Type,@Code)
        """,new{AttemptId=Guid.NewGuid(),claim.EmpresaId,claim.EstabelecimentoId,claim.Id,Destination,claim.Total,Type=type,Code=code},tx,cancellationToken:ct));

    public async Task<OutboxPage> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,string? state,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"integracoes.gerir",ct);
        if(page is <1 or >1000000 || state is not (null or "" or "P" or "L" or "E" or "F"))throw new CatalogValidationException("Confira os filtros da fila.");
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<OutboxDelivery>(new CommandDefinition("""
            SELECT o.id,o.ordem_id AS OrdemId,ord.referencia,o.tipo,o.criada_utc AS CriadaUtc,coalesce(p.estado,'P')::text AS Estado,
                coalesce(p.tentativas_ciclo,0) AS Tentativas,coalesce(p.total_tentativas,0) AS Total,coalesce(p.proxima_utc,o.criada_utc) AS ProximaUtc,
                p.reivindicada_ate AS LeaseUntil,p.entregue_utc AS EntregueUtc,p.erro_codigo AS Erro,coalesce(p.versao,0) AS Versao,coalesce(r.duplicatas,0) AS Duplicatas
            FROM prod.outbox o JOIN prod.ordens ord ON ord.empresa_id=o.empresa_id AND ord.estabelecimento_id=o.estabelecimento_id AND ord.id=o.ordem_id
            LEFT JOIN prod.outbox_entregas p ON p.evento_id=o.id AND p.destino=@Destination
            LEFT JOIN prod.integracao_recebimentos r ON r.empresa_id=o.empresa_id AND r.estabelecimento_id=o.estabelecimento_id AND r.evento_id=o.id AND r.destino=@Destination
            WHERE o.empresa_id=@Company AND o.estabelecimento_id=@Branch AND (@State IS NULL OR coalesce(p.estado,'P')=@State)
            ORDER BY o.criada_utc DESC,o.id DESC OFFSET @Offset LIMIT 51
            """,new{Company=company,Branch=branch,Destination,State=string.IsNullOrEmpty(state)?null:state,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }

    public Task<Guid> ReprocessAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid message,long version,CancellationToken ct)
        =>transactions.ExecuteAsync(actor,company,branch,"integracoes.gerir","producao.outbox.reprocessar",async(s,token)=>
        {
            var total=await s.Connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition("""
                UPDATE prod.outbox_entregas SET estado='P',tentativas_ciclo=0,proxima_utc=clock_timestamp(),erro_codigo=NULL,versao=versao+1
                WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND evento_id=@Message AND destino=@Destination AND estado='F' AND versao=@Version
                RETURNING total_tentativas
                """,new{Company=company,Branch=branch,Message=message,Destination,Version=version},s.Transaction,cancellationToken:token));
            if(total is null)throw new CatalogConflictException();
            await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO prod.outbox_tentativas(id,empresa_id,estabelecimento_id,evento_id,destino,total_tentativa,tipo)
                VALUES(@Id,@Company,@Branch,@Message,@Destination,@Total,'REPROCESSADA')
                """,new{Id=Guid.NewGuid(),Company=company,Branch=branch,Message=message,Destination,Total=total.Value},s.Transaction,cancellationToken:token));
            return message;
        },ct,new AuditMetadata(TargetId:message,Version:version));

    public async Task<IReadOnlyList<OutboxAttempt>> HistoryAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid message,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"integracoes.gerir",ct);
        if(page is <1 or >1000000)throw new CatalogValidationException("Página inválida.");
        await using var c=await source.OpenConnectionAsync(ct);
        return (await c.QueryAsync<OutboxAttempt>(new CommandDefinition("""
            SELECT tipo,instante_utc AS InstanteUtc,total_tentativa AS Tentativa,codigo
            FROM prod.outbox_tentativas WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND evento_id=@Message AND destino=@Destination
            ORDER BY instante_utc DESC,id DESC OFFSET @Offset LIMIT 21
            """,new{Company=company,Branch=branch,Message=message,Destination,Offset=(page-1)*20},cancellationToken:ct))).AsList();
    }
}

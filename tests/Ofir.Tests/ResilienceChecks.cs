using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Producao;
namespace Ofir.Tests;

internal static class ResilienceChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ProductionOrderService production,ClaimsPrincipal actor,Guid company,Guid branch,ReportInput prior,Guid priorResult)
    {
        var ct=CancellationToken.None;var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'integracoes.gerir') WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch",new{User=AccessService.ActorId(actor),Company=company,Branch=branch});
        var status=await production.StatusAsync(actor,company,branch,"producao.apontar",prior.OperationId,prior.OrdemId,prior.EtapaId,ct);
        Assert.NotNull(status);Assert.Equal(priorResult,status.ResultId);
        Assert.Null(await production.StatusAsync(actor,company,branch,"producao.apontar",Guid.NewGuid(),prior.OrdemId,prior.EtapaId,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.StatusAsync(actor,company,branch,"producao.apontar",prior.OperationId,Guid.NewGuid(),prior.EtapaId,ct));
        var identities=new IntegrationIdentityService(source,access,tx);
        const string issuer="https://ofir.local/issuer";var subject="sprint05-"+Guid.NewGuid().ToString("N");
        var profile=await identities.CreateAsync(actor,company,branch,"Simulador de teste",issuer,subject,["producao.consultar","producao.apontar"],DateTime.UtcNow.AddHours(1),ct);
        var principal=await identities.ResolveAsync(issuer,subject,company,branch,ct);Assert.NotNull(principal);
        Assert.NotEmpty(await production.ListAsync(principal,company,branch,1,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(principal,company,branch,"integracoes.gerir",ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ListAsync(principal,company,Guid.NewGuid(),1,ct));
        var queue=new ProductionOutboxService(source,access,tx);var receiver=new LocalProductionReceiver(source);
        var settings=new OutboxSettings(LeaseSeconds:10,DeliveryTimeoutSeconds:2,MaxAttempts:2,RetryBaseSeconds:1);
        var claims=await Task.WhenAll(queue.ClaimAsync(settings,ct),queue.ClaimAsync(settings,ct));
        Assert.All(claims,c=>Assert.NotNull(c));Assert.NotEqual(claims[0]!.Id,claims[1]!.Id);
        var first=claims.OrderBy(c=>c!.Id).First()!;
        // Receive committed; process dies before acknowledgement. Only the lease is advanced in this disposable database.
        await receiver.ReceiveAsync(first,ct);
        await owner.ExecuteAsync("UPDATE prod.outbox_entregas SET reivindicada_ate=clock_timestamp()-interval '1 second' WHERE evento_id=@Id",new{first.Id});
        var again=await queue.ClaimAsync(settings,ct);Assert.NotNull(again);Assert.Equal(first.Id,again.Id);Assert.NotEqual(first.LeaseId,again.LeaseId);
        await receiver.ReceiveAsync(again,ct);Assert.False(await queue.AcknowledgeAsync(first,ct));Assert.True(await queue.AcknowledgeAsync(again,ct));
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT duplicatas FROM prod.integracao_recebimentos WHERE evento_id=@Id",new{first.Id}));
        Assert.False(await queue.AcknowledgeAsync(again,ct));
        var second=claims.Single(c=>c!.Id!=first.Id)!;
        Assert.True(await queue.FailAsync(second,settings,"DELIVERY_FAILED",false,ct));
        await owner.ExecuteAsync("UPDATE prod.outbox_entregas SET proxima_utc=clock_timestamp()-interval '1 second' WHERE evento_id=@Id",new{second.Id});
        var retry=await queue.ClaimAsync(settings,ct);Assert.NotNull(retry);Assert.Equal(second.Id,retry.Id);Assert.Equal(2,retry.Tentativa);
        Assert.True(await queue.FailAsync(retry,settings,"DELIVERY_FAILED",false,ct));
        var failed=(await queue.ListAsync(actor,company,branch,"F",1,ct)).Rows.Single(r=>r.Id==second.Id);
        Assert.Equal(2,failed.Total);Assert.Equal(2,failed.Tentativas);
        await queue.ReprocessAsync(actor,company,branch,second.Id,failed.Versao,ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>queue.ReprocessAsync(actor,company,branch,second.Id,failed.Versao,ct));
        var processed=await queue.ClaimAsync(settings,ct);Assert.NotNull(processed);Assert.Equal(second.Id,processed.Id);Assert.Equal(1,processed.Tentativa);Assert.Equal(3,processed.Total);
        await receiver.ReceiveAsync(processed,ct);Assert.True(await queue.AcknowledgeAsync(processed,ct));
        var history=await queue.HistoryAsync(actor,company,branch,second.Id,1,ct);Assert.Contains(history,h=>h.Tipo=="REPROCESSADA");Assert.Equal(2,history.Count(h=>h.Tipo=="FALHA"));
        var exhausted=await queue.ClaimAsync(settings with{MaxAttempts=1},ct);Assert.NotNull(exhausted);
        await owner.ExecuteAsync("UPDATE prod.outbox_entregas SET reivindicada_ate=clock_timestamp()-interval '1 second' WHERE evento_id=@Id",new{exhausted.Id});
        var next=await queue.ClaimAsync(settings with{MaxAttempts=1},ct);Assert.True(next is null||next.Id!=exhausted.Id);
        Assert.Equal("F",await owner.QuerySingleAsync<string>("SELECT estado::text FROM prod.outbox_entregas WHERE evento_id=@Id",new{exhausted.Id}));
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var sql in new[]{"DELETE FROM prod.outbox_tentativas","UPDATE prod.outbox_tentativas SET codigo='changed'","UPDATE prod.integracao_recebimentos SET hash_evento=repeat('a',64)","DELETE FROM infra.integracao_acessos"})
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql))).SqlState);
        await Sprint5HttpChecks.VerifyAsync(owner,source,actor,company,branch,subject,prior);
        await identities.RevokeAsync(actor,company,branch,profile,1,ct);
        Assert.Null(await identities.ResolveAsync(issuer,subject,company,branch,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.ListAsync(principal,company,branch,1,ct));
    }
}

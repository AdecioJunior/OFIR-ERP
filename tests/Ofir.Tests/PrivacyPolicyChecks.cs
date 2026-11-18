using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class PrivacyPolicyChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var company=Guid.NewGuid();var branch=Guid.NewGuid();var subsidiary=Guid.NewGuid();var actorId=Guid.NewGuid();var foreign=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'PRIVACY','Privacidade sintética');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Subsidiary,@Company,'F','Filial','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@Actor,'PRIVACY.TEST','Responsável sintético','not-used');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES(@Actor,@Company,@Branch,ARRAY['privacidade.gerir']),(@Actor,@Company,@Subsidiary,ARRAY['privacidade.gerir']);
            """,new{Company=company,Branch=branch,Subsidiary=subsidiary,Actor=actorId});
        var actor=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,actorId.ToString()),new Claim("ofir.session_version","1")],"test"));
        var policies=new PrivacyPolicyService(source,new(source),new(source));var ct=CancellationToken.None;
        var draft=new PrivacyPolicyInput("CONTAS",0,"","","",null,"","AVALIAR","",false);
        var id=await policies.SaveAsync(actor,company,branch,draft,ct);
        var row=Assert.Single(await policies.ListAsync(actor,company,branch,ct));
        Assert.False(row.Validated);Assert.Null(row.Days);Assert.Equal(actorId,row.ResponsibleId);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>policies.SaveAsync(actor,company,branch,draft,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>policies.SaveAsync(actor,company,branch,draft with{Version=1,Validated=true},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>policies.SaveAsync(actor,company,branch,draft with{Version=1,Days=0},ct));
        Assert.Single(await policies.HistoryAsync(actor,company,branch,"CONTAS",1,ct));
        var agreement=draft with{Version=1,Purpose="FINALIDADE-PRIVADA",Basis="Fundamento avaliado",StartEvent="Fim do vínculo",Criterion="Revisar impedimentos ao fim do vínculo",ClientReference="Decisão de homologação sintética",Validated=true};
        await policies.SaveAsync(actor,company,branch,agreement,ct);
        row=Assert.Single(await policies.ListAsync(actor,company,branch,ct));Assert.Equal(2,row.Version);Assert.True(row.Validated);
        Assert.Equal(2,(await policies.HistoryAsync(actor,company,branch,"CONTAS",1,ct)).Count);
        var audit=await owner.QuerySingleAsync<string>("SELECT dados::text FROM infra.auditoria WHERE empresa_id=@Company AND dados->>'TargetId'=@Id ORDER BY instante_utc DESC LIMIT 1",new{Company=company,Id=id.ToString()});
        Assert.DoesNotContain("FINALIDADE-PRIVADA",audit);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>policies.ListAsync(actor,company,subsidiary,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>policies.SaveAsync(actor,company,subsidiary,draft with{Category="LOGS"},ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>policies.ListAsync(actor,foreign,branch,ct));
        await using var app=await source.OpenConnectionAsync();
        var denied=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync("DELETE FROM infra.politicas_privacidade_historico WHERE empresa_id=@Company",new{Company=company}));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,denied.SqlState);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes='{}' WHERE empresa_id=@Company",new{Company=company});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>policies.HistoryAsync(actor,company,branch,"CONTAS",1,ct));
    }
}

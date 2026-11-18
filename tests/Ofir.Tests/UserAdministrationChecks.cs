using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class UserAdministrationChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner, NpgsqlDataSource source, string appConnection)
    {
        var ct=CancellationToken.None;
        var company=Guid.NewGuid(); var branch=Guid.NewGuid(); var otherBranch=Guid.NewGuid();
        var otherCompany=Guid.NewGuid(); var foreignBranch=Guid.NewGuid();
        var adminId=Guid.NewGuid(); var foreignUser=Guid.NewGuid();
        const string initial="Synthetic-initial-123!";
        const string changed="Synthetic-changed-456!";
        var hash=new Microsoft.AspNetCore.Identity.PasswordHasher<string>().HashPassword("ADMIN.TEST",initial);
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'USERS','Empresa testes acesso'),(@OtherCompany,'USERS.OTHER','Outra empresa');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES
                (@Branch,@Company,'M','Matriz','M'),(@ForeignBranch,@OtherCompany,'M','Outra matriz','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id)
                VALUES(@OtherBranch,@Company,'F','Filial','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES
                (@Admin,'ADMIN.TEST','Administrador sintético',@Hash),(@Foreign,'FOREIGN.TEST','Pessoa de outra empresa',@Hash);
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
                (@Admin,@Company,@Branch,ARRAY['acessos.gerir','cadastros.consultar']),
                (@Foreign,@OtherCompany,@ForeignBranch,ARRAY['cadastros.consultar']);
            """,new {Company=company,OtherCompany=otherCompany,Branch=branch,OtherBranch=otherBranch,ForeignBranch=foreignBranch,Admin=adminId,Foreign=foreignUser,Hash=hash});
        var access=new AccessService(source);
        var transactions=new ApplicationTransaction(source);
        var users=new UserAdministrationService(source,access,transactions);
        var admin=(await access.LoginAsync("ADMIN.TEST",initial,ct))!;
        Assert.NotNull(admin);
        Assert.DoesNotContain(await users.ListAsync(admin,company,branch,ct),r=>r.Id==foreignUser);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>users.ListAsync(admin,otherCompany,foreignBranch,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>users.CreateAsync(admin,company,branch,"ESCALATE.TEST","Negado",initial,["organizacao.gerir"],ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>users.CreateAsync(admin,company,branch,"INVALID.TEST","Negado",initial,["inventada"],ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>users.CreateAsync(admin,company,otherBranch,"BRANCH.TEST","Negado",initial,[],ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>users.CreateAsync(admin,company,branch,"WEAK.TEST","Negado","123",[],ct));
        var user=await users.CreateAsync(admin,company,branch,"PERSON.TEST","Nome pessoal sintético",initial,["cadastros.consultar"],ct);
        var pending=(await access.LoginAsync("PERSON.TEST",initial,ct))!;
        Assert.True(AccessService.MustChangePassword(pending));
        Assert.Empty(await access.ListScopesAsync(pending,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(pending,company,branch,"cadastros.consultar",ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>transactions.ExecuteAsync(pending,company,branch,"cadastros.consultar","test.forbidden",(_,_)=>Task.FromResult(user),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>access.ChangePasswordAsync(pending,"wrong",changed,ct));
        await access.ChangePasswordAsync(pending,initial,changed,ct);
        Assert.False(await access.IsSessionValidAsync(pending,ct));
        Assert.Null(await access.LoginAsync("PERSON.TEST",initial,ct));
        var person=(await access.LoginAsync("PERSON.TEST",changed,ct))!;
        Assert.False(AccessService.MustChangePassword(person));
        await access.RequireAsync(person,company,branch,"cadastros.consultar",ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>users.ListAsync(person,company,branch,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>users.SavePermissionsAsync(admin,company,branch,foreignUser,0,[],ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>users.SavePermissionsAsync(admin,company,branch,adminId,1,[],ct));
        var version=(await users.ListAsync(admin,company,branch,ct)).Single(r=>r.Id==user).Versao;
        await users.SavePermissionsAsync(admin,company,branch,user,version,[],ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(person,company,branch,"cadastros.consultar",ct));
        Assert.Empty(await access.ListScopesAsync(person,ct));
        await Assert.ThrowsAsync<CatalogConflictException>(()=>users.SavePermissionsAsync(admin,company,branch,user,version,["cadastros.consultar"],ct));
        await users.SavePermissionsAsync(admin,company,branch,user,version+1,["cadastros.consultar"],ct);
        await access.RequireAsync(person,company,branch,"cadastros.consultar",ct);
        // Não se pode modificar ou remover uma permissão superior à do administrador.
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'organizacao.gerir') WHERE usuario_id=@User",new {User=user});
        await Assert.ThrowsAsync<CatalogConflictException>(()=>users.SavePermissionsAsync(admin,company,branch,user,version+2,[],ct));
        // Sem herança de administração para filiais; concessão explícita de fixture para este cenário.
        await owner.ExecuteAsync("INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@Admin,@Company,@Branch,ARRAY['acessos.gerir','cadastros.consultar'])",new {Admin=adminId,Company=company,Branch=otherBranch});
        await users.SavePermissionsAsync(admin,company,otherBranch,user,0,["cadastros.consultar"],ct);
        await access.RequireAsync(person,company,otherBranch,"cadastros.consultar",ct);
        // Uma conta já existente em outra empresa não é reaproveitada pelo login nem ganha vínculo.
        var before=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company});
        await Assert.ThrowsAsync<PostgresException>(()=>users.CreateAsync(admin,company,branch,"FOREIGN.TEST","Não criar",initial,[],ct));
        Assert.Equal(before,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company}));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.acessos WHERE usuario_id=@Foreign AND empresa_id=@Company",new {Foreign=foreignUser,Company=company}));
        var audit=await owner.QuerySingleAsync<string>("SELECT string_agg(dados::text,' ') FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company});
        Assert.DoesNotContain(initial,audit); Assert.DoesNotContain(changed,audit);
        Assert.DoesNotContain("Nome pessoal sintético",audit); Assert.DoesNotContain("PERSON.TEST",audit);
        Assert.DoesNotContain("AQAAAA",audit);
        // Concorrência de administradores: uma versão admite uma única alteração.
        var branchVersion=(await users.ListAsync(admin,company,otherBranch,ct)).Single(r=>r.Id==user).Versao;
        async Task<bool> TryChangeAsync(string[] permissions)
        {
            try { await users.SavePermissionsAsync(admin,company,otherBranch,user,branchVersion,permissions,ct); return true; }
            catch(CatalogConflictException) { return false; }
        }
        var outcomes=await Task.WhenAll(TryChangeAsync([]),TryChangeAsync(["cadastros.consultar"]));
        Assert.Single(outcomes,r=>r);
        // Uma nova filial só recebe administração quando solicitada explicitamente.
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_append(permissoes,'organizacao.gerir') WHERE usuario_id=@Admin AND estabelecimento_id=@Branch",new {Admin=adminId,Branch=branch});
        var org=new OrganizationService(source,access,transactions);
        var managedBranch=await org.SaveBranchAsync(admin,company,branch,null,"ADMIN.F","Filial administrável",true,0,false,ct,true);
        await access.RequireAsync(admin,company,managedBranch,"acessos.gerir",ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(admin,company,managedBranch,"cadastros.gerir",ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>org.SaveBranchAsync(admin,company,branch,null,"ESCALATE.F","Sem privilégio de cadastro",true,0,true,ct));
        // Trocar a senha novamente invalida também os casos de uso chamados com a identidade antiga.
        await access.ChangePasswordAsync(person,changed,"Synthetic-final-789!",ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(person,company,otherBranch,"cadastros.consultar",ct));
        Assert.False(await access.IsSessionValidAsync(person,ct));
        await using var app=await source.OpenConnectionAsync(ct);
        var denied=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync("UPDATE infra.usuarios SET nome='Não permitido' WHERE id=@User",new {User=user}));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,denied.SqlState);
        await AccessHttpChecks.VerifyAsync(owner,appConnection,company,branch,otherBranch,otherCompany,foreignBranch);
    }
}

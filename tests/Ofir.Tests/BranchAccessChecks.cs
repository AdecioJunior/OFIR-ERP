using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class BranchAccessChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;
        var company=Guid.NewGuid();var matrix=Guid.NewGuid();var branch=Guid.NewGuid();var admin=Guid.NewGuid();
        var other=Guid.NewGuid();var foreign=Guid.NewGuid();var outsider=Guid.NewGuid();var restricted=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'CENTRAL','Empresa central'),(@Other,'CENTRAL.OUT','Outra empresa');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Matrix,@Company,'M','Matriz central','M'),(@Foreign,@Other,'M','Matriz externa','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Branch,@Company,'F','Filial central','F',@Matrix);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@Admin,'CENTRAL.ADMIN','Administrador central','unused'),(@Restricted,'CENTRAL.LIMITED','Administrador limitado','unused'),(@Outsider,'CENTRAL.OUT','Pessoa externa','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
            (@Admin,@Company,@Matrix,ARRAY['acessos.gerir','organizacao.gerir','estoque.consultar','estoque.receber']),
            (@Restricted,@Company,@Matrix,ARRAY['acessos.gerir','estoque.consultar']),
            (@Outsider,@Other,@Foreign,ARRAY['acessos.gerir','organizacao.gerir']);
            """,new {Company=company,Matrix=matrix,Branch=branch,Admin=admin,Other=other,Foreign=foreign,Outsider=outsider,Restricted=restricted});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var actor=Actor(admin);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var central=new BranchAccessService(source,access,tx);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>access.RequireAsync(actor,company,branch,"estoque.receber",ct));
        Assert.Single(await central.BranchesAsync(actor,company,matrix,ct));
        Assert.DoesNotContain(await central.ListAsync(actor,company,matrix,branch,ct),u=>u.Id==outsider);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.ListAsync(Actor(restricted),company,matrix,branch,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.SaveAsync(actor,company,matrix,matrix,admin,1,[],ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.SaveAsync(actor,company,matrix,foreign,admin,0,[],ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.SaveAsync(actor,company,matrix,branch,outsider,0,[],ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.SaveAsync(actor,company,matrix,branch,admin,0,["estoque.expedir"],ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>central.SaveAsync(actor,company,matrix,branch,admin,0,["organizacao.gerir"],ct));
        await central.SaveAsync(actor,company,matrix,branch,admin,0,["estoque.consultar","estoque.receber"],ct);
        await access.RequireAsync(actor,company,branch,"estoque.receber",ct);
        Assert.Equal(4,(await owner.QuerySingleAsync<string[]>("SELECT permissoes FROM infra.acessos WHERE usuario_id=@Admin AND estabelecimento_id=@Matrix",new {Admin=admin,Matrix=matrix})).Length);
        var row=(await central.ListAsync(actor,company,matrix,branch,ct)).Single(u=>u.Id==admin);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>central.SaveAsync(actor,company,matrix,branch,admin,0,[],ct));
        async Task<bool> Save(){try{await central.SaveAsync(actor,company,matrix,branch,admin,row.Versao,["estoque.consultar"],ct);return true;}catch(CatalogConflictException){return false;}}
        Assert.Single(await Task.WhenAll(Save(),Save()),ok=>ok);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'organizacao.gerir') WHERE usuario_id=@Admin AND estabelecimento_id=@Matrix",new {Admin=admin,Matrix=matrix});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>central.SaveAsync(actor,company,matrix,branch,admin,row.Versao+1,["estoque.receber"],ct));
        var audit=await owner.QuerySingleAsync<string>("SELECT string_agg(dados::text,' ') FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company});
        Assert.Contains(branch.ToString(),audit);Assert.DoesNotContain("Administrador central",audit);
    }
}

using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class OrganizationDocumentChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source,ClaimsPrincipal actor,Guid company,Guid matrix,Guid branch)
    {
        var ct=CancellationToken.None;var org=new OrganizationService(source,new(source),new(source));
        var old=await org.GetAsync(actor,company,matrix,ct);Assert.Null(old.Company.NomeFantasia);Assert.Null(old.Branches.Single(x=>x.Id==matrix).Cnpj);
        var identity=new BranchDocumentInput("11.222.333/0001-81","ISENTO","Rua sintética", "123","Sala 1","Centro","São Paulo","sp","01001-000","compras@example.test","(11) 0000-0000");
        var m=old.Branches.Single(x=>x.Id==matrix);
        await org.SaveCompanyAsync(actor,company,matrix,old.Company.Codigo,"Razão social sintética",old.Company.Versao,ct,new("Fantasia sintética"));
        await org.SaveBranchAsync(actor,company,matrix,m.Id,m.Codigo,m.Nome,true,m.Versao,false,ct,document:identity);
        var changed=await org.GetAsync(actor,company,matrix,ct);var current=changed.Branches.Single(x=>x.Id==matrix);
        Assert.Equal("Fantasia sintética",changed.Company.NomeFantasia);Assert.Equal("11222333000181",current.Cnpj);Assert.Equal("SP",current.Uf);Assert.Equal("01001000",current.Cep);Assert.True(current.DocumentData.Completo);
        Assert.Null(changed.Branches.Single(x=>x.Id==branch).Cnpj);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>org.SaveBranchAsync(actor,company,matrix,m.Id,m.Codigo,m.Nome,true,m.Versao,false,ct,document:identity with{Cidade="Não pode sobrescrever"}));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>org.SaveBranchAsync(actor,company,matrix,m.Id,m.Codigo,m.Nome,true,current.Versao,false,ct,document:identity with{Cnpj="11111111111111"}));
        var b=changed.Branches.Single(x=>x.Id==branch);
        var duplicate=await Assert.ThrowsAsync<PostgresException>(()=>org.SaveBranchAsync(actor,company,matrix,b.Id,b.Codigo,b.Nome,true,b.Versao,false,ct,document:identity));Assert.Equal(PostgresErrorCodes.UniqueViolation,duplicate.SqlState);
        Assert.Null((await org.GetAsync(actor,company,matrix,ct)).Branches.Single(x=>x.Id==branch).Cnpj);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>org.GetAsync(actor,company,branch,ct));
        // Chamadas existentes sem o DTO documental preservam os novos dados.
        await org.SaveBranchAsync(actor,company,matrix,m.Id,m.Codigo,m.Nome,true,current.Versao,false,ct);
        Assert.Equal(current.Cnpj,(await org.GetAsync(actor,company,matrix,ct)).Branches.Single(x=>x.Id==matrix).Cnpj);
        var audit=await owner.QueryAsync<string>("SELECT dados::text FROM infra.auditoria WHERE empresa_id=@Company",new{Company=company});
        Assert.All(audit,json=>{Assert.DoesNotContain("11222333000181",json);Assert.DoesNotContain("compras@example.test",json);});
    }
}

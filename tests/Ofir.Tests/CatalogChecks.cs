using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class CatalogChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var company=Guid.NewGuid();var matrix=Guid.NewGuid();var user=Guid.NewGuid();var otherCompany=Guid.NewGuid();var otherUnit=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'CATALOG','Empresa catálogo'),(@OtherCompany,'OTHER','Outra empresa catálogo');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Matrix,@Company,'M','Matriz catálogo','M');
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'CATALOG.USER','Teste catálogo','not-used');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@User,@Company,@Matrix,ARRAY['cadastros.consultar','cadastros.gerir','organizacao.gerir']);
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@OtherUnit,@OtherCompany,'UN','Unidade de outra empresa');
            """,new {Company=company,OtherCompany=otherCompany,Matrix=matrix,User=user,OtherUnit=otherUnit});
        var actor=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user.ToString()),new Claim("ofir.session_version","1")],"test"));
        var access=new AccessService(source);var transactions=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,transactions);var org=new OrganizationService(source,access,transactions);
        var ct=CancellationToken.None;
        var requestId=Guid.NewGuid();Guid unit;
        using(OperationCorrelation.Begin(requestId))
            unit=await catalog.SaveAsync(actor,company,matrix,CatalogKind.Unidade,new(null,"un","Unidade",null,false,0),ct);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE correlacao_id=@Id",new {Id=requestId}));
        var product=await catalog.SaveAsync(actor,company,matrix,CatalogKind.Produto,new(null,"P1","Produto sem lote",unit,false,0),ct);
        var depot=await catalog.SaveAsync(actor,company,matrix,CatalogKind.Deposito,new(null,"D1","Depósito sem endereço",null,false,0),ct);
        var lots=await catalog.ListAsync(actor,company,matrix,CatalogKind.Lote,ct);
        Assert.Single(lots,l=>l.ParentId==product && l.Padrao);
        var addresses=await catalog.ListAsync(actor,company,matrix,CatalogKind.Endereco,ct);
        Assert.Single(addresses,a=>a.ParentId==depot && a.Padrao);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>catalog.SetActiveAsync(actor,company,matrix,CatalogKind.Lote,lots.Single().Id,1,false,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(actor,company,matrix,CatalogKind.Produto,new(null,"BAD","Outra empresa",otherUnit,false,0),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.ListAsync(actor,otherCompany,matrix,CatalogKind.Unidade,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SaveAsync(actor,otherCompany,matrix,CatalogKind.Unidade,new(null,"FORGED","Empresa indevida",null,false,0),ct));

        // Concessão à nova filial é explícita; acesso à matriz não concede acesso à filial.
        var hiddenBranch=await org.SaveBranchAsync(actor,company,matrix,null,"F1","Filial sem concessão",true,0,false,ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.ListAsync(actor,company,hiddenBranch,CatalogKind.Deposito,ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SaveAsync(actor,company,hiddenBranch,CatalogKind.Deposito,new(null,"FORGED","Filial indevida",null,false,0),ct));
        var branch=await org.SaveBranchAsync(actor,company,matrix,null,"F2","Filial autorizada",true,0,true,ct);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>org.SaveBranchAsync(actor,company,matrix,null,"NOADMIN","Sem delegação administrativa",true,0,false,ct,true));
        var branchDepot=await catalog.SaveAsync(actor,company,branch,CatalogKind.Deposito,new(null,"D2","Depósito filial",null,true,0),ct);
        Assert.DoesNotContain(await catalog.ListAsync(actor,company,matrix,CatalogKind.Deposito,ct),r=>r.Id==branchDepot);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(actor,company,matrix,CatalogKind.Endereco,new(null,"CROSS","Endereço de outra filial",branchDepot,false,0),ct));
        var address=await catalog.SaveAsync(actor,company,branch,CatalogKind.Endereco,new(null,"A1","Prateleira 01",branchDepot,false,0),ct);
        Assert.Contains(await catalog.ListAsync(actor,company,branch,CatalogKind.Endereco,ct),r=>r.Id==address);
        var controlled=await catalog.SaveAsync(actor,company,matrix,CatalogKind.Produto,new(null,"P2","Produto com lote",unit,true,0),ct);
        var lot=await catalog.SaveAsync(actor,company,matrix,CatalogKind.Lote,new(null,"L1","Lote 01",controlled,false,0),ct);
        Assert.Contains(await catalog.ListAsync(actor,company,matrix,CatalogKind.Lote,ct),r=>r.Id==lot && !r.Padrao);
        await catalog.SaveAsync(actor,company,matrix,CatalogKind.Unidade,new(unit,"UN","Unidade editada",null,false,1),ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>catalog.SaveAsync(actor,company,matrix,CatalogKind.Unidade,new(unit,"UN","Edição antiga",null,false,1),ct));
        await catalog.SetActiveAsync(actor,company,matrix,CatalogKind.Unidade,unit,2,false,ct);
        Assert.False((await catalog.ListAsync(actor,company,matrix,CatalogKind.Unidade,ct)).Single().Ativo);
        await catalog.SetActiveAsync(actor,company,matrix,CatalogKind.Unidade,unit,3,true,ct);

        // Constraint de empresa também protege contra um comando SQL incorreto fora do serviço.
        var foreignKey=await Assert.ThrowsAsync<PostgresException>(()=>owner.ExecuteAsync("INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Id,@Company,'FK','Inválido',@OtherUnit)",new {Id=Guid.NewGuid(),Company=company,OtherUnit=otherUnit}));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,foreignKey.SqlState);
        var auditBefore=await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company});
        await Assert.ThrowsAsync<PostgresException>(()=>catalog.SaveAsync(actor,company,matrix,CatalogKind.Unidade,new(null,"UN","Código duplicado",null,false,0),ct));
        var rollbackId=Guid.NewGuid();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>transactions.ExecuteAsync<Guid>(actor,company,matrix,"cadastros.gerir","test.rollback",async(s,token)=>{
            await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Id,@Company,'ROLLBACK','Deve reverter')",new {Id=rollbackId,Company=company},s.Transaction,cancellationToken:token));
            throw new InvalidOperationException("Falha induzida após escrita.");
        },ct));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.unidades WHERE id=@Id",new {Id=rollbackId}));
        Assert.Equal(auditBefore,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company}));
        Assert.True(auditBefore>0);
        await owner.ExecuteAsync("""
            INSERT INTO est.unidades(id,empresa_id,codigo,nome)
            SELECT gen_random_uuid(),@Company,'PAGE-'||lpad(n::text,3,'0'),'Página sintética'
            FROM generate_series(1,52) n
            """,new {Company=company});
        var first=await catalog.SearchAsync(actor,company,matrix,CatalogKind.Unidade,new(Text:"PAGE-"),ct);
        var second=await catalog.SearchAsync(actor,company,matrix,CatalogKind.Unidade,new(Page:2,Text:"PAGE-"),ct);
        Assert.Equal(50,first.Rows.Count);Assert.True(first.HasMore);
        Assert.Equal(2,second.Rows.Count);Assert.False(second.HasMore);
        Assert.Empty(first.Rows.Select(r=>r.Id).Intersect(second.Rows.Select(r=>r.Id)));
        await OrganizationDocumentChecks.VerifyAsync(owner,source,actor,company,matrix,branch);
        var detail=await catalog.SearchAsync(actor,company,matrix,CatalogKind.Unidade,new(Id:second.Rows[0].Id),ct);
        Assert.Equal(second.Rows[0].Id,Assert.Single(detail.Rows).Id);
        Assert.Empty((await catalog.SearchAsync(actor,company,matrix,CatalogKind.Unidade,new(Text:"%' OR true --"),ct)).Rows);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SearchAsync(actor,otherCompany,matrix,CatalogKind.Unidade,new(),ct));
        await using var app=await source.OpenConnectionAsync();
        var immutable=await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync("DELETE FROM infra.auditoria WHERE empresa_id=@Company",new {Company=company}));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,immutable.SqlState);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'cadastros.gerir') WHERE usuario_id=@User AND estabelecimento_id=@Matrix",new {User=user,Matrix=matrix});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SaveAsync(actor,company,matrix,CatalogKind.Unidade,new(null,"DENIED","Somente consulta",null,false,0),ct));
    }
}

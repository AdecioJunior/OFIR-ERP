using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class ProductTypeChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var company=Guid.NewGuid();var branch=Guid.NewGuid();var user=Guid.NewGuid();var reader=Guid.NewGuid();var ct=CancellationToken.None;
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'TIPOS','Empresa sintética de classificação');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz','M');
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'TIPOS.A','Operador sintético','unused'),(@Reader,'TIPOS.R','Consulta sintética','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
            (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar']),
            (@Reader,@Company,@Branch,ARRAY['cadastros.consultar','estoque.consultar']);
            """,new {Company=company,Branch=branch,User=user,Reader=reader});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(user);var r=Actor(reader);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var catalog=new StockCatalogService(source,access,tx);var stock=new StockMovementService(source,access,tx);
        var unit=await catalog.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var depot=await catalog.SaveAsync(a,company,branch,CatalogKind.Deposito,new(null,"D","Depósito",null,false,0),ct);
        var legacy=await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"ANTIGO","Sem classificação",unit,false,0),ct);
        Assert.Null(Assert.Single(await catalog.ListAsync(r,company,branch,CatalogKind.Produto,ct)).TipoProduto);
        Guid product=Guid.Empty;
        foreach(var type in ProductTypes.All) {
            var id=await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,type.Code,type.Name,unit,false,0,Produto:new(type.Code)),ct);
            Assert.Equal(type.Code,Assert.Single(await catalog.ListAsync(r,company,branch,CatalogKind.Produto,ct),p=>p.Id==id).TipoProduto);
            if(type.Code=="MP")product=id;
        }
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"BAD","Inválido",unit,false,0,Produto:new("XX")),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"BAD","Inválido",null,false,0,Produto:new("MP")),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.SaveAsync(r,company,branch,CatalogKind.Produto,new(null,"NO","Sem permissão",unit,false,0,Produto:new("MP")),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>catalog.ListAsync(a,Guid.NewGuid(),branch,CatalogKind.Produto,ct));
        var position=new StockPosition(depot,product,null,null);
        var movement=await stock.MoveAsync(a,company,branch,new(Guid.NewGuid(),StockMovementType.Entrada,position,5,"Entrada sintética para conferência"),ct);
        // Alterar a classificação é cadastral: não alterar unidade/lote, saldo ou movimento.
        await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(product,"MP","Produto reclassificado",unit,false,1,Produto:new("PA")),ct);
        await Assert.ThrowsAsync<CatalogConflictException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(product,"MP","Versão antiga",unit,false,1,Produto:new("MC")),ct));
        await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(product,"MP","Contrato sem metadados",unit,false,2),ct);
        Assert.Equal("PA",Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Produto,ct),p=>p.Id==product).TipoProduto);
        Assert.Equal(5m,Assert.Single((await stock.PositionsAsync(a,company,branch,new(ProdutoId:product),ct)).Rows).Fisico);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM est.movimentos WHERE id=@Movement",new {Movement=movement}));
        await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(legacy,"ANTIGO","Conferido",unit,false,1,Produto:new("MC")),ct);
        Assert.Equal("MC",Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Produto,ct),p=>p.Id==legacy).TipoProduto);
        await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(legacy,"ANTIGO","Revisão pendente",unit,false,2,Produto:new()),ct);
        Assert.Null(Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Produto,ct),p=>p.Id==legacy).TipoProduto);
        var constraint=await Assert.ThrowsAsync<PostgresException>(()=>owner.ExecuteAsync("UPDATE est.produtos SET tipo_produto='XX' WHERE id=@Id",new {Id=legacy}));
        Assert.Equal(PostgresErrorCodes.CheckViolation,constraint.SqlState);
    }
}

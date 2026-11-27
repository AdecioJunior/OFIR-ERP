using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Estoque;
using Ofir.Producao;

namespace Ofir.Tests;

internal static class LookupChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var company=Guid.NewGuid();var branch=Guid.NewGuid();var target=Guid.NewGuid();var user=Guid.NewGuid();var unit=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'LOOKUP','Consulta sintética');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Target,@Company,'F','Filial','F',@Branch);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'LOOKUP.TEST','Consulta sintética','not-used');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES(@User,@Company,@Branch,ARRAY['cadastros.consultar','estoque.consultar','producao.consultar','estoque.expedir']);
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'UN','Unidade');
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id,controla_lote)
                SELECT gen_random_uuid(),@Company,'P'||lpad(n::text,3,'0'),'Material de consulta',@Unit,true FROM generate_series(1,60) n;
            INSERT INTO est.lotes(id,empresa_id,codigo,nome,produto_id)
                SELECT gen_random_uuid(),@Company,'L'||lpad(n::text,3,'0'),'Lote de consulta',p.id FROM generate_series(1,60) n
                CROSS JOIN est.produtos p WHERE p.empresa_id=@Company AND p.codigo='P060';
            INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome,controla_endereco)
                SELECT gen_random_uuid(),@Company,@Branch,'D'||lpad(n::text,3,'0'),'Depósito de consulta',true FROM generate_series(1,60) n;
            INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome,controla_endereco)
                SELECT gen_random_uuid(),@Company,@Target,'DEST'||lpad(n::text,3,'0'),'Depósito destino',false FROM generate_series(1,60) n;
            INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor,fabricante)
                SELECT gen_random_uuid(),@Company,'SUP'||lpad(n::text,3,'0'),'Parceiro de consulta',true,true FROM generate_series(1,60) n;
            INSERT INTO prod.fases(id,empresa_id,codigo,nome)
                SELECT gen_random_uuid(),@Company,'F'||lpad(n::text,3,'0'),'Fase de consulta' FROM generate_series(1,60) n;
            INSERT INTO prod.postos(id,empresa_id,estabelecimento_id,codigo,nome)
                SELECT gen_random_uuid(),@Company,@Branch,'POST'||lpad(n::text,3,'0'),'Posto de consulta' FROM generate_series(1,60) n;
            INSERT INTO prod.posto_fases(empresa_id,posto_id,fase_id)
                SELECT @Company,p.id,f.id FROM prod.postos p CROSS JOIN prod.fases f
                WHERE p.empresa_id=@Company AND f.empresa_id=@Company AND p.codigo='POST060' AND f.codigo='F060';
            INSERT INTO prod.roteiros(id,empresa_id,estabelecimento_id,produto_id,unidade_produto_id,numero,descricao)
                SELECT gen_random_uuid(),@Company,@Branch,p.id,@Unit,1,'Versão de consulta' FROM est.produtos p WHERE p.empresa_id=@Company;
            """,new{Company=company,Branch=branch,Target=target,User=user,Unit=unit});
        var actor=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user.ToString()),new Claim("ofir.session_version","1")],"test"));
        var access=new AccessService(source);var tx=new ApplicationTransaction(source);var stock=new StockMovementService(source,access,tx);
        var production=new ProductionCatalogService(source,access,tx);var partners=new PartnerService(source,access,tx);var transfers=new StockTransferService(source,access,tx);var ct=CancellationToken.None;
        var first=await stock.LookupAsync(actor,company,branch,"product","estoque.consultar",new(),ct);
        var second=await stock.LookupAsync(actor,company,branch,"product","estoque.consultar",new(Page:2),ct);
        Assert.Equal(50,first.Rows.Count);Assert.True(first.HasMore);Assert.Equal(10,second.Rows.Count);Assert.False(second.HasMore);
        Assert.Empty(first.Rows.Select(r=>r.Id).Intersect(second.Rows.Select(r=>r.Id)));
        var last=second.Rows.Last().Id;
        var selected=await stock.OptionsAsync(actor,company,branch,ct,[last]);
        Assert.Contains(selected.Products,p=>p.Id==last);Assert.InRange(selected.Products.Count,1,51);
        Assert.Empty((await stock.LookupAsync(actor,company,branch,"lot","estoque.consultar",new(),ct)).Rows);
        var lots=await stock.LookupAsync(actor,company,branch,"lot","estoque.consultar",new(Parent:last),ct);
        Assert.True(lots.HasMore);Assert.All(lots.Rows,l=>Assert.Equal(last,l.ParentId));
        Assert.Empty((await stock.LookupAsync(actor,company,branch,"product","estoque.consultar",new(Text:"%' OR true --"),ct)).Rows);
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.LookupAsync(actor,Guid.NewGuid(),branch,"product","estoque.consultar",new(),ct));
        var suppliers=await partners.LookupAsync(actor,company,branch,PartnerRole.Fornecedor,"estoque.consultar",new(Page:2),ct);
        var supplier=suppliers.Rows.Last().Id;
        Assert.Contains(await partners.OptionsAsync(actor,company,branch,PartnerRole.Fornecedor,"estoque.consultar",ct,[supplier]),p=>p.Id==supplier);
        Assert.DoesNotContain("documento",JsonSerializer.Serialize(suppliers),StringComparison.OrdinalIgnoreCase);
        var phases=await production.PhasesAsync(actor,company,branch,ct,new(Page:2));Assert.Equal(10,phases.Count);
        Assert.Contains(await production.PhasesAsync(actor,company,branch,ct,new(Selected:[phases.Last().Id])),p=>p.Id==phases.Last().Id);
        var station=await production.LookupAsync(actor,company,branch,"station",new(Parent:phases.Last().Id),ct);
        Assert.Single(station.Rows);Assert.Contains(phases.Last().Id,station.Rows[0].Phases!);
        Assert.Equal(10,(await production.PlansAsync(actor,company,branch,ct,new(Page:2))).Count);
        await owner.ExecuteAsync("UPDATE prod.roteiros SET situacao='L',modelo_consumo=3 WHERE empresa_id=@Company;UPDATE prod.roteiros SET situacao='D' WHERE empresa_id=@Company AND produto_id=(SELECT id FROM est.produtos WHERE empresa_id=@Company AND codigo='P001');UPDATE prod.roteiros SET modelo_consumo=2 WHERE empresa_id=@Company AND produto_id=(SELECT id FROM est.produtos WHERE empresa_id=@Company AND codigo='P002')",new{Company=company});
        var plans=await production.LookupAsync(actor,company,branch,"plan",new(),ct);Assert.Equal(50,plans.Rows.Count);Assert.True(plans.HasMore);
        var nextPlans=await production.LookupAsync(actor,company,branch,"plan",new(Page:2),ct);Assert.Equal(9,nextPlans.Rows.Count);Assert.Empty(plans.Rows.Select(x=>x.Id).Intersect(nextPlans.Rows.Select(x=>x.Id)));
        var matching=await production.LookupAsync(actor,company,branch,"pcp-plan",new(Parent:last),ct);var selectedPlan=Assert.Single(matching.Rows);Assert.Equal(last,selectedPlan.ParentId);
        Assert.Equal(selectedPlan.Id,Assert.Single((await production.LookupAsync(actor,company,branch,"pcp-plan",new(Parent:last,Id:selectedPlan.Id),ct)).Rows).Id);
        Assert.Empty((await production.LookupAsync(actor,company,branch,"pcp-plan",new(Parent:Guid.NewGuid(),Id:selectedPlan.Id),ct)).Rows);
        Assert.Empty((await production.LookupAsync(actor,company,branch,"plan",new(Text:"%' OR true --"),ct)).Rows);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>production.LookupAsync(actor,company,branch,"pcp-plan",new(),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>production.LookupAsync(actor,company,target,"plan",new(),ct));
        var destinations=await transfers.LookupDestinationAsync(actor,company,branch,"target-depot",new(Page:2,Parent:target),ct);
        Assert.Equal(10,destinations.Rows.Count);Assert.All(destinations.Rows,d=>Assert.Equal(target,d.ParentId));
        Assert.Contains((await transfers.DestinationsAsync(actor,company,branch,ct,[destinations.Rows.Last().Id])).Depots,d=>d.Id==destinations.Rows.Last().Id);
        Assert.Empty((await transfers.LookupDestinationAsync(actor,company,branch,"target-depot",new(Parent:branch),ct)).Rows);
    }
}

using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Estoque;
using Ofir.Infrastructure;

namespace Ofir.Tests;

internal static class PartnerChecks
{
    internal static async Task VerifyAsync(NpgsqlConnection owner,NpgsqlDataSource source)
    {
        var ct=CancellationToken.None;var company=Guid.NewGuid();var branch=Guid.NewGuid();var user=Guid.NewGuid();var reader=Guid.NewGuid();
        var foreign=Guid.NewGuid();var foreignPartner=Guid.NewGuid();
        await owner.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'PARTNER','Empresa parceiros'),(@Foreign,'PARTNER.OTHER','Outra empresa parceiros');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Branch,@Company,'M','Matriz parceiros','M');
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'PARTNER.A','Operador sintético','unused'),(@Reader,'PARTNER.R','Consulta sintética','unused');
            INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES
             (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','estoque.consultar','estoque.movimentar','estoque.estornar']),
             (@Reader,@Company,@Branch,ARRAY['cadastros.consultar','estoque.consultar']);
            INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,fornecedor,fabricante) VALUES(@ForeignPartner,@Foreign,'F','Parceiro de outra empresa',true,true);
            """,new {Company=company,Branch=branch,User=user,Reader=reader,Foreign=foreign,ForeignPartner=foreignPartner});
        static ClaimsPrincipal Actor(Guid id)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim("ofir.session_version","1")],"test"));
        var a=Actor(user);var r=Actor(reader);var access=new AccessService(source);var tx=new ApplicationTransaction(source);
        var partners=new PartnerService(source,access,tx);var catalog=new StockCatalogService(source,access,tx);
        var stock=new StockMovementService(source,access,tx);var details=new StockReversalService(source,access,tx);
        var maker=await partners.SaveAsync(a,company,branch,new(null,"FAB","Indústria sintética",null,false,true,0,"J"),ct);
        var first=await partners.SaveAsync(a,company,branch,new(null,"FOR-A","Distribuidor A","Nome de teste",true,false,0,"J"),ct);
        var second=await partners.SaveAsync(a,company,branch,new(null,"FOR-B","Distribuidor B",null,true,true,0,"J"),ct);
        Assert.Equal(3,(await partners.ListAsync(r,company,branch,null,null,1,ct)).Rows.Count);
        Assert.Equal(2,(await partners.ListAsync(r,company,branch,null,"Fornecedor",1,ct)).Rows.Count);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>partners.SaveAsync(a,company,branch,new(null,"BAD","Sem papéis",null,false,false,0,"J"),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>partners.SaveAsync(r,company,branch,new(null,"BAD","Sem permissão",null,true,false,0,"J"),ct));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>partners.ListAsync(a,foreign,branch,null,null,1,ct));
        Assert.DoesNotContain(await partners.OptionsAsync(r,company,branch,PartnerRole.Fabricante,"estoque.consultar",ct),p=>p.Id==foreignPartner);
        var unit=await catalog.SaveAsync(a,company,branch,CatalogKind.Unidade,new(null,"UN","Unidade",null,false,0),ct);
        var product=await catalog.SaveAsync(a,company,branch,CatalogKind.Produto,new(null,"P","Produto controlado",unit,true,0),ct);
        var depot=await catalog.SaveAsync(a,company,branch,CatalogKind.Deposito,new(null,"D","Depósito",null,false,0),ct);
        var meta=new LotMetadata(FabricanteId:maker,LoteFabricante:"FAB-001");
        var lot=await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"LT-01","Lote rastreável",product,false,0,meta),ct);
        async Task<CatalogRow> Lot()=>Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Lote,ct),x=>x.Id==lot);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"WRONG","Papel incorreto",product,false,0,new(FabricanteId:first)),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"FOREIGN","Empresa incorreta",product,false,0,new(FabricanteId:foreignPartner)),ct));
        var pos=new StockPosition(depot,product,lot,null);
        StockMovementInput Entry(decimal q,Guid? supplier,string document)=>new(Guid.NewGuid(),StockMovementType.Entrada,pos,q,"Entrada sintética",new(supplier,document));
        var input=Entry(10,first,"NF-001");var same=await Task.WhenAll(stock.MoveAsync(a,company,branch,input,ct),stock.MoveAsync(a,company,branch,input,ct));
        Assert.Equal(same[0],same[1]);var initial=same[0];
        var other=await stock.MoveAsync(a,company,branch,Entry(5,second,"NF-002"),ct);
        Assert.Equal(first,(await details.DetailsAsync(a,company,branch,initial,1,ct))!.Origin!.FornecedorId);
        Assert.Equal(second,(await details.DetailsAsync(a,company,branch,other,1,ct))!.Origin!.FornecedorId);
        Assert.Equal("NF-001",(await details.DetailsAsync(a,company,branch,initial,1,ct))!.Origin!.Documento);
        Assert.Equal(maker,(await Lot()).Lote!.FabricanteId);
        Assert.Single((await stock.MovementsAsync(a,company,branch,new(FornecedorId:first),ct)).Rows);
        Assert.Equal(15m,Assert.Single((await stock.MovementsAsync(a,company,branch,new(FornecedorId:second),ct)).Rows).SaldoFisico); // Inclui a entrada anterior do outro fornecedor.
        Assert.Equal(15m,Assert.Single((await stock.PositionsAsync(a,company,branch,new(FornecedorId:first),ct)).Rows).Fisico); // Fornecedor não rateia saldo atual.
        await Assert.ThrowsAsync<IdempotencyConflictException>(()=>stock.MoveAsync(a,company,branch,input with {Origem=new(second,"NF-001")},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(a,company,branch,Entry(1,maker,"BAD"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(a,company,branch,Entry(1,foreignPartner,"BAD"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(a,company,branch,input with {OperationId=Guid.NewGuid(),Type=StockMovementType.Saida},ct));
        var row=await Lot();await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(lot,row.Codigo,row.Nome,product,false,row.Versao,meta with {FabricanteId=second}),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>partners.SaveAsync(a,company,branch,new(first,"FOR-A","Distribuidor A",null,false,true,1,"J"),ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>partners.SaveAsync(a,company,branch,new(maker,"FAB","Indústria sintética",null,true,false,1,"J"),ct));
        await partners.SetActiveAsync(a,company,branch,maker,1,false,ct);
        row=await Lot();await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(lot,row.Codigo,row.Nome,product,false,row.Versao,meta with {Observacoes="Conferência adicional"}),ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(null,"INACTIVE","Fabricante inativo",product,false,0,meta),ct));
        await partners.SetActiveAsync(a,company,branch,first,1,false,ct);
        Assert.Equal(initial,await stock.MoveAsync(a,company,branch,input,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>stock.MoveAsync(a,company,branch,Entry(1,first,"NEW"),ct));
        Assert.Contains("Distribuidor A",(await details.DetailsAsync(r,company,branch,initial,1,ct))!.Origin!.Fornecedor!);
        var reverse=await details.ReverseAsync(a,company,branch,new(Guid.NewGuid(),initial,2,"Estorno sintético"),ct);
        Assert.Null((await details.DetailsAsync(a,company,branch,reverse,1,ct))!.Origin);Assert.NotNull((await details.DetailsAsync(a,company,branch,initial,1,ct))!.Origin);
        // Texto legado não gera associação por nome; vinculação posterior é explícita.
        var legacy=Guid.NewGuid();await owner.ExecuteAsync("INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,fabricante) VALUES(@Id,@Company,@Product,'LEGACY','Lote anterior','Texto anterior')",new {Id=legacy,Company=company,Product=product});
        var old=Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Lote,ct),x=>x.Id==legacy);
        Assert.Null(old.Lote!.FabricanteId);Assert.Equal("Texto anterior",old.FabricanteLegado);
        await catalog.SaveAsync(a,company,branch,CatalogKind.Lote,new(legacy,old.Codigo,old.Nome,product,false,old.Versao,new(FabricanteId:second)),ct);
        old=Assert.Single(await catalog.ListAsync(a,company,branch,CatalogKind.Lote,ct),x=>x.Id==legacy);
        Assert.Equal(second,old.Lote!.FabricanteId);Assert.Equal("Texto anterior",old.FabricanteLegado);
        // Falha após saldo/movimento também reverte origem e chave, com a mesma operação recuperável.
        await owner.ExecuteAsync("""
            CREATE FUNCTION est.test_origin_fail() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.documento_referencia='PART.FAIL' THEN RAISE EXCEPTION 'Induced failure' USING ERRCODE='23514';END IF;RETURN NEW;END;$$;
            CREATE TRIGGER test_origin_fail BEFORE INSERT ON est.entrada_origens FOR EACH ROW EXECUTE FUNCTION est.test_origin_fail();
            """);
        var failure=Entry(1,second,"PART.FAIL");var before=Assert.Single((await stock.PositionsAsync(a,company,branch,new(),ct)).Rows).Fisico;
        await Assert.ThrowsAsync<PostgresException>(()=>stock.MoveAsync(a,company,branch,failure,ct));
        Assert.Equal(before,Assert.Single((await stock.PositionsAsync(a,company,branch,new(),ct)).Rows).Fisico);
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.operacoes_idempotentes WHERE operacao_id=@Key",new {Key=failure.OperationId}));
        await owner.ExecuteAsync("DROP TRIGGER test_origin_fail ON est.entrada_origens;DROP FUNCTION est.test_origin_fail()");
        await stock.MoveAsync(a,company,branch,failure,ct);
        await partners.SetActiveAsync(a,company,branch,first,2,true,ct);
        await using(var gate=await owner.BeginTransactionAsync(ct)) {
            await owner.ExecuteAsync("SELECT 1 FROM infra.parceiros WHERE id=@Id FOR UPDATE",new {Id=first},gate);
            var deactivate=partners.SetActiveAsync(a,company,branch,first,3,false,ct);await StockMovementChecks.WaitForBlockedAsync(owner,gate,1);
            var receipt=stock.MoveAsync(a,company,branch,Entry(1,first,"RACE"),ct);await StockMovementChecks.WaitForBlockedAsync(owner,gate,2);
            await gate.CommitAsync(ct);await deactivate;await Assert.ThrowsAsync<CatalogValidationException>(()=>receipt);
        }
        await VerifyPeopleAsync(owner,source,a,r,company,branch,pos,ct);
        await owner.ExecuteAsync("UPDATE infra.acessos SET permissoes=array_remove(permissoes,'estoque.movimentar') WHERE usuario_id=@User",new {User=user});
        await Assert.ThrowsAsync<AccessDeniedException>(()=>stock.MoveAsync(a,company,branch,input,ct));
        await using var app=await source.OpenConnectionAsync(ct);
        foreach(var sql in new[]{"DELETE FROM infra.parceiros","UPDATE est.entrada_origens SET documento_referencia='alterada'","DELETE FROM est.entrada_origens"})
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>app.ExecuteAsync(sql))).SqlState);
    }

    private static async Task VerifyPeopleAsync(NpgsqlConnection owner,NpgsqlDataSource source,ClaimsPrincipal actor,ClaimsPrincipal reader,Guid company,Guid branch,StockPosition position,CancellationToken ct)
    {
        var access=new AccessService(source);var tx=new ApplicationTransaction(source);var service=new PartnerService(source,access,tx);
        var input=new PartnerInput(null,"PESSOA","Pessoa sintética",null,true,true,0,"F","123.456.789-09");
        var person=await service.SaveAsync(actor,company,branch,input,ct);
        var saved=await service.GetAsync(actor,company,branch,person,ct);
        Assert.Equal("F",saved!.TipoPessoa);Assert.Equal("12345678909",saved.Documento);
        Assert.Null(Assert.Single((await service.ListAsync(reader,company,branch,"PESSOA",null,1,ct)).Rows).Documento);
        Assert.All(await service.OptionsAsync(reader,company,branch,PartnerRole.Fornecedor,"estoque.consultar",ct),p=>Assert.Null(p.Documento));
        await Assert.ThrowsAsync<AccessDeniedException>(()=>service.GetAsync(reader,company,branch,person,ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>service.SaveAsync(actor,company,branch,input with {Codigo="SEM-TIPO",TipoPessoa=null},ct));
        await Assert.ThrowsAsync<CatalogValidationException>(()=>service.SaveAsync(actor,company,branch,input with {Codigo="FANTASIA",NomeFantasia="Não aplicável"},ct));
        await service.SetActiveAsync(actor,company,branch,person,1,false,ct);
        await Assert.ThrowsAsync<CatalogValidationException>(()=>service.SaveAsync(actor,company,branch,input with {Codigo="DUPLICADO"},ct));
        await service.SetActiveAsync(actor,company,branch,person,2,true,ct);
        var move=new StockMovementInput(Guid.NewGuid(),StockMovementType.Entrada,position,1,"Entrada PF sintética",new(person,"PF-01"));
        var movement=await new StockMovementService(source,access,tx).MoveAsync(actor,company,branch,move,ct);
        await service.SaveAsync(actor,company,branch,input with {Id=person,Nome="Nome corrigido",Versao=3},ct);
        Assert.Equal(person,(await new StockReversalService(source,access,tx).DetailsAsync(actor,company,branch,movement,1,ct))!.Origin!.FornecedorId);
        // Race entre códigos distintos e o mesmo documento: o índice precisa decidir a unicidade.
        var alpha=input with {Codigo="ALFA-A",TipoPessoa="J",Documento="12.abc.345/01de-35"};
        async Task<bool> TrySave(PartnerInput value) {try{await service.SaveAsync(actor,company,branch,value,ct);return true;}catch(CatalogValidationException){return false;}}
        var raced=await Task.WhenAll(TrySave(alpha),TrySave(alpha with {Codigo="ALFA-B"}));Assert.Single(raced,x=>x);
        Assert.Equal(1,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.parceiros WHERE empresa_id=@Company AND documento='12ABC34501DE35'",new {Company=company}));
        Assert.Equal(0,await owner.QuerySingleAsync<int>("SELECT count(*)::int FROM infra.auditoria WHERE empresa_id=@Company AND (dados::text LIKE '%12345678909%' OR dados::text LIKE '%12ABC34501DE35%')",new {Company=company}));
        var legacy=Guid.NewGuid();await owner.ExecuteAsync("INSERT INTO infra.parceiros(id,empresa_id,codigo,nome) VALUES(@Id,@Company,'LEGADO-PF','Registro sem classificação')",new {Id=legacy,Company=company});
        Assert.Null((await service.GetAsync(actor,company,branch,legacy,ct))!.TipoPessoa);
        await service.SaveAsync(actor,company,branch,new(legacy,"LEGADO-PF","Registro conferido",null,true,false,1,"J"),ct);
        Assert.Equal(legacy,(await service.GetAsync(actor,company,branch,legacy,ct))!.Id);
    }
}

using DbUp;
using Dapper;
using Npgsql;
using Ofir.Migrations;

namespace Ofir.Tests;

internal static class TransferMigrationChecks
{
    internal static async Task VerifyAsync(string connection)
    {
        var upgrade=DeployChanges.To.PostgresqlDatabase(connection)
            .WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly,name=>int.Parse(name.Split('.')[^2].Split('_')[0],System.Globalization.CultureInfo.InvariantCulture)<=12)
            .WithTransaction().Build().PerformUpgrade();
        Assert.True(upgrade.Successful,upgrade.Error?.Message);
        await using var c=new NpgsqlConnection(connection);await c.OpenAsync();
        var company=Guid.NewGuid();var origin=Guid.NewGuid();var destination=Guid.NewGuid();var from=Guid.NewGuid();var to=Guid.NewGuid();
        var fromAddress=Guid.NewGuid();var toAddress=Guid.NewGuid();var unit=Guid.NewGuid();var product=Guid.NewGuid();var lot=Guid.NewGuid();
        var user=Guid.NewGuid();var transfer=Guid.NewGuid();var damage=Guid.NewGuid();var returned=Guid.NewGuid();var released=Guid.NewGuid();var refusal=Guid.NewGuid();
        await c.ExecuteAsync("""
            INSERT INTO infra.empresas(id,codigo,nome) VALUES(@Company,'MIG13','Migração sintética');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo) VALUES(@Origin,@Company,'M','Origem','M');
            INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id) VALUES(@Destination,@Company,'F','Destino','F',@Origin);
            INSERT INTO infra.usuarios(id,login,nome,senha_hash) VALUES(@User,'MIG13','Migração','unused');
            INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Unit,@Company,'UN','Unidade');
            INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id) VALUES(@Product,@Company,'P','Produto',@Unit);
            INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome) VALUES(@Lot,@Company,@Product,'L','Lote');
            INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome) VALUES(@From,@Company,@Origin,'D','Origem'),(@To,@Company,@Destination,'D','Destino');
            INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome) VALUES(@FromAddress,@Company,@From,'A','Origem'),(@ToAddress,@Company,@To,'A','Destino');
            INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual,saldo_bloqueado)
            VALUES(@Company,@Destination,@To,@Product,@Lot,@ToAddress,3,2),(@Company,@Origin,@From,@Product,@Lot,@FromAddress,1,1);
            INSERT INTO est.transferencias(id,empresa_id,origem_id,destino_id,deposito_origem_id,endereco_origem_id,deposito_destino_id,endereco_destino_id,produto_id,lote_id,unidade_id,referencia,quantidade,avariada,recusada,retorno_recusa,retornada,liberada)
            VALUES(@Transfer,@Company,@Origin,@Destination,@From,@FromAddress,@To,@ToAddress,@Product,@Lot,@Unit,'ANTERIOR-013',5,3,2,1,1,1);
            INSERT INTO est.transferencia_ocorrencias(id,empresa_id,transferencia_id,tipo,quantidade,resolvida,localizacao,custodia) VALUES
            (@Damage,@Company,@Transfer,'B',3,1,'Destino antigo','DESTINO'),(@Returned,@Company,@Transfer,'R',1,0,'Origem antiga','ORIGEM'),(@Refusal,@Company,@Transfer,'X',2,1,'Transportador','TRANSPORTADOR');
            INSERT INTO est.movimentos(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,tipo,quantidade,unidade_id,motivo,operacao_id,usuario_id,transferencia_id)
            VALUES(@Damage,@Company,@Destination,@To,@Product,@Lot,@ToAddress,'E',3,@Unit,'Anterior',@Damage,@User,@Transfer);
            INSERT INTO est.transferencia_eventos(id,empresa_id,transferencia_id,estabelecimento_id,ocorrencia_id,tipo,quantidade,motivo,localizacao,custodia,usuario_id,operacao_id) VALUES
            (@Damage,@Company,@Transfer,@Destination,@Damage,'Avariar',3,'Anterior','Destino antigo','DESTINO',@User,@Damage),
            (@Released,@Company,@Transfer,@Destination,@Damage,'LiberarAvaria',1,'Anterior','Destino antigo','DESTINO',@User,@Released),
            (@Returned,@Company,@Transfer,@Origin,@Returned,'ReceberRetorno',1,'Anterior','Origem antiga','ORIGEM',@User,@Returned),
            (@Refusal,@Company,@Transfer,@Destination,@Refusal,'Recusar',2,'Anterior','Transportador','TRANSPORTADOR',@User,@Refusal);
            """,new {Company=company,Origin=origin,Destination=destination,From=from,To=to,FromAddress=fromAddress,ToAddress=toAddress,Unit=unit,Product=product,Lot=lot,User=user,Transfer=transfer,Damage=damage,Returned=returned,Released=released,Refusal=refusal});
        Assert.Equal(0,MigrationRunner.Upgrade(connection));
        Assert.Equal(toAddress,await c.QuerySingleAsync<Guid>("SELECT endereco_destino_id FROM est.transferencias WHERE id=@Transfer",new {Transfer=transfer}));
        Assert.Equal(3,await c.QuerySingleAsync<int>("SELECT count(*)::int FROM est.transferencia_eventos WHERE transferencia_id=@Transfer AND deposito_id IS NOT NULL",new {Transfer=transfer}));
        Assert.Equal(fromAddress,await c.QuerySingleAsync<Guid>("SELECT endereco_id FROM est.transferencia_ocorrencias WHERE id=@Id",new {Id=returned}));
        Assert.Equal(toAddress,await c.QuerySingleAsync<Guid>("SELECT endereco_id FROM est.transferencia_eventos WHERE id=@Id",new {Id=released}));
        Assert.Null(await c.QuerySingleAsync<Guid?>("SELECT deposito_id FROM est.transferencia_ocorrencias WHERE id=@Id",new {Id=refusal}));
        Assert.Equal(4m,await c.QuerySingleAsync<decimal>("SELECT sum(saldo_atual) FROM est.saldos_estoque WHERE empresa_id=@Company",new {Company=company}));
    }
}

using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public sealed record LotQualityInput(Guid OperationId,Guid LotId,long Version,string Status,string Reason);
public sealed record LotQualityEvent(Guid Id,string Anterior,string Nova,string Motivo,long Versao,DateTime InstanteUtc);
public static class LotQuality
{
    public static string Label(string state)=>state switch {"L"=>"Liberado","Q"=>"Em quarentena","B"=>"Bloqueado","R"=>"Reprovado",_=>"Situação desconhecida"};
}

public sealed class StockLotQualityService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private sealed record State(string Qualidade,long Versao,bool Padrao);
    public Task<Guid> ChangeAsync(ClaimsPrincipal actor,Guid company,Guid branch,LotQualityInput input,CancellationToken ct)
    {
        if(input.Status is not ("L" or "Q" or "B" or "R") || input.Version<1) throw new CatalogValidationException("Informe a nova situação da qualidade e a versão do lote.");
        var reason=StockLedger.Reason(input.Reason);
        var hash=StockLedger.Hash(new {Version=1,Company=company,Branch=branch,input.LotId,ExpectedVersion=input.Version,input.Status,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.qualidade","estoque.lote.qualidade",input.OperationId,hash,
            async(s,token)=> {
                // Não bloquear antes da chave: um replay deve poder recuperar mesmo após outra transição.
                if(!await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM est.lotes WHERE empresa_id=@Company AND id=@Id AND NOT padrao)",new {Company=company,Id=input.LotId},s.Transaction,cancellationToken:token)))
                    throw new AccessDeniedException();
            },async(s,id,token)=> {
                var args=new {Company=company,Branch=branch,Id=input.LotId};
                // FOR UPDATE conflita com o FOR SHARE dos movimentos/reservas/transferências.
                var state=await s.Connection.QuerySingleAsync<State>(new CommandDefinition("SELECT situacao_qualidade::text AS Qualidade,versao,padrao FROM est.lotes WHERE empresa_id=@Company AND id=@Id FOR UPDATE",args,s.Transaction,cancellationToken:token));
                if(state.Versao!=input.Version) throw new CatalogConflictException();
                if(state.Qualidade==input.Status) throw new CatalogValidationException("O lote já está nesta situação. Escolha uma situação diferente ou volte à consulta.");
                await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.lotes SET situacao_qualidade=@Status,versao=versao+1 WHERE empresa_id=@Company AND id=@Lot",new {Company=company,Lot=input.LotId,input.Status},s.Transaction,cancellationToken:token));
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.lote_qualidade_eventos(id,empresa_id,lote_id,estabelecimento_id,usuario_id,anterior,nova,motivo,versao_lote,operacao_id)
                    VALUES(@Id,@Company,@Lot,@Branch,@Actor,@Previous,@Status,@Reason,@Version,@Key)
                    """,new {Id=id,Company=company,Lot=input.LotId,Branch=branch,Actor=AccessService.ActorId(actor),Previous=state.Qualidade,input.Status,Reason=reason,Version=state.Versao+1,Key=input.OperationId},s.Transaction,cancellationToken:token));
            },ct);
    }

    public async Task<StockPage<LotQualityEvent>> HistoryAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid lot,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"cadastros.consultar",ct);
        if(page is <1 or >100000) throw new CatalogValidationException("Página inválida.");
        await using var c=await source.OpenConnectionAsync(ct);
        if(!await c.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM est.lotes WHERE empresa_id=@Company AND id=@Id)",new {Company=company,Id=lot},cancellationToken:ct))) throw new AccessDeniedException();
        var rows=(await c.QueryAsync<LotQualityEvent>(new CommandDefinition("""
            SELECT id,anterior::text AS Anterior,nova::text AS Nova,motivo,versao_lote AS Versao,instante_utc AS InstanteUtc
            FROM est.lote_qualidade_eventos WHERE empresa_id=@Company AND lote_id=@Id ORDER BY instante_utc DESC,id DESC OFFSET @Offset LIMIT 51
            """,new {Company=company,Id=lot,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
}

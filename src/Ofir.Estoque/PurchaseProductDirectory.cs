using Dapper;
using Ofir.Infrastructure;
namespace Ofir.Estoque;
public static class PurchaseProductDirectory
{
    public static async Task<Guid> RequireActiveUnitAsync(DbSession s,Guid company,Guid product,CancellationToken ct)=>
        await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT p.unidade_id FROM est.produtos p JOIN est.unidades u ON u.empresa_id=p.empresa_id AND u.id=p.unidade_id WHERE p.empresa_id=@Company AND p.id=@Product AND p.ativo AND u.ativo FOR SHARE OF p,u",new{Company=company,Product=product},s.Transaction,cancellationToken:ct))??throw new CatalogValidationException("Material e unidade base precisam estar ativos nesta empresa.");
}

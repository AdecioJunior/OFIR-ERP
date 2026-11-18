using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

internal static class StockLedger
{
    internal static string Hash(object canonical) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonical))));
    internal static string Quantity(decimal quantity)
    {
        if(quantity<=0 || quantity>StockMovementService.MaxQuantity || decimal.Round(quantity,6)!=quantity)
            throw new CatalogValidationException("Informe quantidade positiva com até seis casas decimais, dentro do limite permitido.");
        return quantity.ToString("0.######",CultureInfo.InvariantCulture);
    }
    internal static string Reason(string value)
    {
        var text=value?.Trim()??"";
        if(text.Length is <1 or >300) throw new CatalogValidationException("Informe um motivo operacional de até 300 caracteres.");
        return text;
    }
    internal static Task<int> MovementAsync(DbSession s,Guid id,Guid company,Guid branch,StockPositionInfo p,string type,
        decimal quantity,string reason,Guid actor,Guid key,Guid? reservation,Guid? origin,CancellationToken ct,Guid? transfer=null,Guid? production=null)=>s.Connection.ExecuteAsync(new CommandDefinition("""
        INSERT INTO est.movimentos(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,tipo,
            quantidade,unidade_id,motivo,operacao_id,usuario_id,reserva_id,movimento_origem_id,transferencia_id,producao_id)
        VALUES(@Id,@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Type,@Quantity,@UnidadeId,@Reason,@Key,@Actor,@Reservation,@Origin,@Transfer,@Production)
        """,new { Id=id,Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,p.UnidadeId,
            Type=type,Quantity=quantity,Reason=reason,Actor=actor,Key=key,Reservation=reservation,Origin=origin,Transfer=transfer,Production=production },s.Transaction,cancellationToken:ct));

    internal static Task<int> EventAsync(DbSession s,Guid id,Guid company,Guid branch,StockPositionInfo p,Guid reservation,
        string type,decimal quantity,string reason,Guid actor,Guid key,CancellationToken ct)=>s.Connection.ExecuteAsync(new CommandDefinition("""
        INSERT INTO est.reserva_eventos(id,empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,
            reserva_id,tipo,quantidade,motivo,usuario_id,operacao_id)
        VALUES(@Id,@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Reservation,@Type,@Quantity,@Reason,@Actor,@Key)
        """,new { Id=id,Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,
            Reservation=reservation,Type=type,Quantity=quantity,Reason=reason,Actor=actor,Key=key },s.Transaction,cancellationToken:ct));
}

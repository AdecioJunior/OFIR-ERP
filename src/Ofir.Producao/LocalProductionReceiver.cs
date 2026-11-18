using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;

namespace Ofir.Producao;

public interface IProductionEventReceiver
{
    Task ReceiveAsync(OutboxClaim message,CancellationToken ct);
}
public sealed class ProductionDeliveryException(string code):Exception
{
    public string Code{get;}=code;
}

// Consumidor de teste durável. Não chama sistemas externos nem altera estoque/produção.
public sealed class LocalProductionReceiver(NpgsqlDataSource source):IProductionEventReceiver
{
    private static readonly HashSet<string> Types=["OrdemLiberada","FaseSemSaldoConcluida","FaseIniciada","MateriaisEmpenhados","EmpenhosLiberados",
        "ProducaoConfirmada","FaseApontada","ApontamentoEstornado","QualidadeAprovada","OrdemEncerrada","OrdemCancelada"];
    public async Task ReceiveAsync(OutboxClaim message,CancellationToken ct)
    {
        if(!Types.Contains(message.Tipo))throw new ProductionDeliveryException("EVENT_TYPE_UNSUPPORTED");
        try
        {
            if(message.Dados.Length>16384)throw new ProductionDeliveryException("EVENT_SCHEMA_INVALID");
            using var json=JsonDocument.Parse(message.Dados);
            if(json.RootElement.GetProperty("Version").GetInt32()!=1 || json.RootElement.GetProperty("OrderId").GetGuid()!=message.OrdemId ||
                json.RootElement.GetProperty("EventId").GetGuid()==Guid.Empty)throw new ProductionDeliveryException("EVENT_SCHEMA_INVALID");
        }
        catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {throw new ProductionDeliveryException("EVENT_SCHEMA_INVALID");}
        var hash=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(message.Tipo+"\n"+message.Dados)));
        await using var c=await source.OpenConnectionAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        var args=new{message.EmpresaId,message.EstabelecimentoId,message.Id,Destination=ProductionOutboxService.Destination,Hash=hash};
        var inserted=await c.ExecuteAsync(new CommandDefinition("""
            INSERT INTO prod.integracao_recebimentos(empresa_id,estabelecimento_id,evento_id,destino,hash_evento)
            VALUES(@EmpresaId,@EstabelecimentoId,@Id,@Destination,@Hash) ON CONFLICT DO NOTHING
            """,args,tx,cancellationToken:ct));
        if(inserted==0)
        {
            var changed=await c.ExecuteAsync(new CommandDefinition("""
                UPDATE prod.integracao_recebimentos SET duplicatas=duplicatas+1
                WHERE empresa_id=@EmpresaId AND estabelecimento_id=@EstabelecimentoId AND evento_id=@Id AND destino=@Destination AND hash_evento=@Hash
                """,args,tx,cancellationToken:ct));
            if(changed!=1)throw new ProductionDeliveryException("EVENT_CONTENT_CHANGED");
        }
        await tx.CommitAsync(ct);
    }
}

using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

// O data source é compartilhado; cada operação abre e descarta sua conexão.
public sealed class DatabaseProbe(NpgsqlDataSource dataSource)
{
    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var result = await connection.QuerySingleAsync<int>(
            new CommandDefinition("SELECT 1", commandTimeout: 5, cancellationToken: cancellationToken));
        return result == 1;
    }
}

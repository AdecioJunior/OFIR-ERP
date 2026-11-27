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
            new CommandDefinition("""
                SELECT CASE WHEN EXISTS(SELECT 1 FROM public.schemaversions WHERE scriptname='Ofir.Migrations.Scripts.028_identificacao_emitente.sql')
                    AND NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname=current_user AND (rolsuper OR rolcreatedb OR rolcreaterole OR rolbypassrls))
                    AND NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname IN('infra','prod','est','qual','compras','fin','public') AND has_schema_privilege(current_user,oid,'CREATE'))
                    AND NOT has_table_privilege(current_user,'infra.auditoria','UPDATE')
                THEN 1 ELSE 0 END
                """, commandTimeout: 5, cancellationToken: cancellationToken));
        return result==1;
    }
}

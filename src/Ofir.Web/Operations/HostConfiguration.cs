using Npgsql;

namespace Ofir.Web.Operations;

public static class HostConfiguration
{
    public static NpgsqlDataSource CreateDataSource(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Ofir");
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("OFIR_CONFIG_INVALID: configure ConnectionStrings__Ofir antes de iniciar o host.");

        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(raw);
        }
        catch (ArgumentException)
        {
            // Não incluir valores recebidos nem exceção interna: podem conter credenciais.
            throw new InvalidOperationException("OFIR_CONFIG_INVALID: ConnectionStrings__Ofir contém formato ou opções inválidas.");
        }

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Database) ||
            string.IsNullOrWhiteSpace(settings.Username) || settings.Port is < 1 or > 65535 ||
            settings.Timeout <= 0 || settings.CommandTimeout <= 0 || settings.IncludeErrorDetail || settings.LogParameters)
            throw new InvalidOperationException("OFIR_CONFIG_INVALID: informe host, banco, usuário e timeouts finitos; detalhes sensíveis de SQL devem permanecer desativados.");

        try { return new NpgsqlDataSourceBuilder(settings.ConnectionString){Name="Ofir"}.Build(); }
        catch (ArgumentException) { throw new InvalidOperationException("OFIR_CONFIG_INVALID: configuração de conexão inválida."); }
    }
}

using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Ofir.Migrations;

public static class LocalBootstrap
{
    public static async Task RunAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (builder.Host != "127.0.0.1" || builder.Port != 55432 || builder.Database != "ofir_dev" || builder.Username != "ofir_migrator")
            throw new InvalidOperationException("Bootstrap restrito ao banco local OFIR de desenvolvimento.");
        var password = Environment.GetEnvironmentVariable("OFIR_INITIAL_PASSWORD");
        if (password is null || password.Length < 16) throw new InvalidOperationException("Senha inicial local não configurada.");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("""
            INSERT INTO infra.empresas (id,codigo,nome) VALUES (@Company,'LOCAL','Empresa local — configurar') ON CONFLICT (id) DO NOTHING;
            INSERT INTO infra.estabelecimentos (id,empresa_id,codigo,nome,tipo)
                VALUES (@Branch,@Company,'MATRIZ','Matriz local — configurar','M') ON CONFLICT (id) DO NOTHING;
            INSERT INTO infra.usuarios (id,login,nome,senha_hash)
                VALUES (@User,'OFIR.ADMIN','Administrador local',@Hash) ON CONFLICT (id) DO NOTHING;
            INSERT INTO infra.acessos (usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','organizacao.gerir']) ON CONFLICT DO NOTHING;
            """, new {
                Company = Guid.Parse("11111111-1111-4111-8111-111111111111"),
                Branch = Guid.Parse("22222222-2222-4222-8222-222222222222"),
                User = Guid.Parse("33333333-3333-4333-8333-333333333333"),
                Hash = new PasswordHasher<string>().HashPassword("OFIR.ADMIN", password)
            }, transaction);
        await transaction.CommitAsync();
        Console.WriteLine("Acesso administrativo local preparado. Nenhuma filial real foi cadastrada automaticamente.");
    }
}

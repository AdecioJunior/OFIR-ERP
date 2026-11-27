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
        if(await connection.QuerySingleAsync<bool>("SELECT EXISTS(SELECT 1 FROM infra.empresas WHERE id<>@Company)",new {Company=Guid.Parse("11111111-1111-4111-8111-111111111111")},transaction))
            throw new InvalidOperationException("Esta instalação deve conter somente a empresa provisionada. Confira o banco configurado antes de preparar o acesso.");
        await connection.ExecuteAsync("""
            INSERT INTO infra.empresas (id,codigo,nome) VALUES (@Company,'MATRIZ','Matriz') ON CONFLICT (id) DO NOTHING;
            INSERT INTO infra.estabelecimentos (id,empresa_id,codigo,nome,tipo)
                VALUES (@Branch,@Company,'MATRIZ','Matriz','M') ON CONFLICT (id) DO NOTHING;
            UPDATE infra.empresas SET codigo='MATRIZ',nome='Matriz',versao=versao+1
                WHERE id=@Company AND codigo='LOCAL' AND nome='Empresa local — configurar';
            UPDATE infra.estabelecimentos SET nome='Matriz',versao=versao+1
                WHERE id=@Branch AND codigo='MATRIZ' AND nome='Matriz local — configurar';
            INSERT INTO infra.usuarios (id,login,nome,senha_hash)
                VALUES (@User,'OFIR.ADMIN','Administrador local',@Hash) ON CONFLICT (id) DO NOTHING;
            UPDATE infra.acessos SET permissoes=array_append(permissoes,'integracoes.gerir'),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch AND NOT 'integracoes.gerir'=ANY(permissoes);
            UPDATE infra.acessos SET permissoes=array_append(permissoes,'privacidade.gerir'),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT 'privacidade.gerir'=ANY(permissoes);
            INSERT INTO infra.acessos (usuario_id,empresa_id,estabelecimento_id,permissoes)
                VALUES (@User,@Company,@Branch,ARRAY['cadastros.consultar','cadastros.gerir','organizacao.gerir','acessos.gerir','privacidade.gerir','integracoes.gerir']) ON CONFLICT DO NOTHING;
            UPDATE infra.acessos SET permissoes=array_append(permissoes,'acessos.gerir'),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT 'acessos.gerir'=ANY(permissoes);
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['estoque.consultar','estoque.movimentar'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT ARRAY['estoque.consultar','estoque.movimentar'] <@ permissoes;
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['estoque.reservar','estoque.estornar'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT ARRAY['estoque.reservar','estoque.estornar'] <@ permissoes;
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['estoque.expedir','estoque.receber','estoque.destinar'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT ARRAY['estoque.expedir','estoque.receber','estoque.destinar'] <@ permissoes;
            UPDATE infra.acessos SET permissoes=array_append(permissoes,'estoque.qualidade'),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                    AND NOT 'estoque.qualidade'=ANY(permissoes);
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['compras.consultar','compras.gerir','compras.receber','compras.aprovar'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                AND NOT ARRAY['compras.consultar','compras.gerir','compras.receber','compras.aprovar'] <@ permissoes;
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                AND NOT ARRAY['compras.requisicoes.consultar','compras.requisicoes.gerir'] <@ permissoes;
            UPDATE infra.acessos SET permissoes=ARRAY(SELECT DISTINCT unnest(permissoes||ARRAY['producao.consultar','producao.gerir','producao.apontar','producao.estornar'])),versao=versao+1
                WHERE usuario_id=@User AND empresa_id=@Company AND estabelecimento_id=@Branch
                AND NOT ARRAY['producao.consultar','producao.gerir','producao.apontar','producao.estornar'] <@ permissoes;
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

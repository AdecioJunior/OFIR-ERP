using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public enum CatalogKind { Unidade, Produto, Deposito, Endereco, Lote }
public sealed record CatalogRow(Guid Id, string Codigo, string Nome, bool Ativo, long Versao, Guid? ParentId, bool Controlado, bool Padrao);
public sealed record CatalogInput(Guid? Id, string Codigo, string Nome, Guid? ParentId, bool Controlado, long Versao);

public sealed class StockCatalogService(NpgsqlDataSource source, AccessService access, ApplicationTransaction transactions)
{
    // Identificadores SQL só vêm desta lista fixa; valores são sempre parametrizados.
    private sealed record Definition(string Table, string Parent, string Control, string Default, string Scope);
    private static Definition Describe(CatalogKind kind) => kind switch {
        CatalogKind.Unidade => new("est.unidades","NULL::uuid","false","false","true"),
        CatalogKind.Produto => new("est.produtos","c.unidade_id","c.controla_lote","false","true"),
        CatalogKind.Deposito => new("est.depositos","NULL::uuid","c.controla_endereco","false","c.estabelecimento_id=@Branch"),
        CatalogKind.Endereco => new("est.enderecos","c.deposito_id","false","c.padrao","EXISTS(SELECT 1 FROM est.depositos d WHERE d.empresa_id=c.empresa_id AND d.id=c.deposito_id AND d.estabelecimento_id=@Branch)"),
        CatalogKind.Lote => new("est.lotes","c.produto_id","false","c.padrao","true"),
        _ => throw new CatalogValidationException("Tipo de cadastro inválido.")
    };

    public async Task<IReadOnlyList<CatalogRow>> ListAsync(ClaimsPrincipal actor, Guid company, Guid branch, CatalogKind kind, CancellationToken ct)
    {
        await access.RequireAsync(actor, company, branch, "cadastros.consultar", ct);
        var d = Describe(kind);
        await using var connection = await source.OpenConnectionAsync(ct);
        return (await connection.QueryAsync<CatalogRow>(new CommandDefinition($"""
            SELECT c.id,c.codigo,c.nome,c.ativo,c.versao,{d.Parent} AS ParentId,{d.Control} AS Controlado,{d.Default} AS Padrao
            FROM {d.Table} c WHERE c.empresa_id=@Company AND {d.Scope} ORDER BY c.codigo
            """, new {Company=company,Branch=branch}, cancellationToken:ct))).AsList();
    }

    public Task<Guid> SaveAsync(ClaimsPrincipal actor, Guid company, Guid branch, CatalogKind kind, CatalogInput input, CancellationToken ct)
    {
        var code=input.Codigo.Trim().ToUpperInvariant(); var name=input.Nome.Trim();
        if(code.Length is <1 or >20 || name.Length is <1 or >120) throw new CatalogValidationException("Informe código (até 20) e nome (até 120 caracteres).");
        var d=Describe(kind);
        return transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir",$"cadastro.{kind}.salvar", async (s, token) => {
            var id=input.Id ?? Guid.NewGuid();
            var args=new {Id=id,Company=company,Branch=branch,Code=code,Name=name,Parent=input.ParentId,Control=input.Controlado,Version=input.Versao};
            if(input.Id.HasValue) {
                // Vínculos estruturais são imutáveis para preservar histórico e futuras posições de estoque.
                var count=await s.Connection.ExecuteAsync(new CommandDefinition($"""
                    UPDATE {d.Table} c SET codigo=@Code,nome=@Name,versao=versao+1
                    WHERE c.empresa_id=@Company AND c.id=@Id AND {d.Scope} AND c.versao=@Version
                        AND NOT {d.Default} AND {d.Parent} IS NOT DISTINCT FROM @Parent AND {d.Control}=@Control
                    """,args,s.Transaction,cancellationToken:token));
                if(count!=1) throw new CatalogConflictException();
                return id;
            }
            if(kind is CatalogKind.Produto or CatalogKind.Endereco or CatalogKind.Lote) {
                var parentSql=kind switch {
                    CatalogKind.Produto => "SELECT id FROM est.unidades WHERE empresa_id=@Company AND id=@Parent AND ativo FOR SHARE",
                    CatalogKind.Endereco => "SELECT id FROM est.depositos WHERE empresa_id=@Company AND id=@Parent AND estabelecimento_id=@Branch AND ativo AND controla_endereco FOR SHARE",
                    _ => "SELECT id FROM est.produtos WHERE empresa_id=@Company AND id=@Parent AND ativo AND controla_lote FOR SHARE"
                };
                var parent=await s.Connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(parentSql,args,s.Transaction,cancellationToken:token));
                if(parent is null) throw new CatalogValidationException("Selecione um vínculo ativo e permitido. Produtos sem controle de lote e depósitos sem endereçamento já possuem um registro padrão automático.");
            } else if(input.ParentId.HasValue) throw new CatalogValidationException("Este cadastro não aceita vínculo pai.");
            if(kind is not (CatalogKind.Produto or CatalogKind.Deposito) && input.Controlado) throw new CatalogValidationException("Controle não aplicável a este cadastro.");
            var sql=kind switch {
                CatalogKind.Unidade => "INSERT INTO est.unidades(id,empresa_id,codigo,nome) VALUES(@Id,@Company,@Code,@Name)",
                CatalogKind.Produto => "INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id,controla_lote) VALUES(@Id,@Company,@Code,@Name,@Parent,@Control)",
                CatalogKind.Deposito => "INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome,controla_endereco) VALUES(@Id,@Company,@Branch,@Code,@Name,@Control)",
                CatalogKind.Endereco => "INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome) VALUES(@Id,@Company,@Parent,@Code,@Name)",
                _ => "INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome) VALUES(@Id,@Company,@Parent,@Code,@Name)"
            };
            await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token));
            if(kind==CatalogKind.Produto && !input.Controlado)
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(@DefaultId,@Company,@Id,'SEM-LOTE','Sem controle de lote',true)",new {DefaultId=Guid.NewGuid(),Company=company,Id=id},s.Transaction,cancellationToken:token));
            if(kind==CatalogKind.Deposito && !input.Controlado)
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome,padrao) VALUES(@DefaultId,@Company,@Id,'PADRAO','Endereço padrão',true)",new {DefaultId=Guid.NewGuid(),Company=company,Id=id},s.Transaction,cancellationToken:token));
            return id;
        },ct,new { Codigo=code,Nome=name,input.ParentId,input.Controlado,input.Versao });
    }

    public Task<Guid> SetActiveAsync(ClaimsPrincipal actor,Guid company,Guid branch,CatalogKind kind,Guid id,long version,bool active,CancellationToken ct)
    {
        var d=Describe(kind);
        return transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir",$"cadastro.{kind}.situacao",async(s,token)=>{
            var count=await s.Connection.ExecuteAsync(new CommandDefinition($"UPDATE {d.Table} c SET ativo=@Active,versao=versao+1 WHERE empresa_id=@Company AND id=@Id AND {d.Scope} AND versao=@Version AND NOT {d.Default}",new {Company=company,Branch=branch,Id=id,Version=version,Active=active},s.Transaction,cancellationToken:token));
            if(count!=1) throw new CatalogConflictException();
            return id;
        },ct,new { Id=id,Ativo=active,Versao=version });
    }
}

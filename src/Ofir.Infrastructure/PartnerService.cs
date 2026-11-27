using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public enum PartnerRole { Fornecedor, Fabricante }
public sealed record PartnerRow
{
    public Guid Id {get;init;}
    public string Codigo {get;init;}="";
    public string Nome {get;init;}="";
    public string? NomeFantasia {get;init;}
    public bool Fornecedor {get;init;}
    public bool Fabricante {get;init;}
    public bool Ativo {get;init;}
    public long Versao {get;init;}
    public string Label=>$"{Codigo} — {Nome}";
    public string? TipoPessoa {get;init;}
    public string? Documento {get;init;}
}
public sealed record PartnerInput(Guid? Id,string Codigo,string Nome,string? NomeFantasia,bool Fornecedor,bool Fabricante,long Versao,string? TipoPessoa=null,string? Documento=null);
public sealed record PartnerPage(IReadOnlyList<PartnerRow> Rows,bool HasMore,int Page);

// Contrato de cadastros comuns: consumidores já autorizados fornecem a sessão de seu caso de uso.
public static class PartnerDirectory
{
    public static async Task<PartnerRow> ResolveAsync(DbSession s,Guid company,Guid id,PartnerRole role,CancellationToken ct)
    {
        var row=await s.Connection.QuerySingleOrDefaultAsync<PartnerRow>(new CommandDefinition("""
            SELECT id,codigo,nome,nome_fantasia AS NomeFantasia,fornecedor,fabricante,ativo,versao
            FROM infra.parceiros WHERE empresa_id=@Company AND id=@Id FOR SHARE
            """,new {Company=company,Id=id},s.Transaction,cancellationToken:ct));
        if(row is null || (role==PartnerRole.Fornecedor?!row.Fornecedor:!row.Fabricante))
            throw new CatalogValidationException("Selecione um parceiro da empresa com o papel necessário para esta operação.");
        return row;
    }
    public static async Task<IReadOnlyDictionary<Guid,string>> NamesAsync(NpgsqlConnection c,Guid company,IEnumerable<Guid> ids,CancellationToken ct,NpgsqlTransaction? transaction=null)
    {
        var selected=ids.Distinct().ToArray();if(selected.Length==0)return new Dictionary<Guid,string>();
        var rows=await c.QueryAsync<(Guid Id,string Label)>(new CommandDefinition("SELECT id,codigo||' — '||nome FROM infra.parceiros WHERE empresa_id=@Company AND id=ANY(@Ids)",new {Company=company,Ids=selected},transaction,cancellationToken:ct));
        return rows.ToDictionary(r=>r.Id,r=>r.Label);
    }
}

public sealed class PartnerService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    private const string MinimalSql="SELECT id,codigo,nome,nome_fantasia AS NomeFantasia,fornecedor,fabricante,ativo,versao FROM infra.parceiros WHERE empresa_id=@Company";
    private const string ReadSql="SELECT id,codigo,nome,nome_fantasia AS NomeFantasia,fornecedor,fabricante,ativo,versao,tipo_pessoa AS TipoPessoa FROM infra.parceiros WHERE empresa_id=@Company";
    public async Task<PartnerPage> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,string? search,string? role,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"cadastros.consultar",ct);
        if(page is <1 or >100000 || search?.Length>150 || role is not (null or "" or "Fornecedor" or "Fabricante")) throw new CatalogValidationException("Filtros ou página inválidos.");
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<PartnerRow>(new CommandDefinition(ReadSql+" AND (@Search IS NULL OR codigo ILIKE @Search OR nome ILIKE @Search OR nome_fantasia ILIKE @Search) AND (@Role IS NULL OR (@Role='Fornecedor' AND fornecedor) OR (@Role='Fabricante' AND fabricante)) ORDER BY codigo,id OFFSET @Offset LIMIT 51",
            new {Company=company,Search=string.IsNullOrWhiteSpace(search)?null:"%"+search.Trim()+"%",Role=string.IsNullOrEmpty(role)?null:role,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
    public async Task<PartnerRow?> GetAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"cadastros.gerir",ct);
        await using var c=await source.OpenConnectionAsync(ct);
        return await c.QuerySingleOrDefaultAsync<PartnerRow>(new CommandDefinition("SELECT id,codigo,nome,nome_fantasia AS NomeFantasia,fornecedor,fabricante,ativo,versao,tipo_pessoa AS TipoPessoa,documento FROM infra.parceiros WHERE empresa_id=@Company AND id=@Id",new {Company=company,Id=id},cancellationToken:ct));
    }
    public async Task<IReadOnlyList<PartnerRow>> OptionsAsync(ClaimsPrincipal actor,Guid company,Guid branch,PartnerRole role,string permission,CancellationToken ct,Guid[]? selected=null)
    {
        if(permission is not ("cadastros.consultar" or "estoque.consultar" or "compras.consultar")) throw new ArgumentException("Escopo de consulta inválido.",nameof(permission));
        await access.RequireAsync(actor,company,branch,permission,ct);
        await using var c=await source.OpenConnectionAsync(ct);
        if(selected?.Length>500)throw new CatalogValidationException("Muitos itens selecionados.");
        return (await c.QueryAsync<PartnerRow>(new CommandDefinition(MinimalSql+" AND ((@Supplier AND fornecedor) OR (NOT @Supplier AND fabricante)) ORDER BY (id=ANY(@Selected)) DESC,codigo,id LIMIT @Limit",new {Company=company,Supplier=role==PartnerRole.Fornecedor,Selected=selected??[],Limit=50+(selected?.Length??0)},cancellationToken:ct))).AsList();
    }
    public async Task<LookupPage> LookupAsync(ClaimsPrincipal actor,Guid company,Guid branch,PartnerRole role,string permission,LookupSearch search,CancellationToken ct)
    {
        if(permission is not ("cadastros.consultar" or "estoque.consultar" or "compras.consultar"))throw new AccessDeniedException();
        await access.RequireAsync(actor,company,branch,permission,ct);LookupRules.Validate(search);
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<PartnerRow>(new CommandDefinition(MinimalSql+" AND ((@Supplier AND fornecedor) OR (NOT @Supplier AND fabricante)) AND (NOT @ActiveOnly OR ativo) AND (@Id IS NULL OR id=@Id) AND (@Text IS NULL OR strpos(lower(codigo||' '||nome),lower(@Text))>0) ORDER BY codigo,id OFFSET @Offset LIMIT 51",
            new{Company=company,Supplier=role==PartnerRole.Fornecedor,search.Id,search.ActiveOnly,Text=string.IsNullOrWhiteSpace(search.Text)?null:search.Text.Trim(),Offset=(search.Page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).Select(p=>new LookupOption(p.Id,p.Label+(!p.Ativo?" (inativo)":""))).ToArray(),rows.Count>50,search.Page);
    }
    public Task<Guid> SaveAsync(ClaimsPrincipal actor,Guid company,Guid branch,PartnerInput input,CancellationToken ct)
    {
        var type=string.IsNullOrWhiteSpace(input.TipoPessoa)?null:input.TipoPessoa.Trim().ToUpperInvariant();
        if(type is not (null or "F" or "J") || (!input.Id.HasValue && type is null))throw new CatalogValidationException("Selecione pessoa física ou jurídica.");
        var document=PartnerTaxIdentity.Normalize(type,input.Documento);
        if(type=="F" && !string.IsNullOrWhiteSpace(input.NomeFantasia))throw new CatalogValidationException("Pessoa física utiliza nome completo. Remova o nome fantasia.");
        var code=input.Codigo?.Trim().ToUpperInvariant()??"";var name=input.Nome?.Trim()??"";var trade=input.NomeFantasia?.Trim();
        if(code.Length is <1 or >20 || name.Length is <1 or >150 || trade?.Length>150 || (!input.Fornecedor && !input.Fabricante)) throw new CatalogValidationException("Informe código (até 20), nome (até 150) e ao menos um papel: fornecedor ou fabricante.");
        return transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir","parceiro.salvar",async(s,token)=> {
            var id=input.Id??Guid.NewGuid();
            var args=new {Id=id,Company=company,Code=code,Name=name,Trade=string.IsNullOrEmpty(trade)?null:trade,input.Fornecedor,input.Fabricante,Version=input.Versao,Type=type,Document=document};
            try {
                if(input.Id.HasValue) {
                    if(type is null && await s.Connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition("SELECT tipo_pessoa FROM infra.parceiros WHERE empresa_id=@Company AND id=@Id FOR UPDATE",args,s.Transaction,cancellationToken:token)) is not null)
                        throw new CatalogValidationException("O parceiro já possui tipo de pessoa. Selecione pessoa física ou jurídica para continuar.");
                    var count=await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE infra.parceiros SET codigo=@Code,nome=@Name,nome_fantasia=@Trade,fornecedor=@Fornecedor,fabricante=@Fabricante,tipo_pessoa=@Type,documento=@Document,versao=versao+1 WHERE empresa_id=@Company AND id=@Id AND versao=@Version",args,s.Transaction,cancellationToken:token));
                    if(count!=1) throw new CatalogConflictException();
                } else await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO infra.parceiros(id,empresa_id,codigo,nome,nome_fantasia,fornecedor,fabricante,tipo_pessoa,documento) VALUES(@Id,@Company,@Code,@Name,@Trade,@Fornecedor,@Fabricante,@Type,@Document)",args,s.Transaction,cancellationToken:token));
            } catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.UniqueViolation && e.ConstraintName=="uq_parceiro_documento") {
                throw new CatalogValidationException("Já existe um parceiro com esse CPF/CNPJ na empresa, inclusive entre os inativos. Confira o cadastro existente.");
            } catch(PostgresException e) when(e.SqlState==PostgresErrorCodes.ForeignKeyViolation) {
                throw new CatalogValidationException("Um papel já usado em lote ou entrada não pode ser retirado. Inative o parceiro para impedir novas associações, preservando o histórico.");
            }
            return id;
        },ct,new AuditMetadata(Version:input.Versao,PartnerRoles:new[]{input.Fornecedor?"Fornecedor":null,input.Fabricante?"Fabricante":null}.OfType<string>().ToArray()));
    }
    public Task<Guid> SetActiveAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,long version,bool active,CancellationToken ct)
        =>transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir","parceiro.situacao",async(s,token)=> {
            if(await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE infra.parceiros SET ativo=@Active,versao=versao+1 WHERE empresa_id=@Company AND id=@Id AND versao=@Version",new {Company=company,Id=id,Version=version,Active=active},s.Transaction,cancellationToken:token))!=1) throw new CatalogConflictException();
            return id;
        },ct,new AuditMetadata(TargetId:id,Version:version,Active:active));
}

using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public enum CatalogKind { Unidade, Produto, Deposito, Endereco, Lote }
public sealed record LotMetadata(DateTime? Fabricacao=null,DateTime? Validade=null,string? LoteFabricante=null,string? Fabricante=null,string? Observacoes=null,Guid? FabricanteId=null);
public sealed record ProductMetadata(string? Tipo=null);
public sealed record CatalogRow(Guid Id, string Codigo, string Nome, bool Ativo, long Versao, Guid? ParentId, bool Controlado, bool Padrao)
{
    public LotMetadata? Lote {get;init;}
    public string Qualidade {get;init;}="L";
    public string? FabricanteLegado {get;init;}
    public string? TipoProduto {get;init;}
    public bool Vencido=>Lote?.Validade is {} date && date.Date<TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow,"America/Sao_Paulo").Date;
}
public sealed record CatalogInput(Guid? Id, string Codigo, string Nome, Guid? ParentId, bool Controlado, long Versao,LotMetadata? Lote=null,ProductMetadata? Produto=null);
public sealed record CatalogSearch(int Page=1,string? Text=null,string? Active=null,string? Addressing=null,
    Guid? Product=null,Guid? Manufacturer=null,string? Quality=null,string? ProductType=null,Guid? Id=null);

public sealed class StockCatalogService(NpgsqlDataSource source, AccessService access, ApplicationTransaction transactions)
{
    private sealed record LotFields(Guid LotId,DateTime? Fabricacao,DateTime? Validade,string? LoteFabricante,string? Fabricante,string? Observacoes,string Qualidade,Guid? FabricanteId);
    private sealed record LotDates(DateTime? Fabricacao,DateTime? Validade,Guid? FabricanteId,long Versao);
    private sealed record ProductFields(Guid ProductId,string? Tipo);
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

    public Task<IReadOnlyList<CatalogRow>> ListAsync(ClaimsPrincipal actor, Guid company, Guid branch, CatalogKind kind, CancellationToken ct,Guid[]? selected=null)
        => ReadAsync(actor,company,branch,kind,null,ct,selected);

    public async Task<StockPage<CatalogRow>> SearchAsync(ClaimsPrincipal actor,Guid company,Guid branch,CatalogKind kind,CatalogSearch search,CancellationToken ct)
    {
        if(search.Page is <1 or >1000000 || search.Text?.Length>150)throw new CatalogValidationException("Confira a página e o texto da busca.");
        var rows=await ReadAsync(actor,company,branch,kind,search,ct);
        return new(rows.Take(50).ToArray(),rows.Count>50,search.Page);
    }

    private async Task<IReadOnlyList<CatalogRow>> ReadAsync(ClaimsPrincipal actor, Guid company, Guid branch, CatalogKind kind,CatalogSearch? search, CancellationToken ct,Guid[]? selected=null)
    {
        await access.RequireAsync(actor, company, branch, "cadastros.consultar", ct);
        var d = Describe(kind);
        if(selected?.Length>500)throw new CatalogValidationException("Muitos itens selecionados.");
        var filter=" AND (@Id IS NULL OR c.id=@Id) AND (@Text IS NULL OR strpos(lower(c.codigo),lower(@Text))>0 OR strpos(lower(c.nome),lower(@Text))>0)";
        if(kind==CatalogKind.Produto)filter+=" AND (@ProductType IS NULL OR (@ProductType='NI' AND c.tipo_produto IS NULL) OR c.tipo_produto=@ProductType)";
        if(kind==CatalogKind.Deposito)filter+=" AND (@Active IS NULL OR c.ativo=(@Active='A')) AND (@Addressing IS NULL OR c.controla_endereco=(@Addressing='C'))";
        if(kind==CatalogKind.Lote)filter=" AND (@Id IS NULL OR c.id=@Id) AND (@Text IS NULL OR strpos(lower(c.codigo),lower(@Text))>0 OR strpos(lower(c.nome),lower(@Text))>0 OR strpos(lower(c.lote_fabricante),lower(@Text))>0) AND (@Product IS NULL OR c.produto_id=@Product) AND (@Manufacturer IS NULL OR c.fabricante_id=@Manufacturer) AND (@Quality IS NULL OR (@Quality='V' AND c.validade < (CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo')::date) OR c.situacao_qualidade::text=@Quality)";
        var args=new {Company=company,Branch=branch,Id=search?.Id,Text=string.IsNullOrWhiteSpace(search?.Text)?null:search.Text.Trim(),ProductType=string.IsNullOrEmpty(search?.ProductType)?null:search.ProductType,
            Active=string.IsNullOrEmpty(search?.Active)?null:search.Active,Addressing=string.IsNullOrEmpty(search?.Addressing)?null:search.Addressing,Product=search?.Product,Manufacturer=search?.Manufacturer,
            Quality=string.IsNullOrEmpty(search?.Quality)?null:search.Quality,Selected=selected??[],Offset=search is null?0:(search.Page-1)*50,Limit=search is null?50+(selected?.Length??0):51};
        await using var connection = await source.OpenConnectionAsync(ct);
        if(kind==CatalogKind.Produto)
            return (await connection.QueryAsync<CatalogRow,ProductFields,CatalogRow>(new CommandDefinition($"""
                SELECT c.id,c.codigo,c.nome,c.ativo,c.versao,c.unidade_id AS ParentId,c.controla_lote AS Controlado,false AS Padrao,
                    c.id AS ProductId,c.tipo_produto AS Tipo
                FROM est.produtos c WHERE c.empresa_id=@Company {filter} ORDER BY (c.id=ANY(@Selected)) DESC,c.codigo,c.id OFFSET @Offset LIMIT @Limit
                """,args,cancellationToken:ct),(row,product)=>row with {TipoProduto=product.Tipo},splitOn:"ProductId")).AsList();
        if(kind==CatalogKind.Lote) {
            var rows=(await connection.QueryAsync<CatalogRow,LotFields,CatalogRow>(new CommandDefinition($"""
                SELECT c.id,c.codigo,c.nome,c.ativo,c.versao,c.produto_id AS ParentId,false AS Controlado,c.padrao,
                    c.id AS LotId,c.fabricacao::timestamp AS Fabricacao,c.validade::timestamp AS Validade,c.lote_fabricante AS LoteFabricante,c.fabricante,c.observacoes,c.situacao_qualidade::text AS Qualidade,c.fabricante_id AS FabricanteId
                FROM est.lotes c WHERE c.empresa_id=@Company {filter} ORDER BY (c.id=ANY(@Selected)) DESC,c.codigo,c.id OFFSET @Offset LIMIT @Limit
                """,args,cancellationToken:ct),(row,lot)=>row with {
                    Lote=new(lot.Fabricacao,lot.Validade,lot.LoteFabricante,lot.Fabricante,lot.Observacoes,lot.FabricanteId),Qualidade=lot.Qualidade,FabricanteLegado=lot.Fabricante
                },splitOn:"LotId")).AsList();
            var names=await PartnerDirectory.NamesAsync(connection,company,rows.Where(r=>r.Lote!.FabricanteId.HasValue).Select(r=>r.Lote!.FabricanteId!.Value),ct);
            return rows.Select(r=>r.Lote!.FabricanteId is {} id?r with {Lote=r.Lote with {Fabricante=names.GetValueOrDefault(id)}}:r).ToArray();
        }
        return (await connection.QueryAsync<CatalogRow>(new CommandDefinition($"""
            SELECT c.id,c.codigo,c.nome,c.ativo,c.versao,{d.Parent} AS ParentId,{d.Control} AS Controlado,{d.Default} AS Padrao
            FROM {d.Table} c WHERE c.empresa_id=@Company AND {d.Scope} {filter} ORDER BY (c.id=ANY(@Selected)) DESC,c.codigo,c.id OFFSET @Offset LIMIT @Limit
            """, args, cancellationToken:ct))).AsList();
    }

    public Task<Guid> SaveAsync(ClaimsPrincipal actor, Guid company, Guid branch, CatalogKind kind, CatalogInput input, CancellationToken ct)
    {
        var code=input.Codigo.Trim().ToUpperInvariant(); var name=input.Nome.Trim();
        if(code.Length is <1 or >20 || name.Length is <1 or >120) throw new CatalogValidationException("Informe código (até 20) e nome (até 120 caracteres).");
        if(input.Lote is not null && kind!=CatalogKind.Lote) throw new CatalogValidationException("Informações de lote não se aplicam a este cadastro.");
        if(input.Produto is not null && kind!=CatalogKind.Produto)throw new CatalogValidationException("Tipo do produto não se aplica a este cadastro.");
        var productType=string.IsNullOrWhiteSpace(input.Produto?.Tipo)?null:input.Produto.Tipo.Trim().ToUpperInvariant();
        if(!ProductTypes.IsValid(productType))throw new CatalogValidationException("Selecione um tipo de produto válido.");
        if(input.Lote is {} legacy && legacy.FabricanteId is null && !string.IsNullOrWhiteSpace(legacy.Fabricante))
            throw new CatalogValidationException("Selecione o fabricante no cadastro de parceiros. Novos nomes livres não são gravados neste campo.");
        if(input.Lote?.FabricanteId==Guid.Empty) throw new CatalogValidationException("Selecione um fabricante válido.");
        var lot=input.Lote is {} data?new LotMetadata(DateValue(data.Fabricacao),DateValue(data.Validade),
            Optional(data.LoteFabricante,80),null,Optional(data.Observacoes,1000),data.FabricanteId):null;
        if(lot?.Fabricacao is {} manufactured && lot.Validade is {} expires && manufactured>expires)
            throw new CatalogValidationException("A validade não pode ser anterior à fabricação.");
        var d=Describe(kind);
        return transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir",$"cadastro.{kind}.salvar", async (s, token) => {
            var id=input.Id ?? Guid.NewGuid();
            PartnerRow? manufacturer=lot?.FabricanteId is {} manufacturerId?await PartnerDirectory.ResolveAsync(s,company,manufacturerId,PartnerRole.Fabricante,token):null;
            var args=new {Id=id,Company=company,Branch=branch,Code=code,Name=name,Parent=input.ParentId,Control=input.Controlado,Version=input.Versao,
                HasLot=lot is not null,Fabricacao=lot?.Fabricacao,Validade=lot?.Validade,LoteFabricante=lot?.LoteFabricante,FabricanteId=lot?.FabricanteId,Observacoes=lot?.Observacoes,
                HasProduct=input.Produto is not null,ProductType=productType};
            if(input.Id.HasValue) {
                if(kind==CatalogKind.Lote && lot is not null) {
                    var dates=await s.Connection.QuerySingleOrDefaultAsync<LotDates>(new CommandDefinition("SELECT fabricacao::timestamp AS Fabricacao,validade::timestamp AS Validade,fabricante_id AS FabricanteId,versao FROM est.lotes WHERE empresa_id=@Company AND id=@Id FOR UPDATE",args,s.Transaction,cancellationToken:token));
                    if(dates is null) throw new CatalogConflictException();
                    if(dates.Versao!=input.Versao) throw new CatalogConflictException();
                    if(dates.FabricanteId!=lot.FabricanteId) {
                        if(manufacturer is {Ativo:false}) throw new CatalogValidationException("O fabricante precisa estar ativo para uma nova associação.");
                        if(dates.FabricanteId.HasValue && await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM est.movimentos WHERE empresa_id=@Company AND lote_id=@Id)",args,s.Transaction,cancellationToken:token)))
                            throw new CatalogValidationException("O fabricante de um lote já movimentado é preservado. Confira a origem antes de criar outro lote ou encaminhar uma correção ao responsável.");
                    }
                    if(dates.Fabricacao!=lot.Fabricacao || dates.Validade!=lot.Validade) {
                        // O vínculo de acesso já está sob FOR SHARE no caso de uso; a decisão é estável nesta transação.
                        var permitted=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT 'estoque.qualidade'=ANY(permissoes) FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Branch",new {Actor=AccessService.ActorId(actor),Company=company,Branch=branch},s.Transaction,cancellationToken:token));
                        if(!permitted) throw new AccessDeniedException();
                    }
                }
                // Vínculos estruturais são imutáveis para preservar histórico e futuras posições de estoque.
                var lotUpdate=kind==CatalogKind.Lote?",fabricacao=CASE WHEN @HasLot THEN @Fabricacao ELSE c.fabricacao END,validade=CASE WHEN @HasLot THEN @Validade ELSE c.validade END,lote_fabricante=CASE WHEN @HasLot THEN @LoteFabricante ELSE c.lote_fabricante END,fabricante_id=CASE WHEN @HasLot THEN @FabricanteId ELSE c.fabricante_id END,observacoes=CASE WHEN @HasLot THEN @Observacoes ELSE c.observacoes END":"";
                var productUpdate=kind==CatalogKind.Produto?",tipo_produto=CASE WHEN @HasProduct THEN @ProductType ELSE c.tipo_produto END":"";
                var count=await s.Connection.ExecuteAsync(new CommandDefinition($"""
                    UPDATE {d.Table} c SET codigo=@Code,nome=@Name,versao=versao+1{lotUpdate}{productUpdate}
                    WHERE c.empresa_id=@Company AND c.id=@Id AND {d.Scope} AND c.versao=@Version
                        AND NOT {d.Default} AND {d.Parent} IS NOT DISTINCT FROM @Parent AND {d.Control}=@Control
                    """,args,s.Transaction,cancellationToken:token));
                if(count!=1) throw new CatalogConflictException();
                return id;
            }
            if(manufacturer is {Ativo:false}) throw new CatalogValidationException("O fabricante precisa estar ativo para uma nova associação.");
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
                CatalogKind.Produto => "INSERT INTO est.produtos(id,empresa_id,codigo,nome,unidade_id,controla_lote,tipo_produto) VALUES(@Id,@Company,@Code,@Name,@Parent,@Control,@ProductType)",
                CatalogKind.Deposito => "INSERT INTO est.depositos(id,empresa_id,estabelecimento_id,codigo,nome,controla_endereco) VALUES(@Id,@Company,@Branch,@Code,@Name,@Control)",
                CatalogKind.Endereco => "INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome) VALUES(@Id,@Company,@Parent,@Code,@Name)",
                _ => "INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,fabricacao,validade,lote_fabricante,fabricante_id,observacoes) VALUES(@Id,@Company,@Parent,@Code,@Name,@Fabricacao,@Validade,@LoteFabricante,@FabricanteId,@Observacoes)"
            };
            await s.Connection.ExecuteAsync(new CommandDefinition(sql,args,s.Transaction,cancellationToken:token));
            if(kind==CatalogKind.Produto && !input.Controlado)
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.lotes(id,empresa_id,produto_id,codigo,nome,padrao) VALUES(@DefaultId,@Company,@Id,'SEM-LOTE','Sem controle de lote',true)",new {DefaultId=Guid.NewGuid(),Company=company,Id=id},s.Transaction,cancellationToken:token));
            if(kind==CatalogKind.Deposito && !input.Controlado)
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO est.enderecos(id,empresa_id,deposito_id,codigo,nome,padrao) VALUES(@DefaultId,@Company,@Id,'PADRAO','Endereço padrão',true)",new {DefaultId=Guid.NewGuid(),Company=company,Id=id},s.Transaction,cancellationToken:token));
            return id;
        },ct,new AuditMetadata(Version:input.Versao,ParentId:input.ParentId,Controlled:input.Controlado,ProductType:productType));
    }

    public Task<Guid> SetActiveAsync(ClaimsPrincipal actor,Guid company,Guid branch,CatalogKind kind,Guid id,long version,bool active,CancellationToken ct)
    {
        var d=Describe(kind);
        return transactions.ExecuteAsync(actor,company,branch,"cadastros.gerir",$"cadastro.{kind}.situacao",async(s,token)=>{
            var count=await s.Connection.ExecuteAsync(new CommandDefinition($"UPDATE {d.Table} c SET ativo=@Active,versao=versao+1 WHERE empresa_id=@Company AND id=@Id AND {d.Scope} AND versao=@Version AND NOT {d.Default}",new {Company=company,Branch=branch,Id=id,Version=version,Active=active},s.Transaction,cancellationToken:token));
            if(count!=1) throw new CatalogConflictException();
            return id;
        },ct,new AuditMetadata(TargetId:id,Active:active,Version:version));
    }

    private static string? Optional(string? value,int max)
    {
        var text=value?.Trim();
        if(text?.Length>max) throw new CatalogValidationException($"Uma informação do lote ultrapassa o limite de {max} caracteres.");
        return string.IsNullOrEmpty(text)?null:text;
    }
    private static DateTime? DateValue(DateTime? value)=>value.HasValue?DateTime.SpecifyKind(value.Value.Date,DateTimeKind.Unspecified):null;
}

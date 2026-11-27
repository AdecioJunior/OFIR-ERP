using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed record CompanyRow(Guid Id,string Codigo,string Nome,long Versao,string? NomeFantasia=null)
{
    public CompanyRow(Guid id,string codigo,string nome,long versao):this(id,codigo,nome,versao,null){}
}
public sealed record BranchRow(Guid Id,string Codigo,string Nome,string Tipo,bool Ativo,long Versao,string? Cnpj=null,string? InscricaoEstadual=null,string? Logradouro=null,string? Numero=null,
    string? Complemento=null,string? Bairro=null,string? Cidade=null,string? Uf=null,string? Cep=null,string? EmailComercial=null,string? TelefoneComercial=null)
{
    // Mantém a projeção mínima usada na administração de acessos, sem carregar CNPJ/endereço.
    public BranchRow(Guid id,string codigo,string nome,string tipo,bool ativo,long versao):this(id,codigo,nome,tipo,ativo,versao,null,null,null,null,null,null,null,null,null,null,null){}
    public BranchDocumentInput DocumentData=>new(Cnpj,InscricaoEstadual,Logradouro,Numero,Complemento,Bairro,Cidade,Uf,Cep,EmailComercial,TelefoneComercial);
}
public sealed record OrganizationData(CompanyRow Company,IReadOnlyList<BranchRow> Branches);

public sealed class OrganizationService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    internal const string BranchSql="SELECT id,codigo,nome,tipo::text AS Tipo,ativo,versao,cnpj,inscricao_estadual AS InscricaoEstadual,logradouro,numero,complemento,bairro,cidade,uf,cep,email_comercial AS EmailComercial,telefone_comercial AS TelefoneComercial FROM infra.estabelecimentos WHERE empresa_id=@Company";
    public async Task<OrganizationData> GetAsync(ClaimsPrincipal actor,Guid company,Guid matrix,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,matrix,"organizacao.gerir",ct);
        await using var connection=await source.OpenConnectionAsync(ct);
        var isMatrix=await connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT tipo='M' FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Matrix",new {Company=company,Matrix=matrix},cancellationToken:ct));
        if(!isMatrix) throw new AccessDeniedException();
        var row=await connection.QuerySingleAsync<CompanyRow>(new CommandDefinition("SELECT id,codigo,nome,versao,nome_fantasia AS NomeFantasia FROM infra.empresas WHERE id=@Company",new {Company=company},cancellationToken:ct));
        var branches=await connection.QueryAsync<BranchRow>(new CommandDefinition(BranchSql+" ORDER BY tipo DESC,codigo",new {Company=company},cancellationToken:ct));
        return new(row,branches.AsList());
    }

    public Task<Guid> SaveCompanyAsync(ClaimsPrincipal actor,Guid company,Guid matrix,string code,string name,long version,CancellationToken ct,CompanyDocumentInput? document=null)
    {
        (code,name)=Normalize(code,name);
        var trade=OrganizationDocumentRules.Text(document?.NomeFantasia,120,"nome fantasia");
        return transactions.ExecuteAsync(actor,company,matrix,"organizacao.gerir","organizacao.empresa.editar",async(s,token)=>{
            await RequireMatrix(s,company,matrix,token);
            var count=await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE infra.empresas SET codigo=@Code,nome=@Name,nome_fantasia=CASE WHEN @UpdateDocument THEN @Trade ELSE nome_fantasia END,versao=versao+1 WHERE id=@Company AND versao=@Version",new {Company=company,Code=code,Name=name,Version=version,Trade=trade,UpdateDocument=document is not null},s.Transaction,cancellationToken:token));
            if(count!=1) throw new CatalogConflictException();
            return company;
        },ct,new AuditMetadata(TargetId:company,Version:version));
    }

    public Task<Guid> SaveBranchAsync(ClaimsPrincipal actor,Guid company,Guid matrix,Guid? id,string code,string name,bool active,long version,bool grantMyAccess,CancellationToken ct,bool grantMyAdministration=false,BranchDocumentInput? document=null)
    {
        (code,name)=Normalize(code,name);
        var d=OrganizationDocumentRules.Normalize(document??new());
        return transactions.ExecuteAsync(actor,company,matrix,"organizacao.gerir","organizacao.estabelecimento.salvar",async(s,token)=>{
            await RequireMatrix(s,company,matrix,token);
            if(grantMyAccess) {
                var canGrantCatalogs=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT ARRAY['cadastros.consultar','cadastros.gerir'] <@ permissoes FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Matrix",new {Actor=AccessService.ActorId(actor),Company=company,Matrix=matrix},s.Transaction,cancellationToken:token));
                if(!canGrantCatalogs) throw new AccessDeniedException();
            }
            if(grantMyAdministration) {
                if(id.HasValue) throw new CatalogValidationException("A concessão inicial de administração vale somente para uma nova filial.");
                var canAdminister=await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT 'acessos.gerir'=ANY(permissoes) FROM infra.acessos WHERE usuario_id=@Actor AND empresa_id=@Company AND estabelecimento_id=@Matrix",new {Actor=AccessService.ActorId(actor),Company=company,Matrix=matrix},s.Transaction,cancellationToken:token));
                if(!canAdminister) throw new AccessDeniedException();
            }
            var target=id ?? Guid.NewGuid();
            var args=new {Id=target,Company=company,Matrix=matrix,Code=code,Name=name,Active=active,Version=version,UpdateDocument=document is not null,
                d.Cnpj,d.InscricaoEstadual,d.Logradouro,d.Numero,d.Complemento,d.Bairro,d.Cidade,d.Uf,d.Cep,d.EmailComercial,d.TelefoneComercial};
            if(id.HasValue) {
                var count=await s.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE infra.estabelecimentos SET codigo=@Code,nome=@Name,ativo=@Active,versao=versao+1,
                      cnpj=CASE WHEN @UpdateDocument THEN @Cnpj ELSE cnpj END,inscricao_estadual=CASE WHEN @UpdateDocument THEN @InscricaoEstadual ELSE inscricao_estadual END,
                      logradouro=CASE WHEN @UpdateDocument THEN @Logradouro ELSE logradouro END,numero=CASE WHEN @UpdateDocument THEN @Numero ELSE numero END,
                      complemento=CASE WHEN @UpdateDocument THEN @Complemento ELSE complemento END,bairro=CASE WHEN @UpdateDocument THEN @Bairro ELSE bairro END,
                      cidade=CASE WHEN @UpdateDocument THEN @Cidade ELSE cidade END,uf=CASE WHEN @UpdateDocument THEN @Uf ELSE uf END,
                      cep=CASE WHEN @UpdateDocument THEN @Cep ELSE cep END,email_comercial=CASE WHEN @UpdateDocument THEN @EmailComercial ELSE email_comercial END,
                      telefone_comercial=CASE WHEN @UpdateDocument THEN @TelefoneComercial ELSE telefone_comercial END
                    WHERE empresa_id=@Company AND id=@Id AND versao=@Version AND (tipo='F' OR @Active)
                    """,args,s.Transaction,cancellationToken:token));
                if(count!=1) throw new CatalogConflictException();
            } else {
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id,ativo,cnpj,inscricao_estadual,logradouro,numero,complemento,bairro,cidade,uf,cep,email_comercial,telefone_comercial) VALUES(@Id,@Company,@Code,@Name,'F',@Matrix,@Active,@Cnpj,@InscricaoEstadual,@Logradouro,@Numero,@Complemento,@Bairro,@Cidade,@Uf,@Cep,@EmailComercial,@TelefoneComercial)",args,s.Transaction,cancellationToken:token));
                // Concessão somente por escolha explícita no cadastro; nunca por herança da matriz.
                if(grantMyAccess || grantMyAdministration) {
                    // Administração é uma escolha separada e exige que o criador já a tenha na matriz.
                    var permissions=new List<string>();
                    if(grantMyAccess) permissions.AddRange(["cadastros.consultar","cadastros.gerir"]);
                    if(grantMyAdministration) permissions.Add("acessos.gerir");
                    await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO infra.acessos(usuario_id,empresa_id,estabelecimento_id,permissoes) VALUES(@ActorId,@Company,@Id,@Permissions)",new {ActorId=AccessService.ActorId(actor),Company=company,Id=target,Permissions=permissions.ToArray()},s.Transaction,cancellationToken:token));
                }
            }
            return target;
        },ct,new AuditMetadata(TargetId:id,Active:active,Version:version,GrantAccess:grantMyAccess,GrantAdministration:grantMyAdministration));
    }

    private static async Task RequireMatrix(DbSession session,Guid company,Guid matrix,CancellationToken ct)
    {
        var allowed=await session.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT tipo='M' FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Matrix",new {Company=company,Matrix=matrix},session.Transaction,cancellationToken:ct));
        if(!allowed) throw new AccessDeniedException();
    }
    private static (string,string) Normalize(string code,string name)
    {
        code=code.Trim().ToUpperInvariant();name=name.Trim();
        if(code.Length is <1 or >20 || name.Length is <1 or >120) throw new CatalogValidationException("Informe código (até 20) e nome (até 120 caracteres).");
        return(code,name);
    }
}

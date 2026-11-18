using System.Security.Claims;
using Dapper;
using Npgsql;

namespace Ofir.Infrastructure;

public sealed record CompanyRow(Guid Id,string Codigo,string Nome,long Versao);
public sealed record BranchRow(Guid Id,string Codigo,string Nome,string Tipo,bool Ativo,long Versao);
public sealed record OrganizationData(CompanyRow Company,IReadOnlyList<BranchRow> Branches);

public sealed class OrganizationService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public async Task<OrganizationData> GetAsync(ClaimsPrincipal actor,Guid company,Guid matrix,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,matrix,"organizacao.gerir",ct);
        await using var connection=await source.OpenConnectionAsync(ct);
        var isMatrix=await connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT tipo='M' FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Matrix",new {Company=company,Matrix=matrix},cancellationToken:ct));
        if(!isMatrix) throw new AccessDeniedException();
        var row=await connection.QuerySingleAsync<CompanyRow>(new CommandDefinition("SELECT id,codigo,nome,versao FROM infra.empresas WHERE id=@Company",new {Company=company},cancellationToken:ct));
        var branches=await connection.QueryAsync<BranchRow>(new CommandDefinition("SELECT id,codigo,nome,tipo::text AS Tipo,ativo,versao FROM infra.estabelecimentos WHERE empresa_id=@Company ORDER BY tipo DESC,codigo",new {Company=company},cancellationToken:ct));
        return new(row,branches.AsList());
    }

    public Task<Guid> SaveCompanyAsync(ClaimsPrincipal actor,Guid company,Guid matrix,string code,string name,long version,CancellationToken ct)
    {
        (code,name)=Normalize(code,name);
        return transactions.ExecuteAsync(actor,company,matrix,"organizacao.gerir","organizacao.empresa.editar",async(s,token)=>{
            await RequireMatrix(s,company,matrix,token);
            var count=await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE infra.empresas SET codigo=@Code,nome=@Name,versao=versao+1 WHERE id=@Company AND versao=@Version",new {Company=company,Code=code,Name=name,Version=version},s.Transaction,cancellationToken:token));
            if(count!=1) throw new CatalogConflictException();
            return company;
        },ct,new AuditMetadata(TargetId:company,Version:version));
    }

    public Task<Guid> SaveBranchAsync(ClaimsPrincipal actor,Guid company,Guid matrix,Guid? id,string code,string name,bool active,long version,bool grantMyAccess,CancellationToken ct,bool grantMyAdministration=false)
    {
        (code,name)=Normalize(code,name);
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
            var args=new {Id=target,Company=company,Matrix=matrix,Code=code,Name=name,Active=active,Version=version};
            if(id.HasValue) {
                var count=await s.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE infra.estabelecimentos SET codigo=@Code,nome=@Name,ativo=@Active,versao=versao+1
                    WHERE empresa_id=@Company AND id=@Id AND versao=@Version AND (tipo='F' OR @Active)
                    """,args,s.Transaction,cancellationToken:token));
                if(count!=1) throw new CatalogConflictException();
            } else {
                await s.Connection.ExecuteAsync(new CommandDefinition("INSERT INTO infra.estabelecimentos(id,empresa_id,codigo,nome,tipo,matriz_id,ativo) VALUES(@Id,@Company,@Code,@Name,'F',@Matrix,@Active)",args,s.Transaction,cancellationToken:token));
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

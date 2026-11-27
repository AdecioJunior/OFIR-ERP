using System.Net.Mail;
using System.Security.Claims;
using Dapper;

namespace Ofir.Infrastructure;

public sealed record CompanyDocumentInput(string? NomeFantasia=null);
public sealed record BranchDocumentInput(string? Cnpj=null,string? InscricaoEstadual=null,string? Logradouro=null,string? Numero=null,
    string? Complemento=null,string? Bairro=null,string? Cidade=null,string? Uf=null,string? Cep=null,string? EmailComercial=null,string? TelefoneComercial=null)
{
    public string CnpjFormatado=>Cnpj is {Length:14} d?$"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}":"Não informado";
    public string Endereco=>string.Join(", ",new[]{Logradouro,Numero,Complemento,Bairro}.Where(x=>!string.IsNullOrWhiteSpace(x)));
    public string Localidade=>string.Join(" · ",new[]{string.Join(" / ",new[]{Cidade,Uf}.Where(x=>!string.IsNullOrWhiteSpace(x))),Cep is {Length:8} c?$"CEP {c[..5]}-{c[5..]}":null}.Where(x=>!string.IsNullOrWhiteSpace(x)));
    public bool Completo=>Cnpj is not null && Logradouro is not null && Numero is not null && Bairro is not null && Cidade is not null && Uf is not null && Cep is not null;
}
public sealed record OrganizationIssuer(string RazaoSocial,string? NomeFantasia,string Unidade,long EmpresaVersao,long UnidadeVersao,BranchDocumentInput Dados);

public static class OrganizationDocumentRules
{
    private const string States="AC AL AP AM BA CE DF ES GO MA MT MS MG PA PB PR PE PI RJ RN RS RO RR SC SP SE TO";
    public static string? Text(string? value,int limit,string label)
    {
        var text=string.IsNullOrWhiteSpace(value)?null:value.Trim();
        if(text is not null && (text.Length>limit || text.Any(char.IsControl)))throw new CatalogValidationException($"Confira {label} (até {limit} caracteres, sem quebras de linha).");
        return text;
    }
    public static BranchDocumentInput Normalize(BranchDocumentInput d)
    {
        var cep=Text(d.Cep,10,"CEP")?.Replace("-","").Replace(" ","");
        if(cep is not null && (cep.Length!=8 || cep.Any(c=>c is <'0' or >'9')))throw new CatalogValidationException("Informe um CEP com oito dígitos.");
        var uf=Text(d.Uf,2,"UF")?.ToUpperInvariant();
        if(uf is not null && !States.Split(' ').Contains(uf))throw new CatalogValidationException("Selecione uma UF brasileira válida.");
        var email=Text(d.EmailComercial,160,"e-mail comercial");
        if(email is not null && (!MailAddress.TryCreate(email,out var parsed) || parsed.Address!=email))throw new CatalogValidationException("Confira o e-mail comercial.");
        return new(PartnerTaxIdentity.Normalize("J",d.Cnpj),Text(d.InscricaoEstadual,30,"inscrição estadual"),Text(d.Logradouro,160,"logradouro"),Text(d.Numero,20,"número"),
            Text(d.Complemento,80,"complemento"),Text(d.Bairro,80,"bairro"),Text(d.Cidade,80,"cidade"),uf,cep,email,Text(d.TelefoneComercial,30,"telefone comercial"));
    }
}

// Projeção do proprietário de Organização para documentos comerciais. Não expõe o documento de parceiros.
public static class OrganizationDocumentDirectory
{
    public static async Task<OrganizationIssuer> ForPurchaseAsync(DbSession s,ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct)
    {
        await AccessService.RequireInSessionAsync(s,actor,company,branch,"compras.consultar",ct);
        var c=await s.Connection.QuerySingleAsync<CompanyRow>(new CommandDefinition("SELECT id,codigo,nome,versao,nome_fantasia AS NomeFantasia FROM infra.empresas WHERE id=@Company",new{Company=company},s.Transaction,cancellationToken:ct));
        var b=await s.Connection.QuerySingleAsync<BranchRow>(new CommandDefinition(OrganizationService.BranchSql+" AND id=@Branch",new{Company=company,Branch=branch},s.Transaction,cancellationToken:ct));
        return new(c.Nome,c.NomeFantasia,b.Codigo+" — "+b.Nome,c.Versao,b.Versao,b.DocumentData);
    }
}

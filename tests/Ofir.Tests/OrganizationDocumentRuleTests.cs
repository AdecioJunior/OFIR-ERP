using Ofir.Infrastructure;
namespace Ofir.Tests;
public sealed class OrganizationDocumentRuleTests
{
    [Theory]
    [InlineData("00000")]
    [InlineData("0100A000")]
    public void RejectsMalformedPostalCode(string cep)=>Assert.Throws<CatalogValidationException>(()=>OrganizationDocumentRules.Normalize(new(Cep:cep)));
    [Fact]
    public void AcceptsAlphaNumericCnpjAndInstitutionalContact()
    {
        var data=OrganizationDocumentRules.Normalize(new(Cnpj:"12.ABC.345/01DE-35",Uf:"sp",EmailComercial:"compras@example.test"));
        Assert.Equal("12ABC34501DE35",data.Cnpj);Assert.Equal("SP",data.Uf);Assert.Null(data.Logradouro);
    }
    [Fact]
    public void RejectsInvalidStateEmailAndControlCharacters()
    {
        Assert.Throws<CatalogValidationException>(()=>OrganizationDocumentRules.Normalize(new(Uf:"ZZ")));
        Assert.Throws<CatalogValidationException>(()=>OrganizationDocumentRules.Normalize(new(EmailComercial:"Contato <compras@example.test>")));
        Assert.Throws<CatalogValidationException>(()=>OrganizationDocumentRules.Normalize(new(Logradouro:"Rua\nOculta")));
    }
}

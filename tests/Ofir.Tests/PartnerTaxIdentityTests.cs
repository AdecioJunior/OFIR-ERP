using Ofir.Infrastructure;

namespace Ofir.Tests;

public class PartnerTaxIdentityTests
{
    [Theory]
    [InlineData("F","123.456.789-09","12345678909")]
    [InlineData("J","11.222.333/0001-81","11222333000181")]
    [InlineData("J","12.abc.345/01de-35","12ABC34501DE35")]
    public void NormalizesAndChecksBothFormats(string type,string value,string expected)
        =>Assert.Equal(expected,PartnerTaxIdentity.Normalize(type,value));

    [Theory]
    [InlineData("F","11111111111")]
    [InlineData("F","12345678900")]
    [InlineData("F","12ABC34501DE35")]
    [InlineData("J","12ABC34501DE36")]
    [InlineData("J","00000000000000")]
    [InlineData("J","12ÁBC34501DE35")]
    [InlineData("J","12ABC34501DE3A")]
    [InlineData("J","11x222333000181")]
    [InlineData(null,"12345678909")]
    public void RejectsInvalidIdentityWithoutEchoingDocument(string? type,string value)
    {
        var e=Assert.Throws<CatalogValidationException>(()=>PartnerTaxIdentity.Normalize(type,value));
        Assert.DoesNotContain(value,e.Message);
    }
}

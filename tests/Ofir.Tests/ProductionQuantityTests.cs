using Ofir.Domain;

namespace Ofir.Tests;

public sealed class ProductionQuantityTests
{
    [Fact]
    public void DamagedCansReduceApprovedOutputWithoutReducingProcessedQuantity()
    {
        Assert.Equal(290,ProductionQuantities.Approved(300,10,"Latas amassadas").Value);
        Assert.Equal(300,ProductionQuantities.Positive(300).Value);
        Assert.False(ProductionQuantities.Approved(300,301,"Avaria").IsSuccess);
        Assert.False(ProductionQuantities.Approved(300,10,"").IsSuccess);
        Assert.True(ProductionQuantities.Approved(0,0,"").IsSuccess);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0000001")]
    [InlineData("100000000000000")]
    public void QuantitiesRespectStoragePrecisionAndRange(string input)
    {
        var value=decimal.Parse(input,System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("QUANTITY_INVALID",ProductionQuantities.Positive(value).Error?.Code);
    }
}

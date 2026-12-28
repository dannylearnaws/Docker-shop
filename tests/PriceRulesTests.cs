public class PriceRulesTests
{
    [Fact]
    public void A_normal_product_is_fine() => Assert.Null(PriceRules.Check("Lamp", 30m));

    [Theory]
    [InlineData("", 30)]
    [InlineData("Lamp", 0)]
    [InlineData("Lamp", -5)]
    [InlineData("Lamp", 20000)]
    public void A_strange_product_is_refused(string name, int price) =>
        Assert.NotNull(PriceRules.Check(name, price));
}

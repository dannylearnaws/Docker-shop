public class RouteTests
{
    [Fact]
    public void It_starts_at_the_restaurant()
    {
        var p = Route.At("1", 0);
        Assert.Equal((8.0, 50.0, "cooking"), (p.X, p.Y, p.Status));
    }

    [Fact]
    public void It_ends_at_the_customer()
    {
        var p = Route.At("1", 100);
        Assert.Equal(92, p.X, 3);
        Assert.Equal(40, p.Y, 3);
        Assert.Equal("delivered", p.Status);
    }

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(250, 100)]
    public void Strange_numbers_are_corrected(int percent, int expected) =>
        Assert.Equal(expected, Route.At("1", percent).Percent);
}

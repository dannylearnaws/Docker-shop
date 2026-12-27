public class AccountTests
{
    private static Account With(decimal amount)
    {
        var account = new Account { Owner = "Maya" };
        account.Apply(amount);
        return account;
    }

    [Fact]
    public void Money_goes_in_and_out()
    {
        var account = With(100m);
        account.Apply(-30.50m);
        Assert.Equal(69.50m, account.Balance);
    }

    [Fact]
    public void The_last_cent_can_be_spent()
    {
        var account = With(10m);
        account.Apply(-10m);
        Assert.Equal(0m, account.Balance);
    }

    [Fact]
    public void It_can_never_go_below_zero()
    {
        var account = With(10m);
        Assert.Throws<NotEnoughMoneyException>(() => account.Apply(-10.01m));
        Assert.Equal(10m, account.Balance);
    }
}

public static class PriceRules
{
    public static string? Check(string name, decimal price) =>
        string.IsNullOrWhiteSpace(name) ? "A product needs a name."
        : price <= 0 ? "The price must be above zero."
        : price > 10_000 ? "That is too expensive for our shop."
        : null;
}

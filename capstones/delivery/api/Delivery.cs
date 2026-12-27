public record Point(double X, double Y);

public record Position(string OrderId, double X, double Y, int Percent, string Status);

public static class Route
{
    // Streets of our small town, on a map of 100 x 60. From the restaurant to the customer.
    public static readonly Point[] Streets = [new(8, 50), new(8, 30), new(38, 30), new(38, 12), new(70, 12), new(70, 40), new(92, 40)];

    private static readonly double Length = Streets.Zip(Streets.Skip(1), Distance).Sum();

    public static Position At(string orderId, int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        double left = Length * percent / 100;

        for (int i = 0; i < Streets.Length - 1; i++)
        {
            var (from, to) = (Streets[i], Streets[i + 1]);
            double part = Distance(from, to);
            if (left <= part)
            {
                double share = left / part;
                return new Position(orderId, from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share, percent, Status(percent));
            }
            left -= part;
        }
        return new Position(orderId, Streets[^1].X, Streets[^1].Y, 100, Status(100));
    }

    public static string Status(int percent) => percent switch
    {
        0 => "cooking",
        < 90 => "on the way",
        < 100 => "almost there",
        _ => "delivered"
    };

    private static double Distance(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
}

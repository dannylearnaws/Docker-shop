public class ScheduleTests
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    [Fact]
    public void A_weekday_has_six_times() => Assert.Equal(6, Schedule.Slots(Monday).Count());

    [Fact]
    public void The_weekend_is_free() => Assert.Empty(Schedule.Slots(Monday.AddDays(5)));

    [Theory]
    [InlineData(9, 0, true)]
    [InlineData(9, 15, false)]
    [InlineData(12, 0, false)]
    public void Only_real_times_can_be_booked(int hour, int minute, bool expected)
    {
        var start = Monday.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc);
        Assert.Equal(expected, Schedule.IsValid(start, start.AddDays(-2)));
    }

    [Fact]
    public void The_past_cannot_be_booked()
    {
        var start = Monday.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);
        Assert.False(Schedule.IsValid(start, start.AddMinutes(1)));
    }
}

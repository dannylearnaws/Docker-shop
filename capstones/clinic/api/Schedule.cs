public static class Schedule
{
    public static readonly TimeSpan Length = TimeSpan.FromMinutes(30);

    public static IEnumerable<DateTime> Slots(DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) yield break;

        for (var time = new TimeOnly(9, 0); time < new TimeOnly(12, 0); time = time.Add(Length))
            yield return day.ToDateTime(time, DateTimeKind.Utc);
    }

    public static bool IsValid(DateTime start, DateTime now) =>
        start > now && Slots(DateOnly.FromDateTime(start)).Contains(start);
}

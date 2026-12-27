public record TextReport(int Words, int Minutes, string[] TopWords)
{
    private static readonly HashSet<string> Small =
        ["the", "and", "that", "with", "for", "was", "are", "you", "not", "but", "his", "her", "they", "this", "from", "have"];

    public static TextReport Create(string text)
    {
        var words = text.ToLowerInvariant()
            .Split([.. " \r\n\t.,;:!?\"()[]-"], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) throw new InvalidDataException("The document is empty.");

        var top = words.Where(w => w.Length > 2 && !Small.Contains(w))
            .GroupBy(w => w).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Take(3).Select(g => $"{g.Key} ({g.Count()})");

        return new TextReport(words.Length, Math.Max(1, words.Length / 200), [.. top]);
    }
}

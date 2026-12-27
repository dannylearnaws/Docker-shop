public class TextReportTests
{
    [Fact]
    public void Words_are_counted() => Assert.Equal(4, TextReport.Create("One, two... three\nfour!").Words);

    [Fact]
    public void The_most_common_word_comes_first() =>
        Assert.Equal("cat (3)", TextReport.Create("The cat saw a cat. Cat and dog.").TopWords[0]);

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    [InlineData("...")]
    public void An_empty_document_is_refused(string text) =>
        Assert.Throws<InvalidDataException>(() => TextReport.Create(text));
}

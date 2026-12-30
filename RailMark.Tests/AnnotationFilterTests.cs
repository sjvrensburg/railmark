using RailMark.Services;
using RailReader.Core.Models;

namespace RailMark.Tests;

public class AnnotationFilterTests
{
    private static readonly DateTimeOffset Sept1 = new(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);

    private static AnnotationFile File(params Annotation[] annotations)
    {
        var file = new AnnotationFile { SourcePdf = "doc.pdf" };
        file.Pages[0] = [.. annotations];
        return file;
    }

    private static IEnumerable<string?> Contents(AnnotationFile file)
        => file.Pages.Values.SelectMany(p => p).Select(a => a.Contents);

    [Fact]
    public void ByAuthor_Includes_Case_Insensitively()
    {
        var file = File(
            new HighlightAnnotation { Author = "AI Reviewer", Contents = "ai" },
            new HighlightAnnotation { Author = "Ann", Contents = "ann" },
            new HighlightAnnotation { Contents = "anonymous" });

        Assert.Equal(["ann"], Contents(AnnotationFilter.ByAuthor(file, ["ann"], null)));
        Assert.Equal(["ai", "ann"], Contents(AnnotationFilter.ByAuthor(file, ["ANN", "ai reviewer"], null)));
    }

    [Fact]
    public void ByAuthor_Exclude_Keeps_Anonymous_Annotations()
    {
        var file = File(
            new HighlightAnnotation { Author = "AI Reviewer", Contents = "ai" },
            new HighlightAnnotation { Author = "Ann", Contents = "ann" },
            new HighlightAnnotation { Contents = "anonymous" });

        Assert.Equal(["ann", "anonymous"], Contents(AnnotationFilter.ByAuthor(file, null, ["ai reviewer"])));
    }

    [Fact]
    public void ByAuthor_Drops_Pages_Left_Empty()
    {
        var file = File(new HighlightAnnotation { Author = "Ann" });
        file.Pages[3] = [new HighlightAnnotation { Author = "Bob" }];

        var filtered = AnnotationFilter.ByAuthor(file, ["Bob"], null);

        Assert.Equal([3], filtered.Pages.Keys);
    }

    [Fact]
    public void Since_Uses_Modified_Then_Created_And_Counts_Undated()
    {
        var file = File(
            new HighlightAnnotation { Contents = "old", CreatedUtc = Sept1.AddDays(-10) },
            new HighlightAnnotation { Contents = "edited", CreatedUtc = Sept1.AddDays(-10), ModifiedUtc = Sept1.AddDays(2) },
            new HighlightAnnotation { Contents = "new", CreatedUtc = Sept1 },
            new HighlightAnnotation { Contents = "stale edit", CreatedUtc = Sept1.AddDays(5), ModifiedUtc = Sept1.AddDays(-1) },
            new HighlightAnnotation { Contents = "undated" });

        var filtered = AnnotationFilter.Since(file, Sept1, out var undated);

        Assert.Equal(["edited", "new"], Contents(filtered));
        Assert.Equal(1, undated);
    }

    [Theory]
    [InlineData("2", new[] { 1 })]
    [InlineData("1,3-4", new[] { 0, 2, 3 })]
    [InlineData("4-", new[] { 3, 4 })]
    [InlineData(" 2 - 3 ,", new[] { 1, 2 })]
    [InlineData("5-2147483647", new[] { 4 })]
    [InlineData("99", new int[0])]
    [InlineData("3-1", new int[0])]
    public void ByPages_Keeps_The_Pages_In_Range(string pages, int[] expected)
    {
        var file = new AnnotationFile { SourcePdf = "doc.pdf" };
        for (int i = 0; i < 5; i++) file.Pages[i] = [new HighlightAnnotation()];

        var ranges = AnnotationFilter.ParsePages(pages, out var invalid);

        Assert.Null(invalid);
        Assert.Equal(expected, AnnotationFilter.ByPages(file, ranges!).Pages.Keys.Order());
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("1,x-y,3", "x-y")]
    [InlineData("1-z", "1-z")]
    [InlineData("-5", "-5")]
    [InlineData("99999999999", "99999999999")]
    public void ParsePages_Names_The_Part_It_Cannot_Read(string pages, string expected)
    {
        Assert.Null(AnnotationFilter.ParsePages(pages, out var invalid));
        Assert.Equal(expected, invalid);
    }
}

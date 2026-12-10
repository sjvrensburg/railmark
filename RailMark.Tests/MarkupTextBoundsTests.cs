using RailMark.Services;
using RailReader.Core.Models;
using RailReader.Core.Services;

namespace RailMark.Tests;

public class MarkupTextBoundsTests
{
    /// <summary>
    /// Two lines of 5pt-wide glyphs set 10pt on 11pt leading, the first ending in a lowered
    /// subscript that hangs over the start of the second — the shape of a journal page (#90).
    /// Line 1: "state h" + "t1" (subscript, 3pt lower, shorter). Line 2: "a fresh input".
    /// </summary>
    private static PageText TightPage()
    {
        var text = "state ht1\na fresh input";
        var boxes = new List<CharBox>();
        // Line 1 glyphs: top 100, bottom 107 (x-height) / 100–109 for tall letters.
        for (int i = 0; i < 7; i++)
            boxes.Add(new CharBox(i, 100 + i * 5f, 102, 105 + i * 5f, 109));
        // Subscript "t1": lowered 3pt and smaller — its foot reaches 112, its middle 109.5.
        boxes.Add(new CharBox(7, 135, 107, 139, 112));
        boxes.Add(new CharBox(8, 139, 107, 143, 112));
        // Line 2: 11pt lower, starting under the subscript.
        for (int i = 0; i < 13; i++)
            boxes.Add(new CharBox(10 + i, 130 + i * 5f, 113, 135 + i * 5f, 120));
        return new PageText(text, boxes);
    }

    // The band MarkupPlanService writes under line 2: 15% of 7pt is under the 2pt floor.
    private static HighlightRect Band => new(130, 118, 65, 2);

    [Fact]
    public void Underline_Band_Reads_Only_The_Line_It_Sits_On()
    {
        var page = TightPage();
        var (x0, y0, x1, y1) = MarkupTextBounds.For(new UnderlineAnnotation { Rects = [Band] }, Band, page.CharBoxes);

        Assert.Equal(113f, y0);
        Assert.Equal(120f, y1);
        Assert.Equal("a fresh input", page.ExtractTextInRect(x0, y0, x1, y1));
    }

    [Fact]
    public void Inverting_The_Floored_Band_Alone_Would_Reach_The_Subscript_Above()
    {
        // The regression's mechanism: 2pt / 0.15 = 13.3pt above the band's foot covers the
        // subscript's midpoint (109.5) as well as line 2.
        var page = TightPage();
        Assert.Equal("t1", page.ExtractTextInRect(130, 120 - 2 / 0.15f, 195, 112)?.Trim());
    }

    [Fact]
    public void Squiggly_Is_Treated_Like_An_Underline()
    {
        var page = TightPage();
        var (x0, y0, x1, y1) = MarkupTextBounds.For(new SquigglyAnnotation { Rects = [Band] }, Band, page.CharBoxes);
        Assert.Equal("a fresh input", page.ExtractTextInRect(x0, y0, x1, y1));
    }

    [Fact]
    public void Full_Height_Underline_From_Another_Writer_Stays_On_Its_Line()
    {
        // An underline rect spanning the glyphs (as other writers produce): H / 0.15 would reach
        // seven lines up.
        var page = TightPage();
        var rect = new HighlightRect(130, 113, 65, 7);
        var (x0, y0, x1, y1) = MarkupTextBounds.For(new UnderlineAnnotation { Rects = [rect] }, rect, page.CharBoxes);
        Assert.Equal("a fresh input", page.ExtractTextInRect(x0, y0, x1, y1));
    }

    [Fact]
    public void Highlight_Rect_Is_Used_As_Is()
    {
        var rect = new HighlightRect(130, 113, 65, 7);
        Assert.Equal((130f, 113f, 195f, 120f),
            MarkupTextBounds.For(new HighlightAnnotation { Rects = [rect] }, rect, TightPage().CharBoxes));
    }

    [Fact]
    public void Without_Glyphs_The_Band_Is_Grown_By_Its_Inverse()
    {
        var (_, y0, _, y1) = MarkupTextBounds.For(new UnderlineAnnotation { Rects = [Band] }, Band, []);
        Assert.Equal(120f - 2f / 0.15f, y0, 3);
        Assert.Equal(120f, y1);
    }

    [Fact]
    public void FirstCharIndexIn_Starts_At_The_Underlined_Line()
    {
        var page = TightPage();
        var bounds = MarkupTextBounds.For(new UnderlineAnnotation { Rects = [Band] }, Band, page.CharBoxes);
        Assert.Equal(10, MarkupTextBounds.FirstCharIndexIn(page, bounds));
    }

    // --- TextLocator.ResolveHeading (#89) ---

    private static string At(string text, (int CharStart, int CharLength)? r)
        => text.Substring(r!.Value.CharStart, r.Value.CharLength);

    [Fact]
    public void ResolveHeading_Skips_A_Body_Mention_Before_The_Heading()
    {
        var text = "In this work we propose a model architecture eschewing recurrence.\n" +
                   "2 Background\nMore text here.\n3 Model Architecture\nMost models have";
        var r = TextLocator.ResolveHeading(text, "Model Architecture");
        Assert.Equal(text.IndexOf("Model Architecture", StringComparison.Ordinal), r!.Value.CharStart);
    }

    [Theory]
    [InlineData("3.2 ")]
    [InlineData("A.1 ")]
    [InlineData("IV. ")]
    [InlineData("Chapter 4 ")]
    [InlineData("")]
    public void ResolveHeading_Allows_Section_Numbering_Before_The_Title(string number)
    {
        var text = "the results are discussed below, and\n" + number + "Results\nbody";
        var r = TextLocator.ResolveHeading(text, "Results");
        Assert.Equal(text.LastIndexOf("Results", StringComparison.Ordinal), r!.Value.CharStart);
    }

    [Fact]
    public void ResolveHeading_Prefers_Matching_Case_Among_Own_Line_Matches()
    {
        var text = "methods\nsomething\nMethods\nbody";
        var r = TextLocator.ResolveHeading(text, "Methods");
        Assert.Equal("Methods", At(text, r));
        Assert.Equal(text.IndexOf("Methods", StringComparison.Ordinal), r!.Value.CharStart);
    }

    [Fact]
    public void ResolveHeading_Finds_A_Heading_Wrapped_Over_Two_Lines()
    {
        var text = "a note on long titles here\n4 A Rather Long Heading\nThat Wraps\nbody text";
        var r = TextLocator.ResolveHeading(text, "A Rather Long Heading That Wraps");
        Assert.Equal(text.IndexOf("A Rather", StringComparison.Ordinal), r!.Value.CharStart);
    }

    [Fact]
    public void ResolveHeading_Falls_Back_To_The_First_Match()
    {
        // A run-in heading shares its line with body text: no match stands alone.
        var text = "Results are mixed. Results. The rest of the paragraph.";
        var r = TextLocator.ResolveHeading(text, "Results");
        Assert.Equal(0, r!.Value.CharStart);
    }

    [Fact]
    public void ResolveHeading_Not_Found_Returns_Null()
        => Assert.Null(TextLocator.ResolveHeading("nothing relevant", "Discussion"));
}

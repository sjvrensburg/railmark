using RailReader.Core.Models;
using RailReader.Core.Services;

namespace RailMark.Services;

/// <summary>
/// The rectangle to read a text-markup annotation's text from, per rect of the annotation.
/// </summary>
internal static class MarkupTextBounds
{
    /// <summary>
    /// For a highlight or strikeout the rect itself. An underline or squiggly is only a thin band
    /// at the foot of its line (<see cref="MarkupPlanService"/> writes 15% of the glyph height,
    /// floored at 2pt; other writers vary), so on its own it covers no glyph midpoints.
    ///
    /// The text it marks is the line sitting on the band: of the glyphs above the band's bottom
    /// edge and across its width, the one whose foot is nearest that edge seeds the line, and
    /// the line is every glyph vertically overlapping the seed. The probe runs from the top of
    /// that line to the band's bottom. Inverting the 15% alone overshoots whenever the floor
    /// applied — any font under about 13pt — and reached the subscripts and descenders of the
    /// line above (#90).
    /// </summary>
    internal static (float X0, float Y0, float X1, float Y1) For(
        TextMarkupAnnotation markup, HighlightRect r, IReadOnlyList<CharBox> boxes)
    {
        float x0 = r.X, x1 = r.X + r.W, top = r.Y, bottom = r.Y + r.H;
        if (markup is not (UnderlineAnnotation or SquigglyAnnotation))
            return (x0, top, x1, bottom);

        // How far above the band its line can reach: the inverse of MarkupPlanService's band,
        // which is never too short, and at least the rect itself for a writer whose underline
        // rect already spans the glyphs.
        var reach = MathF.Max(r.H / 0.15f, r.H);
        var fallback = (x0, bottom - reach, x1, bottom);

        const float Slack = 0.5f;
        var candidates = boxes
            .Where(b => b.Right > b.Left && b.Bottom > b.Top)
            .Where(b => (b.Left + b.Right) / 2f is var mid && mid >= x0 && mid <= x1)
            .Where(b => b.Bottom <= bottom + Slack && b.Bottom >= bottom - reach)
            .ToList();
        if (candidates.Count == 0) return fallback;

        var seed = candidates.MinBy(b => bottom - b.Bottom);
        var line = candidates
            .Where(b => MathF.Min(b.Bottom, seed.Bottom) - MathF.Max(b.Top, seed.Top)
                        >= 0.5f * MathF.Min(b.Bottom - b.Top, seed.Bottom - seed.Top))
            .ToList();
        return (x0, line.Min(b => b.Top), x1, MathF.Max(bottom, line.Max(b => b.Bottom)));
    }

    /// <summary>
    /// The lowest text index among the characters whose midpoint falls inside the rect — the same
    /// inclusion rule PageText.ExtractTextInRect uses — or null when the rect covers no characters.
    /// </summary>
    internal static int? FirstCharIndexIn(PageText pageText, (float X0, float Y0, float X1, float Y1) rect)
    {
        int? first = null;
        foreach (var box in pageText.CharBoxes)
        {
            var midX = (box.Left + box.Right) / 2f;
            var midY = (box.Top + box.Bottom) / 2f;
            if (midX < rect.X0 || midX > rect.X1 || midY < rect.Y0 || midY > rect.Y1) continue;
            if (first is null || box.Index < first) first = box.Index;
        }
        return first;
    }
}

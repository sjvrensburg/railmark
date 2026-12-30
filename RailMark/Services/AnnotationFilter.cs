using RailReader.Core.Models;

namespace RailMark.Services;

/// <summary>Narrows an <see cref="AnnotationFile"/> to the annotations annotation mode reports.</summary>
internal static class AnnotationFilter
{
    /// <summary>
    /// Keeps the annotations matching <paramref name="predicate"/>, dropping pages left empty.
    /// </summary>
    public static AnnotationFile Where(AnnotationFile src, Func<Annotation, bool> predicate)
    {
        var dst = new AnnotationFile
        {
            Version = src.Version, SourcePdf = src.SourcePdf,
            SourcePdfPath = src.SourcePdfPath, Bookmarks = src.Bookmarks,
        };
        foreach (var (k, v) in src.Pages)
        {
            var filtered = v.Where(predicate).ToList();
            if (filtered.Count > 0) dst.Pages[k] = filtered;
        }
        return dst;
    }

    /// <summary>
    /// Parses a <c>--pages</c> value: 1-based pages and ranges, comma-separated, where <c>5-</c> runs
    /// to the end of the document. Returns null, with the offending part in
    /// <paramref name="invalid"/>, when a part is not a page or range. Page numbers outside the
    /// document are allowed; they match nothing.
    /// </summary>
    public static List<(int First, int Last)>? ParsePages(string pages, out string? invalid)
    {
        var ranges = new List<(int First, int Last)>();
        foreach (var part in pages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bounds = part.Split('-', 2, StringSplitOptions.TrimEntries);
            int last = int.MaxValue;
            if (!int.TryParse(bounds[0], out int first)
                || (bounds.Length == 2 && bounds[1].Length > 0 && !int.TryParse(bounds[1], out last)))
            {
                invalid = part;
                return null;
            }
            ranges.Add((first, bounds.Length == 1 ? first : last));
        }
        invalid = null;
        return ranges;
    }

    /// <summary>Keeps the pages inside any of the 1-based <paramref name="ranges"/>.</summary>
    public static AnnotationFile ByPages(AnnotationFile src, IReadOnlyList<(int First, int Last)> ranges)
    {
        var dst = new AnnotationFile
        {
            Version = src.Version, SourcePdf = src.SourcePdf,
            SourcePdfPath = src.SourcePdfPath, Bookmarks = src.Bookmarks,
        };
        foreach (var (pageIdx, annotations) in src.Pages) // keys are 0-based
            if (ranges.Any(r => pageIdx + 1 >= r.First && pageIdx + 1 <= r.Last))
                dst.Pages[pageIdx] = annotations;
        return dst;
    }

    /// <summary>
    /// Keeps annotations by any of <paramref name="include"/> (when given) and none of
    /// <paramref name="exclude"/>. Names compare case-insensitively: this only narrows what is
    /// reported. An annotation with no author never matches an include list, and is never excluded.
    /// </summary>
    public static AnnotationFile ByAuthor(AnnotationFile src, IEnumerable<string>? include, IEnumerable<string>? exclude)
    {
        var included = include is null ? null : new HashSet<string>(include, StringComparer.OrdinalIgnoreCase);
        var excluded = exclude is null ? null : new HashSet<string>(exclude, StringComparer.OrdinalIgnoreCase);
        return Where(src, a =>
            (included is null || (a.Author != null && included.Contains(a.Author)))
            && (excluded is null || a.Author is null || !excluded.Contains(a.Author)));
    }

    /// <summary>
    /// Keeps annotations changed on or after <paramref name="since"/> — last modified, or created
    /// when there is no modification date. An annotation with neither can't be shown to be recent,
    /// so it is dropped and counted in <paramref name="undated"/>.
    /// </summary>
    public static AnnotationFile Since(AnnotationFile src, DateTimeOffset since, out int undated)
    {
        undated = src.Pages.Values.Sum(p => p.Count(a => LastChanged(a) is null));
        return Where(src, a => LastChanged(a) >= since);
    }

    private static DateTimeOffset? LastChanged(Annotation a) => a.ModifiedUtc ?? a.CreatedUtc;
}

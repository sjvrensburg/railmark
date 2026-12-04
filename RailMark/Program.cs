using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using RailReader.Core.Models;
using RailReader.Core.Services;
using RailReader.Export;
using RailReader.Renderer.Skia;
using RailMark.Models;
using RailMark.Services;
using RailMark.Services.Docx;

if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
{
    PrintUsage();
    return 0;
}

if (args.Contains("--version"))
{
    Console.WriteLine($"railmark {System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}");
    return 0;
}

// Parse arguments
string? pdfPath = null;
string? outputPath = null;
bool includeImages = false;
string? pagesArg = null;
string? colorArg = null;
bool exportMode = false;
bool noVlm = false;
string? vlmEndpoint = null;
string? vlmModel = null;
string? vlmApiKey = null;
VlmProvider? vlmProvider = null;
string? markupPlanPath = null;
bool dryRun = false;
bool inPlace = false;
string? replaceAuthor = null;
bool replaceUnauthored = false;
float? opacityArg = null;
var removeIds = new List<string>();
bool jsonFormat = false;
string? authorArg = null;
string? excludeAuthorArg = null;
string? sinceArg = null;
AcceleratorPreference accelerator = AcceleratorPreference.Cpu;
bool rectify = false;
string? rectifyMode = null;
string? layoutModelArg = null;
LayoutModelArchitecture? layoutArchitecture = null;
bool fromDocx = false;
string? sofficePath = null;
string? keepBaseDocx = null;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "-o" when i + 1 < args.Length:
            outputPath = args[++i];
            break;
        case "--images":
            includeImages = true;
            break;
        case "--pages" when i + 1 < args.Length:
            pagesArg = args[++i];
            break;
        case "--color" when i + 1 < args.Length:
            colorArg = args[++i];
            break;
        case "--export":
            exportMode = true;
            break;
        case "--rectify":
            rectify = true;
            break;
        case "--rectify=turns":
            rectify = true;
            rectifyMode = "turns";
            break;
        case "--layout-model" when i + 1 >= args.Length:
            Console.Error.WriteLine("Error: --layout-model needs a value (v4, v3, heron or pps)");
            return 1;
        case string r when r.StartsWith("--rectify=", StringComparison.Ordinal):
            Console.Error.WriteLine($"Error: Unknown --rectify value: {r["--rectify=".Length..]} (expected --rectify or --rectify=turns)");
            return 1;
        case "--layout-model" when i + 1 < args.Length:
            layoutModelArg = args[++i];
            layoutArchitecture = layoutModelArg.ToLowerInvariant() switch
            {
                "v4" => LayoutModelArchitecture.PPDocLayoutV4,
                "v3" => LayoutModelArchitecture.PPDocLayoutV3,
                "heron" => LayoutModelArchitecture.Heron,
                "pps" => LayoutModelArchitecture.PPDocLayoutS,
                _ => null,
            };
            if (layoutArchitecture == null)
            {
                Console.Error.WriteLine($"Error: Unknown --layout-model value: {layoutModelArg} (expected v4, v3, heron or pps)");
                return 1;
            }
            break;
        case "--no-vlm":
            noVlm = true;
            break;
        case "--vlm-endpoint" when i + 1 < args.Length:
            vlmEndpoint = args[++i];
            break;
        case "--vlm-model" when i + 1 < args.Length:
            vlmModel = args[++i];
            break;
        case "--vlm-api-key" when i + 1 < args.Length:
            vlmApiKey = args[++i];
            break;
        case "--vlm-provider" when i + 1 < args.Length:
            if (!VlmOptions.TryParseProvider(args[++i], out var parsedProvider))
            {
                Console.Error.WriteLine($"Error: Unknown --vlm-provider value: {args[i]} (expected openai or anthropic)");
                return 1;
            }
            vlmProvider = parsedProvider;
            break;
        case "--apply-markup" when i + 1 < args.Length:
            markupPlanPath = args[++i];
            break;
        case "--from-docx":
            fromDocx = true;
            break;
        case "--soffice" when i + 1 < args.Length:
            sofficePath = args[++i];
            break;
        case "--keep-base-docx" when i + 1 < args.Length:
            keepBaseDocx = args[++i];
            break;
        case "--dry-run":
            dryRun = true;
            break;
        case "--in-place":
            inPlace = true;
            break;
        case "--format" when i + 1 < args.Length:
            var formatArg = args[++i];
            switch (formatArg.ToLowerInvariant())
            {
                case "json": jsonFormat = true; break;
                case "markdown" or "md": jsonFormat = false; break;
                default:
                    Console.Error.WriteLine($"Error: Unknown --format value: {formatArg} (expected markdown or json)");
                    return 1;
            }
            break;
        case "--author" when i + 1 < args.Length:
            authorArg = args[++i];
            break;
        case "--exclude-author" when i + 1 < args.Length:
            excludeAuthorArg = args[++i];
            break;
        case "--since" when i + 1 < args.Length:
            sinceArg = args[++i];
            break;
        case "--replace-author" when i + 1 < args.Length:
            replaceAuthor = args[++i];
            break;
        case "--opacity" when i + 1 < args.Length:
            if (!float.TryParse(args[++i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedOpacity)
                || !(parsedOpacity > 0f && parsedOpacity <= 1f))
            {
                Console.Error.WriteLine($"Error: Invalid --opacity value: {args[i]} (expected above 0 and at most 1)");
                return 1;
            }
            opacityArg = parsedOpacity;
            break;
        case "--replace-unauthored":
            replaceUnauthored = true;
            break;
        case "--remove-ids" when i + 1 < args.Length:
            removeIds.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            break;
        case "--accelerator" when i + 1 < args.Length:
            var acceleratorArg = args[++i];
            switch (acceleratorArg.ToLowerInvariant())
            {
                case "gpu": accelerator = AcceleratorPreference.Gpu; break;
                case "cpu": accelerator = AcceleratorPreference.Cpu; break;
                default:
                    Console.Error.WriteLine($"Error: Unknown --accelerator value: {acceleratorArg} (expected cpu or gpu)");
                    return 1;
            }
            break;
        default:
            if (!args[i].StartsWith('-'))
                pdfPath = args[i];
            break;
    }
}

if (string.IsNullOrWhiteSpace(pdfPath))
{
    Console.Error.WriteLine(fromDocx ? "Error: No .docx path specified." : "Error: No PDF path specified.");
    PrintUsage();
    return 1;
}

if (!File.Exists(pdfPath))
{
    Console.Error.WriteLine($"Error: File not found: {pdfPath}");
    return 1;
}

bool stdoutMode = outputPath == "-";

if (fromDocx && (exportMode || markupPlanPath != null || colorArg != null || includeImages || pagesArg != null
                 || jsonFormat || inPlace || dryRun || (authorArg ?? excludeAuthorArg ?? sinceArg) != null))
{
    Console.Error.WriteLine("Error: --from-docx takes only -o, --soffice and --keep-base-docx.");
    return 1;
}
if (!fromDocx && (sofficePath != null || keepBaseDocx != null))
{
    Console.Error.WriteLine("Error: --soffice and --keep-base-docx are only valid with --from-docx.");
    return 1;
}
if (fromDocx && stdoutMode)
{
    Console.Error.WriteLine("Error: -o - (stdout) is not supported with --from-docx; PDF output must be a file.");
    return 1;
}
if (stdoutMode && includeImages)
{
    Console.Error.WriteLine("Error: --images is not compatible with -o - (stdout output).");
    return 1;
}

if (!exportMode && (rectify || layoutArchitecture != null))
{
    Console.Error.WriteLine("Error: --rectify and --layout-model only apply with --export.");
    return 1;
}
if (exportMode && (colorArg != null || includeImages))
{
    Console.Error.WriteLine("Error: --export cannot be combined with --color or --images.");
    return 1;
}

if (markupPlanPath != null && (exportMode || colorArg != null || includeImages || pagesArg != null))
{
    Console.Error.WriteLine("Error: --apply-markup cannot be combined with --export, --color, --images, or --pages.");
    return 1;
}

if (jsonFormat && (exportMode || markupPlanPath != null))
{
    Console.Error.WriteLine("Error: --format json applies to annotation extraction only; it cannot be combined with --export or --apply-markup.");
    return 1;
}

if ((authorArg ?? excludeAuthorArg ?? sinceArg) != null && (exportMode || markupPlanPath != null))
{
    Console.Error.WriteLine("Error: --author, --exclude-author and --since apply to annotation extraction only.");
    return 1;
}

DateTimeOffset? since = null;
if (sinceArg != null)
{
    if (!DateTimeOffset.TryParse(sinceArg, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsedSince))
    {
        Console.Error.WriteLine($"Error: Invalid --since date: {sinceArg} (expected e.g. 2026-09-01 or 2026-09-01T14:30)");
        return 1;
    }
    since = parsedSince;
}

if (dryRun && markupPlanPath == null)
{
    Console.Error.WriteLine("Error: --dry-run is only valid with --apply-markup.");
    return 1;
}

if (inPlace && markupPlanPath == null)
{
    Console.Error.WriteLine("Error: --in-place is only valid with --apply-markup.");
    return 1;
}

if ((replaceAuthor != null || replaceUnauthored || removeIds.Count > 0) && markupPlanPath == null)
{
    Console.Error.WriteLine("Error: --replace-author, --replace-unauthored and --remove-ids are only valid with --apply-markup.");
    return 1;
}

if (opacityArg != null && markupPlanPath == null)
{
    Console.Error.WriteLine("Error: --opacity is only valid with --apply-markup.");
    return 1;
}

if (inPlace && outputPath != null)
{
    Console.Error.WriteLine("Error: --in-place cannot be combined with -o.");
    return 1;
}

HashSet<string>? colorFilter = null;
if (colorArg != null)
{
    colorFilter = ParseColorFilter(colorArg);
    if (colorFilter == null || colorFilter.Count == 0)
    {
        Console.Error.WriteLine($"Error: Invalid colour filter: {colorArg}");
        return 1;
    }
}

if (!stdoutMode && markupPlanPath == null && !fromDocx)
    outputPath ??= exportMode
        ? Path.ChangeExtension(pdfPath, null) + "-export.md"
        : Path.ChangeExtension(pdfPath, null) + (jsonFormat ? "-annotations.json" : "-annotations.md");

// Initialise PDFium native library
PdfiumResolver.Initialize();
var factory = new SkiaPdfServiceFactory();

// Name the sidecar (signed or read-only PDFs) the way RailReader2 does, or the two tools read and
// write different files.
AnnotationService.Default.DocumentKeyResolver = DocumentIdentity.ReadOnlyResolver;
AnnotationService.Default.OnResolverFailure = (path, ex) =>
    Console.Error.WriteLine($"Warning: {path} — could not identify the document for its annotation sidecar: {ex.Message}");

// --- From-docx mode: render a Word document's original text, with its review as PDF annotations ---
if (fromDocx)
    return DocxImport.Run(pdfPath, outputPath ?? Path.ChangeExtension(pdfPath, ".pdf"), sofficePath, keepBaseDocx, factory);

// --- Apply-markup mode: write AI-authored PDF markup from a JSON plan ---
if (markupPlanPath != null)
{
    bool planFromStdin = markupPlanPath == "-";
    if (!planFromStdin && !File.Exists(markupPlanPath))
    {
        Console.Error.WriteLine($"Error: Markup plan not found: {markupPlanPath}");
        return 1;
    }

    MarkupPlan plan;
    try
    {
        var planJson = planFromStdin
            ? await Console.In.ReadToEndAsync()
            : await File.ReadAllTextAsync(markupPlanPath);
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };
        plan = JsonSerializer.Deserialize<MarkupPlan>(planJson, jsonOptions)
            ?? throw new JsonException("Plan deserialized to null.");
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"Error: Invalid markup plan JSON: {ex.Message}");
        return 1;
    }

    if (outputPath == "-")
    {
        Console.Error.WriteLine("Error: -o - (stdout) is not supported with --apply-markup; PDF output must be a file.");
        return 1;
    }

    string markupOutputPath = inPlace
        ? pdfPath
        : outputPath ?? Path.ChangeExtension(pdfPath, null) + "-marked.pdf";

    var markupPdf = factory.CreatePdfService(pdfPath);
    var markupTextService = new PdfTextService();

    AnnotationFile? existing;
    try
    {
        existing = CompositeAnnotationStore.Default.Load(pdfPath);
        if (existing is not null) ReplyMarkup.LinkReplies(existing);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: Failed to load existing annotations: {ex.Message}");
        return 1;
    }

    (AnnotationFile, MarkupPlanApplyResult) ResolvePlan(AnnotationFile? existingAnnotations, bool carets)
        => MarkupPlanService.Resolve(
            plan, markupPdf, markupTextService, existingAnnotations, includeContext: dryRun, replaceAuthor: replaceAuthor,
            replaceUnauthored: replaceUnauthored, removeIds: removeIds,
            defaultOpacity: opacityArg, carets: carets);
    var (annotationFileToSave, applyResult) = ResolvePlan(existing, carets: true);

    if (replaceAuthor != null || replaceUnauthored || removeIds.Count > 0)
    {
        var what = string.Join(", ", new[]
        {
            replaceAuthor is { Length: > 0 } ? $"by \"{replaceAuthor}\"" : null,
            replaceAuthor is { Length: 0 } || replaceUnauthored ? "with no author" : null,
            removeIds.Count > 0 ? "named by --remove-ids" : null,
        }.Where(t => t != null));
        Console.Error.WriteLine(
            $"{(dryRun ? "Would remove" : "Removed")} {applyResult.Removed} earlier annotation(s) {what}.");
        foreach (var id in applyResult.MissingIds)
            Console.Error.WriteLine($"Warning: --remove-ids: no annotation with id {id}.");
    }

    if (!dryRun)
    {
        if (markupOutputPath != pdfPath)
            File.Copy(pdfPath, markupOutputPath, overwrite: true);

        CompositeAnnotationStore.Default.OnSidecarFallback = (path, reason) =>
            Console.Error.WriteLine($"Warning: {path} — falling back to sidecar storage ({reason}).");

        // A replacement is a caret plus a strikeout, but the writer can't create a caret in every
        // PDF (RC4/AES-128 encryption): one it couldn't write keeps its RailReader source. Then the
        // run is redone from the original bytes with the single tagged strikeout instead.
        bool HasUnwrittenCaret(AnnotationFile f) => f.Pages.Values.SelectMany(l => l)
            .Any(a => a is CaretAnnotation { Source: AnnotationSource.RailReader });
        bool wantsCarets = HasUnwrittenCaret(annotationFileToSave);
        var originalBytes = wantsCarets && inPlace ? File.ReadAllBytes(pdfPath) : null;

        bool saved;
        try
        {
            saved = CompositeAnnotationStore.Default.Save(markupOutputPath, annotationFileToSave);
            if (saved && wantsCarets
                && CompositeAnnotationStore.Default.GetSidecarFallbackReason(markupOutputPath) is null
                && HasUnwrittenCaret(annotationFileToSave))
            {
                Console.Error.WriteLine(
                    "Warning: this PDF can't hold the caret of a native replacement (usually encryption older "
                    + "than AES-256); replacements are written as one strikeout tagged \"Replace with: …\" instead.");
                if (originalBytes is not null) File.WriteAllBytes(pdfPath, originalBytes);
                else File.Copy(pdfPath, markupOutputPath, overwrite: true);
                existing = CompositeAnnotationStore.Default.Load(pdfPath);
                if (existing is not null) ReplyMarkup.LinkReplies(existing);
                (annotationFileToSave, applyResult) = ResolvePlan(existing, carets: false);
                saved = CompositeAnnotationStore.Default.Save(markupOutputPath, annotationFileToSave);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: Failed to write annotations: {ex.Message}");
            return 1;
        }

        if (!saved)
        {
            Console.Error.WriteLine("Error: Failed to write annotations.");
            return 1;
        }

        Console.Error.WriteLine($"Written to: {markupOutputPath}");
    }

    var reportOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };
    Console.Write(JsonSerializer.Serialize(applyResult.Entries, reportOptions));

    int succeeded = applyResult.Entries.Count(e => e.Success);
    var actions = string.Join(", ", new[] { MarkupPlanService.ActionAdded, MarkupPlanService.ActionUnchanged, MarkupPlanService.ActionUpdated }
        .Select(a => (a, n: applyResult.Entries.Count(e => e.Action == a)))
        .Where(t => t.n > 0)
        .Select(t => $"{t.n} {t.a}"));
    Console.Error.WriteLine(
        $"Applied {succeeded}/{applyResult.Entries.Count} markup entries"
        + (actions.Length > 0 ? $" ({actions})" : "")
        + (dryRun ? " — dry run, nothing written." : "."));
    foreach (var failed in applyResult.Entries.Where(e => !e.Success))
    {
        Console.Error.WriteLine($"  FAILED page {failed.Page}: {Describe(failed)} — {failed.Error}");
    }
    foreach (var warned in applyResult.Entries.Where(e => e.Warning != null))
    {
        Console.Error.WriteLine($"  WARNING page {warned.Page}: {Describe(warned)} — {warned.Warning}");
    }

    return applyResult.AllSucceeded ? 0 : 2;
}

// --- Export mode: delegate entirely to RailReader.Export pipeline ---
if (exportMode)
{
    VlmEndpointConfig? vlmConfig = null;
    if (!noVlm)
    {
        (vlmConfig, var vlmError) = VlmOptions.Build(vlmProvider, vlmEndpoint, vlmModel, vlmApiKey);
        if (vlmError != null)
        {
            Console.Error.WriteLine($"Error: {vlmError}. Pass --no-vlm to export without a VLM.");
            return 1;
        }
    }

    Console.Error.WriteLine($"Exporting: {Path.GetFileName(pdfPath)}");
    if (vlmConfig != null)
        Console.Error.WriteLine($"  VLM: {vlmConfig.Model} ({(vlmConfig.Provider == VlmProvider.Anthropic ? "anthropic" : "openai")})");

    var exportOptions = new MarkdownExportOptions
    {
        EnableVlm = !noVlm,
        IncludeAnnotations = true,
        InsertPageBreaks = true,
        PageRange = pagesArg,
        VlmEndpoint = vlmConfig,
        Accelerator = accelerator,
        LayoutArchitecture = layoutArchitecture,
        RectifyPages = rectify,
        RectificationGate = rectifyMode == "turns" ? RectificationGate.QuarterTurnsOnly : RectificationGate.Default,
    };
    if (rectify && layoutArchitecture != LayoutModelArchitecture.PPDocLayoutV4)
        Console.Error.WriteLine("Note: --rectify only has an effect with the PP-DocLayoutV4 layout model" +
            (layoutArchitecture == null ? "; without --layout-model v4, export uses whichever model it finds first." : "."));

    var exporter = new MarkdownExportService(factory, new StderrLogger(Console.Error));
    var progress = new ExportProgressReporter(Console.Error);

    try
    {
        if (stdoutMode)
        {
            await exporter.ExportAsync(pdfPath, Console.Out, exportOptions, progress: progress);
        }
        else
        {
            using var sw = new StreamWriter(outputPath!, append: false, System.Text.Encoding.UTF8);
            await exporter.ExportAsync(pdfPath, sw, exportOptions, progress: progress);
            Console.Error.WriteLine($"Written to: {outputPath}");
        }
    }
    catch (Exception ex)
    {
        // Per-page failures are already caught and inlined by MarkdownExportService, so
        // reaching here means the export aborted outright (e.g. bad --pages range) rather than
        // silently truncating — surface it clearly instead of a raw stack trace and a
        // misleading exit code 0.
        Console.Error.WriteLine($"Error: Export failed: {ex.Message}");
        return 1;
    }
    // Core has already logged each failed VLM block and a summary; blocks that fell back are in
    // the output as plain text, so the export is written but incomplete.
    return progress.Last is { HasVlmFailures: true } ? 2 : 0;
}

// --- Annotations mode ---
Console.Error.WriteLine($"Extracting annotations from: {Path.GetFileName(pdfPath)}");

AnnotationFile? annotationFile;
try
{
    annotationFile = CompositeAnnotationStore.Default.Load(pdfPath);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: Failed to load annotations: {ex.Message}");
    return 1;
}

if (annotationFile == null || !annotationFile.Pages.Any(p => p.Value.Count > 0))
{
    Console.Error.WriteLine("No annotations found. Nothing to export.");
    // A consumer parsing JSON should get an empty result, not nothing at all.
    if (jsonFormat) WriteOutput(EmptyJson(pdfPath));
    return 0;
}

// Apply page range filter (CLI pages are 1-based; AnnotationFile keys are 0-based)
if (pagesArg != null)
{
    int maxPage = annotationFile.Pages.Keys.Max() + 2;
    var allowed = new HashSet<int>(ParsePageRange(pagesArg, maxPage).Select(p => p - 1));
    annotationFile = FilterPages(annotationFile, (pageIdx, _) => allowed.Contains(pageIdx));
}

// Apply colour filter
if (colorFilter != null)
    annotationFile = AnnotationFilter.Where(annotationFile, a => colorFilter.Contains(NormalizeColor(a.Color)));

// Apply author and date filters
if (authorArg != null || excludeAuthorArg != null)
    annotationFile = AnnotationFilter.ByAuthor(annotationFile,
        authorArg is null ? null : SplitList(authorArg),
        excludeAuthorArg is null ? null : SplitList(excludeAuthorArg));

if (since is { } sinceDate)
{
    annotationFile = AnnotationFilter.Since(annotationFile, sinceDate, out var undated);
    if (undated > 0)
        Console.Error.WriteLine($"Note: --since excluded {undated} annotation(s) that carry no date.");
}

int totalAnnotations = annotationFile.Pages.Values.Sum(p => p.Count);
Console.Error.WriteLine($"Found {totalAnnotations} annotations across {annotationFile.Pages.Count} pages.");

if (totalAnnotations == 0)
{
    Console.Error.WriteLine("No annotations found after filtering. Nothing to export.");
    if (jsonFormat) WriteOutput(EmptyJson(pdfPath));
    return 0;
}

var pdf = factory.CreatePdfService(pdfPath);
var textService = new PdfTextService();

// Pre-extract per-page text and marked-up text from PDF character boxes. Every text-markup
// subtype (highlight, underline, strikeout, squiggly) covers text worth quoting, not just
// highlights.
var pageTexts = new Dictionary<int, string>();
var highlightTexts = new Dictionary<(int page, int annotIdx), string>();
// Where each markup starts in its page's text, so the bold-in-context line bolds the occurrence
// that was actually marked rather than the first one on the page.
var markupOffsets = new Dictionary<(int page, int annotIdx), int>();

foreach (var (pageIdx, annotations) in annotationFile.Pages)
{
    PageText? pageText = null;
    try
    {
        pageText = textService.ExtractPageText(pdf.PdfBytes, pageIdx);
        if (!string.IsNullOrEmpty(pageText.Text))
            pageTexts[pageIdx] = pageText.Text;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Warning: Could not extract text from page {pageIdx + 1}: {ex.Message}");
    }

    for (int i = 0; i < annotations.Count; i++)
    {
        if (pageText != null && annotations[i] is TextMarkupAnnotation markup && markup.Rects.Count > 0)
        {
            var parts = markup.Rects
                .Select(r =>
                {
                    var (x0, y0, x1, y1) = TextExtractionBounds(markup, r);
                    return pageText.ExtractTextInRect(x0, y0, x1, y1);
                })
                .Where(t => !string.IsNullOrEmpty(t))
                .Select(t => t!)
                .ToList();
            // Rects are per visual line. Recover what the page text actually has between them
            // rather than assuming a space — a word split across the break is joined by a
            // soft-hyphen marker, and a space there would read as "inter pretable".
            if (parts.Count > 0)
                highlightTexts[(pageIdx, i)] =
                    TextLocator.SpanCoveringParts(pageText.Text, parts) ?? string.Join(" ", parts);

            if (FirstCharIndexIn(pageText, TextExtractionBounds(markup, markup.Rects[0])) is { } offset)
                markupOffsets[(pageIdx, i)] = offset;
        }
    }
}

var headingPositions = ResolveHeadingPositions(pdf, textService, pdf.Outline, pageTexts);

// Optionally render and crop screenshots
Dictionary<(int page, int annotIdx), string>? images = null;
string? imageRelDir = null;

if (includeImages)
{
    var imageDir = Path.ChangeExtension(outputPath, null) + "-images";
    imageRelDir = Path.GetFileName(imageDir);
    Console.Error.WriteLine("Rendering screenshots...");
    images = await ScreenshotService.CropAnnotationsAsync(pdf, annotationFile, imageDir);
    Console.Error.WriteLine($"Cropped {images.Count} annotation images.");
}

var output = jsonFormat
    ? new AnnotationJsonBuilder(
        annotationFile, Path.GetFileName(pdfPath), pdf.Outline, highlightTexts, pageTexts,
        images, imageRelDir, headingPositions, markupOffsets).Build()
    : new MarkdownBuilder(
        annotationFile, Path.GetFileName(pdfPath), pdf.Outline, highlightTexts, pageTexts,
        images, imageRelDir, headingPositions, markupOffsets).Build();

WriteOutput(output);

return 0;

// --- Helpers ---

static string Describe(MarkupEntryResult entry)
{
    if (string.IsNullOrEmpty(entry.Quote))
        return entry.InReplyTo != null ? $"reply to {entry.InReplyTo}" : "(no quote)";
    return "\"" + (entry.Quote.Length > 60 ? entry.Quote[..60] + "…" : entry.Quote) + "\"";
}

void WriteOutput(string content)
{
    if (stdoutMode)
        Console.Write(content);
    else
    {
        File.WriteAllText(outputPath!, content);
        Console.Error.WriteLine($"Written to: {outputPath}");
    }
}

static string EmptyJson(string pdfPath)
    => new AnnotationJsonBuilder(new AnnotationFile(), Path.GetFileName(pdfPath), []).Build();

/// <summary>
/// The rect to pull text from for a text-markup annotation. Highlights and strikeouts are drawn
/// across the whole glyph box, so their rect is the text. Underline and squiggly rects are only a
/// thin band at the baseline (see MarkupPlanService), and extracting from that band finds no
/// characters at all — so grow it back up to the glyph box it was derived from.
/// </summary>
static (float X0, float Y0, float X1, float Y1) TextExtractionBounds(TextMarkupAnnotation markup, HighlightRect r)
{
    if (markup is not (UnderlineAnnotation or SquigglyAnnotation))
        return (r.X, r.Y, r.X + r.W, r.Y + r.H);

    // MarkupPlanService builds the band as 15% of the glyph height (floored at 2pt), so the
    // inverse recovers the glyph box, and never shrinks it when the floor was applied.
    var glyphHeight = MathF.Max(r.H / 0.15f, r.H);
    var bottom = r.Y + r.H;
    return (r.X, bottom - glyphHeight, r.X + r.W, bottom);
}

/// <summary>
/// The lowest text index among the characters whose midpoint falls inside the rect — the same
/// inclusion rule PageText.ExtractTextInRect uses — or null when the rect covers no characters.
/// </summary>
static int? FirstCharIndexIn(PageText pageText, (float X0, float Y0, float X1, float Y1) rect)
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

/// <summary>
/// Locates each outline entry's title in its own page's text so annotations can be filed under
/// the heading that actually precedes them, rather than under whichever heading happens to come
/// first on the page. Headings whose title cannot be found (renumbered bookmarks, headings drawn
/// as images) are simply omitted — MarkdownBuilder falls back to page-level ordering for those.
/// </summary>
static Dictionary<string, float> ResolveHeadingPositions(
    IPdfService pdf,
    IPdfTextService textService,
    List<OutlineEntry> outline,
    Dictionary<int, string> pageTexts)
{
    var positions = new Dictionary<string, float>();

    var flattened = new List<(string key, string title, int page)>();
    void Flatten(List<OutlineEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry.Page is int page && pageTexts.ContainsKey(page))
                flattened.Add((MarkdownBuilder.HeadingKey(entry.Title, entry.Page), entry.Title, page));
            Flatten(entry.Children);
        }
    }
    Flatten(outline);

    // One batched geometry call per page, matching MarkupPlanService's approach.
    foreach (var group in flattened.GroupBy(h => h.page))
    {
        var pageText = pageTexts[group.Key];

        var resolved = new List<(string key, int start, int length)>();
        foreach (var (key, title, _) in group)
        {
            if (positions.ContainsKey(key)) continue;
            if (string.IsNullOrWhiteSpace(title)) continue;

            var range = TextLocator.ResolveQuote(pageText, title);
            if (range is not null)
                resolved.Add((key, range.Value.CharStart, range.Value.CharLength));
        }

        if (resolved.Count == 0) continue;

        try
        {
            var rectLines = textService.GetTextRangeRects(
                pdf.PdfBytes, group.Key, resolved.Select(r => (r.start, r.length)).ToList());

            for (int i = 0; i < resolved.Count && i < rectLines.Count; i++)
            {
                if (rectLines[i].Count == 0) continue;
                positions[resolved[i].key] = rectLines[i].Min(r => r.Top);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Warning: Could not locate headings on page {group.Key + 1}: {ex.Message}");
        }
    }

    return positions;
}

static AnnotationFile FilterPages(AnnotationFile src, Func<int, List<Annotation>, bool> pred)
{
    var dst = new AnnotationFile
    {
        Version = src.Version, SourcePdf = src.SourcePdf,
        SourcePdfPath = src.SourcePdfPath, Bookmarks = src.Bookmarks,
    };
    foreach (var (k, v) in src.Pages)
        if (pred(k, v)) dst.Pages[k] = v;
    return dst;
}

static string[] SplitList(string input)
    => input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

static HashSet<string>? ParseColorFilter(string input)
{
    var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        var color = NormalizeColor(part);
        if (string.IsNullOrEmpty(color)) return null;
        result.Add(color);
    }
    return result;
}

static string NormalizeColor(string color)
{
    var c = color.TrimStart('#').ToLowerInvariant();
    if (c.Length == 3) c = $"{c[0]}{c[0]}{c[1]}{c[1]}{c[2]}{c[2]}";
    return c;
}

static List<int> ParsePageRange(string range, int maxPage)
{
    var pages = new List<int>();
    foreach (var part in range.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (part.Contains('-'))
        {
            var bounds = part.Split('-', 2);
            var start = int.Parse(bounds[0]);
            var end = bounds.Length > 1 && !string.IsNullOrEmpty(bounds[1])
                ? int.Parse(bounds[1]) : maxPage;
            for (int p = start; p <= end; p++) pages.Add(p);
        }
        else
        {
            pages.Add(int.Parse(part));
        }
    }
    return pages;
}

static void PrintUsage()
{
    Console.WriteLine("""
        railmark — Convert PDFs to structured Markdown

        Usage: railmark <pdf> [options]

        Options:
          -o <path>            Output file (default: <pdf-stem>-annotations.md). Use - for stdout
          --pages <range>      Only include annotations from these pages (e.g. "1,3,5-10")
          --color <hex>        Filter by annotation colour (e.g. "#FF0000" or "ff0000,ffcc00")
          --author <names>     Only include annotations by these authors (comma-separated,
                               case-insensitive)
          --exclude-author <names>
                               Leave out annotations by these authors (e.g. "AI Reviewer" to
                               see only the human markup)
          --since <date>       Only include annotations created or last modified on or after
                               <date> (e.g. 2026-09-01 or 2026-09-01T14:30; local time unless
                               an offset is given). Annotations without a date are left out
          --images             Include cropped screenshots for rect/freehand annotations
          --format <markdown|json>
                               Annotation-mode output format (default: markdown). json emits
                               one record per annotation, shaped like a markup-plan entry
                               (default output: <pdf-stem>-annotations.json)
          --export             Export full document to Markdown (layout-aware, includes annotations)
          --no-vlm             Disable VLM transcription (with --export)
          --vlm-provider <openai|anthropic>
                               VLM API for equations, tables and figures (with --export,
                               default: openai — any OpenAI-compatible server, e.g. Ollama,
                               vLLM). anthropic uses Claude; it needs no --vlm-endpoint and
                               reads ANTHROPIC_API_KEY when --vlm-api-key is not given
          --vlm-endpoint <url> VLM endpoint URL (with --export; required for openai)
          --vlm-model <name>   VLM model name (with --export; required to enable the VLM)
          --vlm-api-key <key>  VLM API key (with --export). Prefer the environment variable
                               for anthropic: arguments are visible to other local users
          --rectify[=turns]    Straighten each block's crop before the VLM reads it (with
                               --export; skewed scans and photographed pages). Needs the
                               PP-DocLayoutV4 model (--layout-model v4). =turns only undoes
                               quarter turns and never resamples
          --layout-model <v4|v3|heron|pps>
                               Pin the layout model (with --export) instead of using the first
                               one found, for reproducible output across machines
          --accelerator <cpu|gpu>
                               Layout-model inference backend (with --export, default: cpu).
                               gpu opportunistically uses a native WebGPU execution provider
                               and falls back to cpu if no device is available.
          --apply-markup <plan.json>
                               Write PDF markup (highlight/underline/strikeout/squiggly/
                               replace/note) from a JSON markup plan (- reads it from stdin)
                               into a new PDF (default: <pdf-stem>-marked.pdf,
                               or -o <path>). The input PDF is never modified unless --in-place
                               is given. Reports per-entry results as JSON on stdout.
          --in-place           With --apply-markup, write annotations directly into the input
                               PDF instead of a copy. Cannot be combined with -o.
          --replace-author <name>
                               With --apply-markup, first remove every existing annotation
                               by <name> — to revise an earlier round of markup rather than
                               add to it. (Re-applying a plan never duplicates identical
                               markup either way.)
          --replace-unauthored With --apply-markup, first remove every existing annotation
                               that has no author (same as --replace-author "").
          --remove-ids <id,id,...>
                               With --apply-markup, first remove the annotations with these
                               ids, as reported by --format json.
          --opacity <0-1>      With --apply-markup, opacity for text markup whose entry sets
                               none (default: 0.35 for highlights, 1 for the other types).
          --dry-run            With --apply-markup, resolve and report only; do not write.
                               The report then also shows the text around each match
          --from-docx          Treat the input as a Word .docx: render its ORIGINAL text to PDF
                               (every tracked change rejected) with LibreOffice and write its
                               comments, replies and tracked changes as native PDF annotations
                               (default output: <docx-stem>.pdf, or -o <path>). Reports per-item
                               results as JSON on stdout. Needs LibreOffice (soffice)
          --soffice <path>     With --from-docx, the LibreOffice soffice binary (default:
                               $RAILMARK_SOFFICE, then PATH, then the usual install locations)
          --keep-base-docx <path>
                               With --from-docx, also save the prepared document LibreOffice
                               rendered (changes rejected, anchors added) — for diagnosis
          --version            Show the railmark version
          -h, --help           Show this help
        """);
}

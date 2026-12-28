using RailReader.Core;
using RailReader.Core.Services;

namespace RailMark.Services;

/// <summary>
/// Passes Core's warnings and errors (a document or page PDFium can't load, and <c>--export</c>'s
/// failed VLM blocks) to stderr, in every mode.
/// Debug and info are dropped: the progress lines already say what is happening.
/// </summary>
internal sealed class StderrLogger(TextWriter writer) : ILogger
{
    public void Debug(string message) { }
    public void Info(string message) { }
    public void Warn(string message) => writer.WriteLine($"  WARNING: {message}");

    public void Error(string message, Exception? ex = null) =>
        writer.WriteLine(ex is null ? $"  ERROR: {message}" : $"  ERROR: {message}: {ex.Message}");
}

/// <summary>
/// Prints each export progress report and keeps the last one, whose VLM counters are the
/// export's totals. Synchronous on purpose: <see cref="Progress{T}"/> posts to the thread pool,
/// so its final report can arrive after <c>ExportAsync</c> has returned.
/// </summary>
internal sealed class ExportProgressReporter(TextWriter writer) : IProgress<ExportProgress>
{
    private readonly object _gate = new();

    public ExportProgress? Last { get; private set; }

    public void Report(ExportProgress value)
    {
        lock (_gate)
        {
            Last = value;
            writer.WriteLine($"  {value.Status}");
        }
    }
}

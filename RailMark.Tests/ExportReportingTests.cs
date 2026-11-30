using RailMark.Services;
using RailReader.Core.Services;

namespace RailMark.Tests;

public class ExportReportingTests
{
    [Fact]
    public void ReporterPrintsEachStatusAndKeepsTheLast()
    {
        var writer = new StringWriter();
        var reporter = new ExportProgressReporter(writer);

        reporter.Report(new ExportProgress(1, 2, "Processing page 1"));
        reporter.Report(new ExportProgress(2, 2, "Complete") { VlmBlocksAttempted = 3, VlmBlocksFailed = 1 });

        Assert.Equal($"  Processing page 1{Environment.NewLine}  Complete{Environment.NewLine}", writer.ToString());
        Assert.Equal(1, reporter.Last!.VlmBlocksFailed);
        Assert.True(reporter.Last.HasVlmFailures);
    }

    [Fact]
    public void NoReportMeansNoLast() =>
        Assert.Null(new ExportProgressReporter(TextWriter.Null).Last);

    [Fact]
    public void SkippedBlocksCountAsFailures() =>
        Assert.True(new ExportProgress(1, 1, "Complete") { VlmBlocksSkipped = 4, VlmFatalError = "401" }.HasVlmFailures);

    [Fact]
    public void LoggerWritesOnlyWarningsAndErrors()
    {
        var writer = new StringWriter();
        var logger = new StderrLogger(writer);

        logger.Debug("debug");
        logger.Info("info");
        logger.Warn("block failed");
        logger.Error("page failed", new InvalidOperationException("boom"));
        logger.Error("stopping");

        Assert.Equal(
            string.Join(Environment.NewLine, "  WARNING: block failed", "  ERROR: page failed: boom", "  ERROR: stopping", ""),
            writer.ToString());
    }
}

using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using SkiaSharp;
using Xunit;

namespace HpM1132Studio.Tests;

public class StreamingPrintEngineTests
{
    private sealed class FakeDocumentSource : IDocumentSource
    {
        private readonly int _renderDelayMs;
        public string DisplayName => "fake.pdf";
        public string OriginalFilePath => @"C:\fake.pdf";
        public int PageCount { get; }
        public List<int> RenderedPages { get; } = [];
        public bool IsPageLandscape(int oneBasedPageNumber) => false;

        public FakeDocumentSource(int pageCount, int renderDelayMs = 20)
        {
            PageCount = pageCount;
            _renderDelayMs = renderDelayMs;
        }

        public async Task<SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct)
        {
            await Task.Delay(_renderDelayMs, ct);
            lock (RenderedPages) RenderedPages.Add(oneBasedPageNumber);
            return new SKBitmap(50, 50);
        }

        public void Dispose() { }
    }

    private sealed class FakePrintBackend : IPrintBackend
    {
        public List<string> PrintedJobs { get; } = [];
        public List<(DateTime Time, string Event)> Timeline { get; } = [];
        public int? FailOutOfPaperAtCallIndex { get; set; }
        private int _callCount;

        public PrinterStatusInfo GetPrinterStatus(string printerName) =>
            new(printerName, PrinterHealthState.Ready, 0, 0, "Ready");

        public Task<SheetPrintOutcome> PrintSheetAsync(
            SKBitmap sheetBitmap, PlannedSheet sheet, PrintOptions options, string jobTitle, CancellationToken ct)
        {
            int idx = _callCount++;
            if (FailOutOfPaperAtCallIndex.HasValue && idx == FailOutOfPaperAtCallIndex.Value)
            {
                FailOutOfPaperAtCallIndex = null; // Clear after firing once
                return Task.FromResult(SheetPrintOutcome.OutOfPaper);
            }

            lock (PrintedJobs)
            {
                PrintedJobs.Add(jobTitle);
                Timeline.Add((DateTime.UtcNow, $"Printed:{jobTitle}"));
            }
            return Task.FromResult(SheetPrintOutcome.Success);
        }
    }

    [Fact]
    public async Task ImmediatePrintMode_StartsPrintingBeforeAllSheetsFinishLoading()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HpM1132Tests_" + Guid.NewGuid().ToString("N"));
        var checkpoints = new CheckpointService(tempDir);
        var backend = new FakePrintBackend();
        var engine = new StreamingPrintEngine(new SheetCompositor(), backend, checkpoints);

        using var source = new FakeDocumentSource(pageCount: 5, renderDelayMs: 60);
        var plan = new SheetImpositionService().BuildPlan([1, 2, 3, 4, 5], new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided1Up,
            ImmediatePrintMode = true,
            PrintDpi = 72
        });

        bool sawPrintingWhileStillLoading = false;
        engine.ProgressChanged += (_, snap) =>
        {
            if (snap.PrintedSheets >= 1 && snap.LoadedSheets < snap.TotalSheetsInPass)
                sawPrintingWhileStillLoading = true;
        };

        await engine.StartAsync(source, plan, new PrintOptions { ImmediatePrintMode = true, PrintDpi = 72 });

        Assert.Equal(PrintSessionState.Completed, engine.State);
        Assert.Equal(5, backend.PrintedJobs.Count);
        Assert.True(sawPrintingWhileStillLoading, "Expected sheet 1 to print before all 5 sheets finished rendering.");

        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    [Fact]
    public async Task PreloadAllMode_WaitsForAllSheetsToLoadBeforePrinting()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HpM1132Tests_" + Guid.NewGuid().ToString("N"));
        var checkpoints = new CheckpointService(tempDir);
        var backend = new FakePrintBackend();
        var engine = new StreamingPrintEngine(new SheetCompositor(), backend, checkpoints);

        using var source = new FakeDocumentSource(pageCount: 4, renderDelayMs: 25);
        var plan = new SheetImpositionService().BuildPlan([1, 2, 3, 4], new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided1Up,
            ImmediatePrintMode = false,
            PrintDpi = 72
        });

        bool printedBeforeAllLoaded = false;
        engine.ProgressChanged += (_, snap) =>
        {
            if (snap.PrintedSheets > 0 && snap.LoadedSheets < snap.TotalSheetsInPass)
                printedBeforeAllLoaded = true;
        };

        await engine.StartAsync(source, plan, new PrintOptions { ImmediatePrintMode = false, PrintDpi = 72 });

        Assert.Equal(PrintSessionState.Completed, engine.State);
        Assert.False(printedBeforeAllLoaded);

        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    [Fact]
    public async Task OutOfPaper_PausesSavesCheckpointAndResumesWithStepBack()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HpM1132Tests_" + Guid.NewGuid().ToString("N"));
        var checkpoints = new CheckpointService(tempDir);
        var backend = new FakePrintBackend { FailOutOfPaperAtCallIndex = 2 }; // Fail on 3rd sheet (index 2)
        var engine = new StreamingPrintEngine(new SheetCompositor(), backend, checkpoints);

        using var source = new FakeDocumentSource(pageCount: 4, renderDelayMs: 5);
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided1Up,
            ImmediatePrintMode = true,
            PrintDpi = 72
        };
        var plan = new SheetImpositionService().BuildPlan([1, 2, 3, 4], opts);

        await engine.StartAsync(source, plan, opts);

        Assert.Equal(PrintSessionState.PausedOutOfPaper, engine.State);
        Assert.Equal(2, engine.NextSheetIndex);
        var saved = checkpoints.LoadCheckpoint();
        Assert.NotNull(saved);
        Assert.Equal(2, saved!.NextSheetIndex);

        // Resume with stepBackOneSheet = true -> reprints sheet 2 (index 1), then 3, then 4
        await engine.ResumeAsync(stepBackOneSheet: true);

        Assert.Equal(PrintSessionState.Completed, engine.State);
        Assert.Equal(5, backend.PrintedJobs.Count); // S1, S2, (fail S3), S2, S3, S4 -> 5 successful prints
        Assert.Null(checkpoints.LoadCheckpoint());

        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
}

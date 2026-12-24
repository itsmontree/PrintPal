using System.Threading.Channels;
using HpM1132Studio.Core.Models;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public sealed class StreamingPrintEngine
{
    private sealed record RenderedSheetItem(int Index, PlannedSheet Sheet, SKBitmap Bitmap);

    private readonly SheetCompositor _compositor;
    private readonly IPrintBackend _backend;
    private readonly CheckpointService _checkpoints;

    private IDocumentSource? _source;
    private PrintPlan? _plan;
    private PrintOptions? _options;
    private int _currentPass = 1;
    private int _nextSheetIndex;
    private CancellationTokenSource? _passCts;

    public event EventHandler<PrintProgressSnapshot>? ProgressChanged;

    public PrintSessionState State { get; private set; } = PrintSessionState.Idle;
    public int CurrentPass => _currentPass;
    public int NextSheetIndex => _nextSheetIndex;
    public PrintPlan? CurrentPlan => _plan;

    public StreamingPrintEngine(
        SheetCompositor compositor,
        IPrintBackend backend,
        CheckpointService checkpoints)
    {
        _compositor = compositor;
        _backend = backend;
        _checkpoints = checkpoints;
    }

    public async Task StartAsync(
        IDocumentSource source,
        PrintPlan plan,
        PrintOptions options,
        int startPass = 1,
        int startSheetIndex = 0,
        CancellationToken externalCt = default)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _currentPass = startPass;
        _nextSheetIndex = Math.Max(0, startSheetIndex);

        await RunCurrentPassAsync(externalCt);
    }

    public async Task StartPass2Async(CancellationToken externalCt = default)
    {
        if (_source == null || _plan == null || _options == null)
            throw new InvalidOperationException("No active print session.");

        _currentPass = 2;
        _nextSheetIndex = 0;
        await RunCurrentPassAsync(externalCt);
    }

    public async Task ResumeAsync(bool stepBackOneSheet = false, bool? forcePrintNoWait = null, CancellationToken externalCt = default)
    {
        if (_source == null || _plan == null || _options == null)
            throw new InvalidOperationException("No active print session to resume.");

        if (forcePrintNoWait.HasValue)
            _options.ForcePrintNoWait = forcePrintNoWait.Value;

        if (stepBackOneSheet && _nextSheetIndex > 0)
            _nextSheetIndex--;

        await RunCurrentPassAsync(externalCt);
    }

    public void Pause()
    {
        if (_passCts != null && !_passCts.IsCancellationRequested)
        {
            State = PrintSessionState.PausedByUser;
            _passCts.Cancel();
        }
    }

    public void Cancel()
    {
        State = PrintSessionState.Cancelled;
        _passCts?.Cancel();
        _checkpoints.ClearCheckpoint();
        EmitProgress(0, 0, 0, "Cancelled", false, false, string.Empty);
    }

    private async Task RunCurrentPassAsync(CancellationToken externalCt)
    {
        if (_source == null || _plan == null || _options == null)
            return;

        var sheets = _currentPass == 1 ? _plan.Pass1Sheets : _plan.Pass2Sheets;
        int totalPasses = _plan.IsManualDuplex ? 2 : 1;
        if (sheets.Count == 0)
        {
            CompleteSession();
            return;
        }

        _passCts?.Dispose();
        _passCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        var ct = _passCts.Token;

        State = _currentPass == 1 ? PrintSessionState.PrintingPass1 : PrintSessionState.PrintingPass2;

        int loadedCount = _nextSheetIndex;
        int printedCount = _nextSheetIndex;
        int totalInPass = sheets.Count;

        SaveCheckpointSnapshot(totalInPass);

        EmitProgress(loadedCount, totalInPass, printedCount,
            _options.ImmediatePrintMode ? "Streaming & printing..." : "Loading pages...",
            isLoading: true, isPrinting: _options.ImmediatePrintMode, string.Empty);

        try
        {
            if (_options.ImmediatePrintMode)
            {
                await RunStreamingPassAsync(sheets, totalPasses, totalInPass,
                    () => loadedCount, () => Interlocked.Increment(ref loadedCount),
                    () => printedCount, () => Interlocked.Increment(ref printedCount), ct);
            }
            else
            {
                await RunPreloadPassAsync(sheets, totalPasses, totalInPass,
                    () => loadedCount, () => Interlocked.Increment(ref loadedCount),
                    () => printedCount, () => Interlocked.Increment(ref printedCount), ct);
            }

            // Pass finished successfully!
            if (_currentPass == 1 && _plan.IsManualDuplex)
            {
                _currentPass = 2;
                _nextSheetIndex = 0;
                SaveCheckpointSnapshot(_plan.Pass2Sheets.Count);
                State = PrintSessionState.WaitingForPaperFlip;
                EmitProgress(totalInPass, totalInPass, totalInPass,
                    "Waiting for paper flip", false, false, string.Empty);
            }
            else
            {
                CompleteSession();
            }
        }
        catch (OutOfPaperPauseException ex)
        {
            State = PrintSessionState.PausedOutOfPaper;
            SaveCheckpointSnapshot(totalInPass);
            EmitProgress(loadedCount, totalInPass, printedCount,
                ex.Message, false, false, sheets[_nextSheetIndex].FormatSlotsLabel());
        }
        catch (OperationCanceledException)
        {
            if (State != PrintSessionState.Cancelled)
            {
                State = PrintSessionState.PausedByUser;
                SaveCheckpointSnapshot(totalInPass);
                EmitProgress(loadedCount, totalInPass, printedCount,
                    "Paused", false, false, string.Empty);
            }
        }
        catch (Exception ex)
        {
            State = PrintSessionState.Failed;
            SaveCheckpointSnapshot(totalInPass);
            EmitProgress(loadedCount, totalInPass, printedCount,
                ex.Message, false, false, string.Empty);
            throw;
        }
    }

    private async Task RunStreamingPassAsync(
        IReadOnlyList<PlannedSheet> sheets,
        int totalPasses,
        int totalInPass,
        Func<int> getLoaded,
        Func<int> incLoaded,
        Func<int> getPrinted,
        Func<int> incPrinted,
        CancellationToken ct)
    {
        var channel = Channel.CreateBounded<RenderedSheetItem>(new BoundedChannelOptions(3)
        {
            SingleWriter = true,
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var innerCt = linkedCts.Token;

        var producer = Task.Run(async () =>
        {
            try
            {
                for (int i = _nextSheetIndex; i < sheets.Count; i++)
                {
                    innerCt.ThrowIfCancellationRequested();
                    var sheet = sheets[i];
                    var bmp = await _compositor.ComposeSheetAsync(_source!, sheet, _options!, _options.PrintDpi, drawMarginGuide: false, innerCt);
                    int loaded = incLoaded();
                    EmitProgress(loaded, totalInPass, getPrinted(),
                        $"Loaded {loaded}/{totalInPass}", loaded < totalInPass, true, sheet.FormatSlotsLabel());
                    await channel.Writer.WriteAsync(new RenderedSheetItem(i, sheet, bmp), innerCt);
                }
                channel.Writer.Complete();
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
            }
        }, innerCt);

        var consumer = Task.Run(async () =>
        {
            await foreach (var item in channel.Reader.ReadAllAsync(innerCt))
            {
                try
                {
                    string jobTitle = $"{_source!.DisplayName} - P{_currentPass} S{item.Sheet.SheetNumber}";
                    var outcome = await _backend.PrintSheetAsync(item.Bitmap, item.Sheet, _options!, jobTitle, innerCt);

                    if (outcome != SheetPrintOutcome.Success)
                    {
                        _nextSheetIndex = item.Index;
                        linkedCts.Cancel();
                        throw new OutOfPaperPauseException($"Printer paused: {outcome} at sheet {item.Index + 1}/{totalInPass}");
                    }

                    _nextSheetIndex = item.Index + 1;
                    SaveCheckpointSnapshot(totalInPass);
                    int printed = incPrinted();
                    EmitProgress(getLoaded(), totalInPass, printed,
                        $"Printed {printed}/{totalInPass}", getLoaded() < totalInPass, printed < totalInPass, item.Sheet.FormatSlotsLabel());
                }
                finally
                {
                    item.Bitmap.Dispose();
                }
            }
        }, innerCt);

        await Task.WhenAll(producer, consumer);
    }

    private async Task RunPreloadPassAsync(
        IReadOnlyList<PlannedSheet> sheets,
        int totalPasses,
        int totalInPass,
        Func<int> getLoaded,
        Func<int> incLoaded,
        Func<int> getPrinted,
        Func<int> incPrinted,
        CancellationToken ct)
    {
        var rendered = new List<RenderedSheetItem>();
        try
        {
            for (int i = _nextSheetIndex; i < sheets.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var sheet = sheets[i];
                var bmp = await _compositor.ComposeSheetAsync(_source!, sheet, _options!, _options.PrintDpi, drawMarginGuide: false, ct);
                rendered.Add(new RenderedSheetItem(i, sheet, bmp));
                int loaded = incLoaded();
                EmitProgress(loaded, totalInPass, getPrinted(),
                    $"Loading {loaded}/{totalInPass}", loaded < totalInPass, false, sheet.FormatSlotsLabel());
            }

            foreach (var item in rendered)
            {
                ct.ThrowIfCancellationRequested();
                string jobTitle = $"{_source!.DisplayName} - P{_currentPass} S{item.Sheet.SheetNumber}";
                var outcome = await _backend.PrintSheetAsync(item.Bitmap, item.Sheet, _options!, jobTitle, ct);

                if (outcome != SheetPrintOutcome.Success)
                {
                    _nextSheetIndex = item.Index;
                    throw new OutOfPaperPauseException($"Printer paused: {outcome} at sheet {item.Index + 1}/{totalInPass}");
                }

                _nextSheetIndex = item.Index + 1;
                SaveCheckpointSnapshot(totalInPass);
                int printed = incPrinted();
                EmitProgress(getLoaded(), totalInPass, printed,
                    $"Printed {printed}/{totalInPass}", false, printed < totalInPass, item.Sheet.FormatSlotsLabel());
            }
        }
        finally
        {
            foreach (var item in rendered)
                item.Bitmap.Dispose();
        }
    }

    private void CompleteSession()
    {
        State = PrintSessionState.Completed;
        _checkpoints.ClearCheckpoint();
        if (_source != null && _options != null && _plan != null)
        {
            _checkpoints.AppendHistory(new JobHistoryEntry
            {
                JobType = "Print",
                Title = _source.DisplayName,
                Target = _options.PrinterName,
                PageCount = _plan.TotalLogicalPages,
                Status = "Completed"
            });
        }
        int total = _currentPass == 1 ? (_plan?.Pass1Sheets.Count ?? 0) : (_plan?.Pass2Sheets.Count ?? 0);
        EmitProgress(total, total, total, "Completed", false, false, string.Empty);
    }

    private void SaveCheckpointSnapshot(int totalInPass)
    {
        if (_source == null || _options == null) return;
        _checkpoints.SaveCheckpoint(new PrintCheckpoint
        {
            FilePath = _source.OriginalFilePath,
            DisplayName = _source.DisplayName,
            Options = _options,
            CurrentPass = _currentPass,
            NextSheetIndex = _nextSheetIndex,
            TotalSheetsInPass = totalInPass
        });
    }

    private void EmitProgress(
        int loaded,
        int totalInPass,
        int printed,
        string statusMessage,
        bool isLoading,
        bool isPrinting,
        string activeSheetDesc)
    {
        int totalPasses = (_plan?.IsManualDuplex == true) ? 2 : 1;
        ProgressChanged?.Invoke(this, new PrintProgressSnapshot(
            LoadedSheets: loaded,
            TotalSheetsInPass: totalInPass,
            PrintedSheets: printed,
            CurrentPass: _currentPass,
            TotalPasses: totalPasses,
            StatusMessage: statusMessage,
            IsLoading: isLoading,
            IsPrinting: isPrinting,
            State: State,
            ActiveSheetDescription: activeSheetDesc));
    }

    private sealed class OutOfPaperPauseException : Exception
    {
        public OutOfPaperPauseException(string message) : base(message) { }
    }
}

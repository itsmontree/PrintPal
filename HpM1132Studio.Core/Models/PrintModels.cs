namespace HpM1132Studio.Core.Models;

public enum PrintLayoutMode
{
    SingleSided1Up,
    SingleSided2Up,
    ManualDuplex1Up,
    ManualDuplex2UpSequential,
    ManualDuplexBooklet
}

public enum DuplexFlipEdge
{
    LongEdge,
    ShortEdge
}

public enum PaperSizeKind
{
    A4,
    Letter
}

public enum PaperOrientation
{
    Auto,
    Portrait,
    Landscape
}

public enum CopyGroupingMode
{
    SeparateCopies,
    MergeCopies
}

public enum PrintSideFilter
{
    AllSides,
    OddSidesOnly,
    EvenSidesOnly
}

public enum MultiFilePrintMode
{
    SequentialPerFile,
    MergedSingleBatch
}

public sealed record SpoolerJobInfo(
    uint JobId,
    string DocumentName,
    string StatusText,
    uint StatusFlags,
    uint TotalPages,
    uint PagesPrinted,
    string UserName,
    DateTime SubmittedLocal);

public enum PrinterHealthState
{
    Ready,
    Printing,
    PaperOut,
    PaperJam,
    Offline,
    Error,
    Unknown
}

public enum PrintSessionState
{
    Idle,
    LoadingDocument,
    PrintingPass1,
    WaitingForPaperFlip,
    PrintingPass2,
    PausedOutOfPaper,
    PausedByUser,
    Completed,
    Cancelled,
    Failed
}

public enum SheetPrintOutcome
{
    Success,
    OutOfPaper,
    PaperJam,
    PrinterError,
    Cancelled
}

public sealed class PrintOptions
{
    public string PrinterName { get; set; } = string.Empty;
    public PrintLayoutMode LayoutMode { get; set; } = PrintLayoutMode.ManualDuplex2UpSequential;
    public DuplexFlipEdge FlipEdge { get; set; } = DuplexFlipEdge.LongEdge;
    public PaperSizeKind PaperSize { get; set; } = PaperSizeKind.A4;
    public PaperOrientation Orientation { get; set; } = PaperOrientation.Auto;
    public CopyGroupingMode CopyGrouping { get; set; } = CopyGroupingMode.SeparateCopies;
    public PrintSideFilter SideFilter { get; set; } = PrintSideFilter.AllSides;
    public MultiFilePrintMode MultiFileMode { get; set; } = MultiFilePrintMode.SequentialPerFile;
    public bool ForcePrintNoWait { get; set; } = false;
    public double MarginTopMm { get; set; } = 4.2;
    public double MarginBottomMm { get; set; } = 4.2;
    public double MarginLeftMm { get; set; } = 4.2;
    public double MarginRightMm { get; set; } = 4.2;
    public double TwoUpGapMm { get; set; } = 4.0;
    public int Copies { get; set; } = 1;
    public string PageRange { get; set; } = string.Empty;
    public bool ReversePass2Order { get; set; } = true;
    public bool ImmediatePrintMode { get; set; } = true;
    public int PrintDpi { get; set; } = 300;
}

public sealed record PlannedSheet(
    int SheetNumber,
    int PassNumber,
    int?[] PageSlots,
    bool IsLandscape,
    bool Rotate180)
{
    public string FormatSlotsLabel()
    {
        var parts = PageSlots.Select(p => p.HasValue ? p.Value.ToString() : "—");
        return $"[{string.Join(" | ", parts)}]";
    }
}

public sealed class PrintPlan
{
    public IReadOnlyList<PlannedSheet> Pass1Sheets { get; init; } = [];
    public IReadOnlyList<PlannedSheet> Pass2Sheets { get; init; } = [];
    public bool RemoveLastSheetBeforePass2 { get; init; }
    public int TotalLogicalPages { get; init; }
    public bool IsManualDuplex => Pass2Sheets.Count > 0;
}

public sealed record PrintProgressSnapshot(
    int LoadedSheets,
    int TotalSheetsInPass,
    int PrintedSheets,
    int CurrentPass,
    int TotalPasses,
    string StatusMessage,
    bool IsLoading,
    bool IsPrinting,
    PrintSessionState State,
    string ActiveSheetDescription);

public sealed class PrintCheckpoint
{
    public string FilePath { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public PrintOptions Options { get; set; } = new();
    public int CurrentPass { get; set; } = 1;
    public int NextSheetIndex { get; set; }
    public int TotalSheetsInPass { get; set; }
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class JobHistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string JobType { get; set; } = "Print"; // "Print" or "Scan"
    public string Title { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public string Status { get; set; } = "Completed";
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public sealed record PrinterStatusInfo(
    string PrinterName,
    PrinterHealthState HealthState,
    int ActiveJobs,
    uint RawStatusFlags,
    string RawStatusText)
{
    public bool IsOnline => HealthState is not (PrinterHealthState.Offline or PrinterHealthState.Unknown);
}

public sealed record ScannerDeviceInfo(
    string DeviceId,
    string Name,
    bool IsHpM1132,
    bool UseWinRt = false,
    bool UseTwain = false);

public enum ScanColorMode
{
    Color = 1,
    Grayscale = 2,
    BlackAndWhite = 4
}

public enum ScanImageFormat
{
    Png,
    Jpeg,
    Tiff
}

public sealed class ScanOptions
{
    public int Dpi { get; set; } = 300;
    public ScanColorMode ColorMode { get; set; } = ScanColorMode.Color;
}

public sealed class ScannedPage
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public int PageNumber { get; set; }
    public int Dpi { get; init; }
    public int WidthPx { get; set; }
    public int HeightPx { get; set; }
    public int RotationDegrees { get; set; }
}

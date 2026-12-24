using HpM1132Studio.Core.Models;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public interface IPrintBackend
{
    PrinterStatusInfo GetPrinterStatus(string printerName);

    Task<SheetPrintOutcome> PrintSheetAsync(
        SKBitmap sheetBitmap,
        PlannedSheet sheet,
        PrintOptions options,
        string jobTitle,
        CancellationToken ct);
}

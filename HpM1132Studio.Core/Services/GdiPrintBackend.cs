using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using HpM1132Studio.Core.Models;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public sealed class GdiPrintBackend : IPrintBackend
{
    private readonly SpoolerMonitorService _spooler;

    public GdiPrintBackend(SpoolerMonitorService spooler)
    {
        _spooler = spooler;
    }

    public PrinterStatusInfo GetPrinterStatus(string printerName) =>
        _spooler.GetPrinterStatus(printerName);

    public async Task<SheetPrintOutcome> PrintSheetAsync(
        SKBitmap sheetBitmap,
        PlannedSheet sheet,
        PrintOptions options,
        string jobTitle,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!options.ForcePrintNoWait)
        {
            var preStatus = _spooler.GetPrinterStatus(options.PrinterName);
            if (preStatus.HealthState == PrinterHealthState.PaperOut)
                return SheetPrintOutcome.OutOfPaper;
            if (preStatus.HealthState == PrinterHealthState.PaperJam)
                return SheetPrintOutcome.PaperJam;
            if (preStatus.HealthState is PrinterHealthState.Offline or PrinterHealthState.Error)
                return SheetPrintOutcome.PrinterError;
        }

        bool isMonoM1132 = options.PrinterName.Contains("M1132", StringComparison.OrdinalIgnoreCase);
        using var gdiBitmap = ConvertSkBitmapToGdiBitmap(sheetBitmap, isMonoM1132);

        await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            using var doc = new PrintDocument
            {
                DocumentName = jobTitle,
                PrintController = new StandardPrintController()
            };
            doc.PrinterSettings.PrinterName = options.PrinterName;
            doc.DefaultPageSettings.Landscape = sheet.IsLandscape;
            doc.DefaultPageSettings.PaperSize = options.PaperSize == PaperSizeKind.A4
                ? new PaperSize("A4", 827, 1169)
                : new PaperSize("Letter", 850, 1100);

            doc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                e.Graphics.CompositingMode = CompositingMode.SourceCopy;
                e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;
                e.Graphics.InterpolationMode = InterpolationMode.Bilinear;
                e.Graphics.DrawImage(gdiBitmap, e.PageBounds);
                e.HasMorePages = false;
            };

            doc.Print();
        }, ct);

        if (options.ForcePrintNoWait)
            return SheetPrintOutcome.Success;

        return await _spooler.WaitForSheetJobAsync(options.PrinterName, jobTitle, ct);
    }

    private static unsafe Bitmap ConvertSkBitmapToGdiBitmap(SKBitmap skBitmap, bool monochromeGrayscale)
    {
        using var bgra = skBitmap.ColorType == SKColorType.Bgra8888
            ? null
            : skBitmap.Copy(SKColorType.Bgra8888);

        var src = bgra ?? skBitmap;
        int w = src.Width;
        int h = src.Height;
        byte* srcBase = (byte*)src.GetPixels().ToPointer();
        int srcStride = src.RowBytes;

        if (monochromeGrayscale)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
            var palette = bmp.Palette;
            for (int i = 0; i < 256; i++)
                palette.Entries[i] = Color.FromArgb(i, i, i);
            bmp.Palette = palette;

            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                byte* dstBase = (byte*)data.Scan0.ToPointer();
                int dstStride = data.Stride;
                for (int y = 0; y < h; y++)
                {
                    byte* s = srcBase + y * srcStride;
                    byte* d = dstBase + y * dstStride;
                    for (int x = 0; x < w; x++)
                    {
                        // Fast integer luminance: (29*B + 150*G + 77*R) >> 8
                        int b = s[0], g = s[1], r = s[2];
                        d[x] = (byte)((29 * b + 150 * g + 77 * r) >> 8);
                        s += 4;
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }
        else
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte* dstBase = (byte*)data.Scan0.ToPointer();
                int dstStride = data.Stride;
                int copyBytes = w * 4;
                for (int y = 0; y < h; y++)
                {
                    Buffer.MemoryCopy(srcBase + y * srcStride, dstBase + y * dstStride, dstStride, copyBytes);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }
    }
}

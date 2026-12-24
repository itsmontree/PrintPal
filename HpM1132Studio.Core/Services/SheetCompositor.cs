using HpM1132Studio.Core.Models;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public sealed class SheetCompositor
{
    public static (int widthPx, int heightPx) GetPaperPixelDimensions(
        PaperSizeKind paperSize, bool isLandscape, int dpi)
    {
        double widthInches = paperSize == PaperSizeKind.A4 ? 210.0 / 25.4 : 8.5;
        double heightInches = paperSize == PaperSizeKind.A4 ? 297.0 / 25.4 : 11.0;

        if (isLandscape)
            (widthInches, heightInches) = (heightInches, widthInches);

        return ((int)Math.Round(widthInches * dpi), (int)Math.Round(heightInches * dpi));
    }

    public Task<SKBitmap> ComposeSheetAsync(
        IDocumentSource source,
        PlannedSheet sheet,
        PaperSizeKind paperSize,
        int dpi,
        CancellationToken ct)
    {
        return ComposeSheetAsync(source, sheet, new PrintOptions { PaperSize = paperSize }, dpi, drawMarginGuide: false, ct);
    }

    public async Task<SKBitmap> ComposeSheetAsync(
        IDocumentSource source,
        PlannedSheet sheet,
        PrintOptions options,
        int dpi,
        bool drawMarginGuide,
        CancellationToken ct)
    {
        var (sheetW, sheetH) = GetPaperPixelDimensions(options.PaperSize, sheet.IsLandscape, dpi);
        var canvasBitmap = new SKBitmap(sheetW, sheetH, SKColorType.Bgra8888, SKAlphaType.Premul);

        using var canvas = new SKCanvas(canvasBitmap);
        canvas.Clear(SKColors.White);

        if (sheet.Rotate180)
        {
            canvas.Translate(sheetW, sheetH);
            canvas.RotateDegrees(180);
        }

        float mTop = (float)(Math.Max(0, options.MarginTopMm) / 25.4 * dpi);
        float mBottom = (float)(Math.Max(0, options.MarginBottomMm) / 25.4 * dpi);
        float mLeft = (float)(Math.Max(0, options.MarginLeftMm) / 25.4 * dpi);
        float mRight = (float)(Math.Max(0, options.MarginRightMm) / 25.4 * dpi);

        float innerW = Math.Max(10f, sheetW - mLeft - mRight);
        float innerH = Math.Max(10f, sheetH - mTop - mBottom);
        var marginRect = new SKRect(mLeft, mTop, mLeft + innerW, mTop + innerH);

        if (sheet.PageSlots.Length == 1)
        {
            if (sheet.PageSlots[0] is int pageNum)
            {
                using var pageBmp = await source.RenderPageAsync(pageNum, dpi, ct);
                DrawBitmapFit(canvas, pageBmp, marginRect);
            }
        }
        else if (sheet.PageSlots.Length == 2)
        {
            float gap = (float)(Math.Max(0, options.TwoUpGapMm) / 25.4 * dpi);
            SKRect slot0Rect;
            SKRect slot1Rect;

            if (sheet.IsLandscape)
            {
                float slotW = Math.Max(10f, (innerW - gap) / 2f);
                slot0Rect = new SKRect(mLeft, mTop, mLeft + slotW, mTop + innerH);
                slot1Rect = new SKRect(mLeft + slotW + gap, mTop, mLeft + slotW * 2 + gap, mTop + innerH);
            }
            else
            {
                float slotH = Math.Max(10f, (innerH - gap) / 2f);
                slot0Rect = new SKRect(mLeft, mTop, mLeft + innerW, mTop + slotH);
                slot1Rect = new SKRect(mLeft, mTop + slotH + gap, mLeft + innerW, mTop + slotH * 2 + gap);
            }

            if (sheet.PageSlots[0] is int firstPage)
            {
                using var firstBmp = await source.RenderPageAsync(firstPage, dpi, ct);
                DrawBitmapFit(canvas, firstBmp, slot0Rect);
            }

            if (sheet.PageSlots[1] is int secondPage)
            {
                using var secondBmp = await source.RenderPageAsync(secondPage, dpi, ct);
                DrawBitmapFit(canvas, secondBmp, slot1Rect);
            }

            if (drawMarginGuide)
            {
                using var dividerPaint = CreateGuidePaint();
                if (sheet.IsLandscape)
                {
                    float midX = mLeft + innerW / 2f;
                    canvas.DrawLine(midX, mTop, midX, mTop + innerH, dividerPaint);
                }
                else
                {
                    float midY = mTop + innerH / 2f;
                    canvas.DrawLine(mLeft, midY, mLeft + innerW, midY, dividerPaint);
                }
            }
        }

        if (drawMarginGuide)
        {
            using var guidePaint = CreateGuidePaint();
            canvas.DrawRect(marginRect, guidePaint);
        }

        canvas.Flush();
        return canvasBitmap;
    }

    private static SKPaint CreateGuidePaint() => new()
    {
        Style = SKPaintStyle.Stroke,
        Color = new SKColor(0, 120, 212, 130),
        StrokeWidth = 1.5f,
        PathEffect = SKPathEffect.CreateDash([6f, 4f], 0)
    };

    private static void DrawBitmapFit(SKCanvas canvas, SKBitmap source, SKRect targetRect)
    {
        if (source.Width <= 0 || source.Height <= 0)
            return;

        float scale = Math.Min(targetRect.Width / source.Width, targetRect.Height / source.Height);
        float drawW = source.Width * scale;
        float drawH = source.Height * scale;
        float left = targetRect.Left + (targetRect.Width - drawW) / 2f;
        float top = targetRect.Top + (targetRect.Height - drawH) / 2f;

        var dest = new SKRect(left, top, left + drawW, top + drawH);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawBitmap(source, dest, paint);
    }
}

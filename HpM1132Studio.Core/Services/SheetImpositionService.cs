using HpM1132Studio.Core.Models;

namespace HpM1132Studio.Core.Services;

public sealed class SheetImpositionService
{
    public static bool ResolveSheetLandscape(
        PrintLayoutMode mode,
        PaperOrientation orientation,
        bool contentIsLandscape)
    {
        return orientation switch
        {
            PaperOrientation.Portrait => false,
            PaperOrientation.Landscape => true,
            _ => mode switch
            {
                PrintLayoutMode.SingleSided1Up or PrintLayoutMode.ManualDuplex1Up => contentIsLandscape,
                PrintLayoutMode.SingleSided2Up or PrintLayoutMode.ManualDuplex2UpSequential or PrintLayoutMode.ManualDuplexBooklet => !contentIsLandscape,
                _ => false
            }
        };
    }

    public PrintPlan BuildPlan(
        IReadOnlyList<int> logicalPages,
        PrintOptions options,
        Func<int, bool>? isPageLandscape = null)
    {
        ArgumentNullException.ThrowIfNull(logicalPages);
        ArgumentNullException.ThrowIfNull(options);

        if (logicalPages.Count == 0)
            return new PrintPlan();

        if (options.SideFilter != PrintSideFilter.AllSides)
            return BuildSideFilteredPlan(logicalPages, options, isPageLandscape);

        int copies = Math.Max(1, options.Copies);
        bool firstPageLandscape = isPageLandscape?.Invoke(logicalPages[0]) ?? false;
        bool uniformLandscape = ResolveSheetLandscape(options.LayoutMode, options.Orientation, firstPageLandscape);

        if (options.LayoutMode == PrintLayoutMode.ManualDuplexBooklet)
            return BuildBookletCopies(logicalPages, copies, options, uniformLandscape);

        if (copies == 1 || options.CopyGrouping == CopyGroupingMode.MergeCopies)
        {
            var merged = ExpandCopies(logicalPages, copies);
            return BuildSinglePassPlan(merged, options, uniformLandscape, isPageLandscape, isFinalCopy: true);
        }

        var allPass1 = new List<PlannedSheet>();
        var allPass2 = new List<PlannedSheet>();
        bool removeLast = false;
        int totalPages = 0;

        for (int c = 0; c < copies; c++)
        {
            bool isFinal = c == copies - 1;
            var copyPlan = BuildSinglePassPlan([.. logicalPages], options, uniformLandscape, isPageLandscape, isFinalCopy: isFinal, reversePass2: false);
            totalPages += copyPlan.TotalLogicalPages;

            foreach (var s in copyPlan.Pass1Sheets)
                allPass1.Add(s with { SheetNumber = allPass1.Count + 1 });

            foreach (var s in copyPlan.Pass2Sheets)
                allPass2.Add(s with { SheetNumber = allPass2.Count + 1 });

            if (isFinal)
                removeLast = copyPlan.RemoveLastSheetBeforePass2;
        }

        if (options.ReversePass2Order && allPass2.Count > 1)
            allPass2.Reverse();

        return new PrintPlan
        {
            Pass1Sheets = allPass1,
            Pass2Sheets = allPass2,
            RemoveLastSheetBeforePass2 = removeLast && allPass2.Count > 0,
            TotalLogicalPages = totalPages
        };
    }

    private static List<int> ExpandCopies(IReadOnlyList<int> logicalPages, int copies)
    {
        if (copies == 1)
            return [.. logicalPages];

        var expanded = new List<int>(logicalPages.Count * copies);
        for (int c = 0; c < copies; c++)
            expanded.AddRange(logicalPages);
        return expanded;
    }

    private static PrintPlan BuildSinglePassPlan(
        List<int> pages,
        PrintOptions options,
        bool uniformLandscape,
        Func<int, bool>? isPageLandscape,
        bool isFinalCopy,
        bool? reversePass2 = null)
    {
        bool shouldReverse = reversePass2 ?? options.ReversePass2Order;
        return options.LayoutMode switch
        {
            PrintLayoutMode.SingleSided1Up => BuildSingleSided1Up(pages, options.Orientation, isPageLandscape),
            PrintLayoutMode.SingleSided2Up => BuildSingleSided2Up(pages, options.Orientation, isPageLandscape),
            PrintLayoutMode.ManualDuplex1Up => BuildManualDuplex1Up(pages, options, uniformLandscape, isFinalCopy, shouldReverse),
            PrintLayoutMode.ManualDuplex2UpSequential => BuildManualDuplex2UpSequential(pages, options, uniformLandscape, isFinalCopy, shouldReverse),
            _ => throw new ArgumentOutOfRangeException(nameof(options.LayoutMode))
        };
    }

    private static bool ComputePass2Rotate180(bool isLandscape, DuplexFlipEdge flipEdge)
    {
        return !isLandscape
            ? flipEdge == DuplexFlipEdge.ShortEdge
            : flipEdge == DuplexFlipEdge.LongEdge;
    }

    private static PrintPlan BuildSingleSided1Up(
        List<int> pages,
        PaperOrientation orientation,
        Func<int, bool>? isPageLandscape)
    {
        var pass1 = pages.Select((p, idx) =>
        {
            bool contentLand = isPageLandscape?.Invoke(p) ?? false;
            bool sheetLand = ResolveSheetLandscape(PrintLayoutMode.SingleSided1Up, orientation, contentLand);
            return new PlannedSheet(
                SheetNumber: idx + 1,
                PassNumber: 1,
                PageSlots: [p],
                IsLandscape: sheetLand,
                Rotate180: false);
        }).ToList();

        return new PrintPlan
        {
            Pass1Sheets = pass1,
            Pass2Sheets = [],
            RemoveLastSheetBeforePass2 = false,
            TotalLogicalPages = pages.Count
        };
    }

    private static PrintPlan BuildSingleSided2Up(
        List<int> pages,
        PaperOrientation orientation,
        Func<int, bool>? isPageLandscape)
    {
        var pass1 = new List<PlannedSheet>();
        int sheetNum = 1;
        for (int i = 0; i < pages.Count; i += 2)
        {
            int left = pages[i];
            int? right = (i + 1 < pages.Count) ? pages[i + 1] : null;
            bool contentLand = isPageLandscape?.Invoke(left) ?? false;
            bool sheetLand = ResolveSheetLandscape(PrintLayoutMode.SingleSided2Up, orientation, contentLand);
            pass1.Add(new PlannedSheet(
                SheetNumber: sheetNum++,
                PassNumber: 1,
                PageSlots: [left, right],
                IsLandscape: sheetLand,
                Rotate180: false));
        }

        return new PrintPlan
        {
            Pass1Sheets = pass1,
            Pass2Sheets = [],
            RemoveLastSheetBeforePass2 = false,
            TotalLogicalPages = pages.Count
        };
    }

    private static PrintPlan BuildManualDuplex1Up(
        List<int> pages,
        PrintOptions options,
        bool isLandscape,
        bool isFinalCopy,
        bool shouldReverse)
    {
        var pass1 = new List<PlannedSheet>();
        var pass2 = new List<PlannedSheet>();
        bool rotatePass2 = ComputePass2Rotate180(isLandscape, options.FlipEdge);

        int sheetCount = (pages.Count + 1) / 2;
        bool hasOddTrailing = pages.Count % 2 == 1;

        for (int s = 0; s < sheetCount; s++)
        {
            int frontPage = pages[s * 2];
            pass1.Add(new PlannedSheet(s + 1, 1, [frontPage], IsLandscape: isLandscape, Rotate180: false));

            int backIdx = s * 2 + 1;
            if (backIdx < pages.Count)
            {
                pass2.Add(new PlannedSheet(s + 1, 2, [pages[backIdx]], IsLandscape: isLandscape, Rotate180: rotatePass2));
            }
            else if (!isFinalCopy)
            {
                pass2.Add(new PlannedSheet(s + 1, 2, [null], IsLandscape: isLandscape, Rotate180: rotatePass2));
            }
        }

        if (shouldReverse && pass2.Count > 1)
            pass2.Reverse();

        return new PrintPlan
        {
            Pass1Sheets = pass1,
            Pass2Sheets = pass2,
            RemoveLastSheetBeforePass2 = isFinalCopy && hasOddTrailing && pass2.Count > 0,
            TotalLogicalPages = pages.Count
        };
    }

    private static PrintPlan BuildManualDuplex2UpSequential(
        List<int> pages,
        PrintOptions options,
        bool isLandscape,
        bool isFinalCopy,
        bool shouldReverse)
    {
        var pass1 = new List<PlannedSheet>();
        var pass2 = new List<PlannedSheet>();
        bool rotatePass2 = ComputePass2Rotate180(isLandscape, options.FlipEdge);

        int sheetNum = 1;
        bool hasOddTrailing = false;

        for (int i = 0; i < pages.Count; i += 4)
        {
            int? f1 = pages[i];
            int? f2 = (i + 1 < pages.Count) ? pages[i + 1] : null;
            pass1.Add(new PlannedSheet(sheetNum, 1, [f1, f2], IsLandscape: isLandscape, Rotate180: false));

            if (i + 2 < pages.Count)
            {
                int? b1 = pages[i + 2];
                int? b2 = (i + 3 < pages.Count) ? pages[i + 3] : null;
                pass2.Add(new PlannedSheet(sheetNum, 2, [b1, b2], IsLandscape: isLandscape, Rotate180: rotatePass2));
            }
            else if (!isFinalCopy)
            {
                pass2.Add(new PlannedSheet(sheetNum, 2, [null, null], IsLandscape: isLandscape, Rotate180: rotatePass2));
            }
            else
            {
                hasOddTrailing = true;
            }

            sheetNum++;
        }

        if (shouldReverse && pass2.Count > 1)
            pass2.Reverse();

        return new PrintPlan
        {
            Pass1Sheets = pass1,
            Pass2Sheets = pass2,
            RemoveLastSheetBeforePass2 = isFinalCopy && hasOddTrailing && pass2.Count > 0,
            TotalLogicalPages = pages.Count
        };
    }

    private static PrintPlan BuildBookletCopies(
        IReadOnlyList<int> pages,
        int copies,
        PrintOptions options,
        bool isLandscape)
    {
        int count = pages.Count;
        int paddedCount = ((count + 3) / 4) * 4;
        int sheetCount = paddedCount / 4;
        bool rotatePass2 = ComputePass2Rotate180(isLandscape, options.FlipEdge);

        int? GetSlot(int oneBasedPos) => oneBasedPos <= count ? pages[oneBasedPos - 1] : null;

        var allPass1 = new List<PlannedSheet>(sheetCount * copies);
        var allPass2 = new List<PlannedSheet>(sheetCount * copies);

        for (int c = 0; c < copies; c++)
        {
            for (int k = 0; k < sheetCount; k++)
            {
                int sheetNum = allPass1.Count + 1;
                int frontLeft = paddedCount - 2 * k;
                int frontRight = 2 * k + 1;
                allPass1.Add(new PlannedSheet(
                    SheetNumber: sheetNum,
                    PassNumber: 1,
                    PageSlots: [GetSlot(frontLeft), GetSlot(frontRight)],
                    IsLandscape: isLandscape,
                    Rotate180: false));

                int backLeft = 2 * k + 2;
                int backRight = paddedCount - 2 * k - 1;
                allPass2.Add(new PlannedSheet(
                    SheetNumber: sheetNum,
                    PassNumber: 2,
                    PageSlots: [GetSlot(backLeft), GetSlot(backRight)],
                    IsLandscape: isLandscape,
                    Rotate180: rotatePass2));
            }
        }

        if (options.ReversePass2Order && allPass2.Count > 1)
            allPass2.Reverse();

        return new PrintPlan
        {
            Pass1Sheets = allPass1,
            Pass2Sheets = allPass2,
            RemoveLastSheetBeforePass2 = false,
            TotalLogicalPages = count * copies
        };
    }

    private PrintPlan BuildSideFilteredPlan(
        IReadOnlyList<int> logicalPages,
        PrintOptions options,
        Func<int, bool>? isPageLandscape)
    {
        var duplexMode = options.LayoutMode switch
        {
            PrintLayoutMode.SingleSided1Up => PrintLayoutMode.ManualDuplex1Up,
            PrintLayoutMode.SingleSided2Up => PrintLayoutMode.ManualDuplex2UpSequential,
            _ => options.LayoutMode
        };

        var pairedOptions = new PrintOptions
        {
            PrinterName = options.PrinterName,
            LayoutMode = duplexMode,
            FlipEdge = options.FlipEdge,
            PaperSize = options.PaperSize,
            Orientation = options.Orientation,
            CopyGrouping = options.CopyGrouping,
            SideFilter = PrintSideFilter.AllSides,
            MarginTopMm = options.MarginTopMm,
            MarginBottomMm = options.MarginBottomMm,
            MarginLeftMm = options.MarginLeftMm,
            MarginRightMm = options.MarginRightMm,
            TwoUpGapMm = options.TwoUpGapMm,
            Copies = options.Copies,
            PageRange = options.PageRange,
            ReversePass2Order = options.ReversePass2Order,
            ImmediatePrintMode = options.ImmediatePrintMode,
            ForcePrintNoWait = options.ForcePrintNoWait,
            PrintDpi = options.PrintDpi
        };

        var paired = BuildPlan(logicalPages, pairedOptions, isPageLandscape);
        var selected = options.SideFilter == PrintSideFilter.OddSidesOnly
            ? paired.Pass1Sheets
            : paired.Pass2Sheets;

        var sheets = selected
            .Select((s, idx) => s with { SheetNumber = idx + 1, PassNumber = 1 })
            .ToList();

        return new PrintPlan
        {
            Pass1Sheets = sheets,
            Pass2Sheets = [],
            RemoveLastSheetBeforePass2 = false,
            TotalLogicalPages = paired.TotalLogicalPages
        };
    }
}

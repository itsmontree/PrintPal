using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using Xunit;

namespace HpM1132Studio.Tests;

public class SheetImpositionServiceTests
{
    private readonly SheetImpositionService _svc = new();

    [Fact]
    public void ManualDuplex2UpSequential_8Pages_ProducesExactPairsAndReversedPass2()
    {
        var pages = Enumerable.Range(1, 8).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            ReversePass2Order = true
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Equal(2, plan.Pass2Sheets.Count);
        Assert.False(plan.RemoveLastSheetBeforePass2);

        Assert.Equal(new int?[] { 1, 2 }, plan.Pass1Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 5, 6 }, plan.Pass1Sheets[1].PageSlots);

        // Pass 2 reversed for HP M1132 face-down tray: Sheet 2 back [7,8] first, then Sheet 1 back [3,4]
        Assert.Equal(new int?[] { 7, 8 }, plan.Pass2Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 3, 4 }, plan.Pass2Sheets[1].PageSlots);
    }

    [Fact]
    public void ManualDuplex2UpSequential_6Pages_SetsRemoveLastSheetTrue()
    {
        var pages = Enumerable.Range(1, 6).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Single(plan.Pass2Sheets);
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { 3, 4 }, plan.Pass2Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 5, 6 }, plan.Pass1Sheets[1].PageSlots);
    }

    [Fact]
    public void ManualDuplex2UpSequential_5Pages_SetsRemoveLastSheetBeforePass2True()
    {
        var pages = Enumerable.Range(1, 5).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            ReversePass2Order = true
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Single(plan.Pass2Sheets);
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { 5, null }, plan.Pass1Sheets[1].PageSlots);
        Assert.Equal(new int?[] { 3, 4 }, plan.Pass2Sheets[0].PageSlots);
    }

    [Fact]
    public void ManualDuplexBooklet_8Pages_ProducesSaddleStitchPairs()
    {
        var pages = Enumerable.Range(1, 8).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplexBooklet,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Equal(2, plan.Pass2Sheets.Count);

        Assert.Equal(new int?[] { 8, 1 }, plan.Pass1Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 2, 7 }, plan.Pass2Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 6, 3 }, plan.Pass1Sheets[1].PageSlots);
        Assert.Equal(new int?[] { 4, 5 }, plan.Pass2Sheets[1].PageSlots);
    }

    [Fact]
    public void ManualDuplex1Up_5Pages_SetsRemoveLastSheetBeforePass2True()
    {
        var pages = Enumerable.Range(1, 5).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex1Up,
            ReversePass2Order = true
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(3, plan.Pass1Sheets.Count);
        Assert.Equal(2, plan.Pass2Sheets.Count);
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { 4 }, plan.Pass2Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 2 }, plan.Pass2Sheets[1].PageSlots);
    }

    [Fact]
    public void ManualDuplex1Up_3Pages_2Copies_SeparateCopies_InsertsBlankBackBetweenCopies()
    {
        var pages = new[] { 1, 2, 3 };
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex1Up,
            Copies = 2,
            CopyGrouping = CopyGroupingMode.SeparateCopies,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(4, plan.Pass1Sheets.Count); // [1], [3], [1], [3]
        Assert.Equal(3, plan.Pass2Sheets.Count); // [2], [null] (blank back for copy 1), [2]
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Null(plan.Pass2Sheets[1].PageSlots[0]);
    }

    [Fact]
    public void ManualDuplex1Up_3Pages_2Copies_MergeCopies_Fills3SheetsWithoutBlank()
    {
        var pages = new[] { 1, 2, 3 };
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex1Up,
            Copies = 2,
            CopyGrouping = CopyGroupingMode.MergeCopies,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        // Merged sequence: [1,2,3,1,2,3] -> 3 physical sheets, no blank back!
        Assert.Equal(3, plan.Pass1Sheets.Count);
        Assert.Equal(3, plan.Pass2Sheets.Count);
        Assert.False(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { 2 }, plan.Pass2Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 1 }, plan.Pass2Sheets[1].PageSlots);
        Assert.Equal(new int?[] { 3 }, plan.Pass2Sheets[2].PageSlots);
    }

    [Fact]
    public void ManualDuplex2UpSequential_5Pages_2Copies_SeparateCopies_KeepsCopiesIsolated()
    {
        var pages = Enumerable.Range(1, 5).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            Copies = 2,
            CopyGrouping = CopyGroupingMode.SeparateCopies,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        Assert.Equal(4, plan.Pass1Sheets.Count);
        Assert.Equal(3, plan.Pass2Sheets.Count); // copy1: [3,4] + [null,null]; copy2: [3,4]
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { null, null }, plan.Pass2Sheets[1].PageSlots);
    }

    [Fact]
    public void ManualDuplex2UpSequential_5Pages_2Copies_MergeCopies_PacksContinuously()
    {
        var pages = Enumerable.Range(1, 5).ToArray();
        var opts = new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            Copies = 2,
            CopyGrouping = CopyGroupingMode.MergeCopies,
            ReversePass2Order = false
        };

        var plan = _svc.BuildPlan(pages, opts);

        // Merged: 10 pages -> Sheet1: [1,2]/[3,4], Sheet2: [5,1]/[2,3], Sheet3: [4,5]/none
        Assert.Equal(3, plan.Pass1Sheets.Count);
        Assert.Equal(2, plan.Pass2Sheets.Count);
        Assert.True(plan.RemoveLastSheetBeforePass2);
        Assert.Equal(new int?[] { 5, 1 }, plan.Pass1Sheets[1].PageSlots);
        Assert.Equal(new int?[] { 2, 3 }, plan.Pass2Sheets[1].PageSlots);
    }

    [Fact]
    public void OrientationOverride_PortraitAndLandscape_UpdatesIsLandscapeAndRotate180()
    {
        var pages = new[] { 1, 2, 3, 4 };
        var portrait2Up = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            Orientation = PaperOrientation.Portrait,
            FlipEdge = DuplexFlipEdge.LongEdge
        });

        Assert.False(portrait2Up.Pass1Sheets[0].IsLandscape);
        Assert.False(portrait2Up.Pass2Sheets[0].Rotate180);

        var landscape1Up = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex1Up,
            Orientation = PaperOrientation.Landscape,
            FlipEdge = DuplexFlipEdge.LongEdge
        });

        Assert.True(landscape1Up.Pass1Sheets[0].IsLandscape);
        Assert.True(landscape1Up.Pass2Sheets[0].Rotate180);
    }

    [Fact]
    public void SideFilter_OddSidesOnly_2Up_ReturnsPass1SidesOnly()
    {
        var pages = Enumerable.Range(1, 8).ToArray();
        var plan = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided2Up,
            SideFilter = PrintSideFilter.OddSidesOnly
        });

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Empty(plan.Pass2Sheets);
        Assert.Equal(new int?[] { 1, 2 }, plan.Pass1Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 5, 6 }, plan.Pass1Sheets[1].PageSlots);
    }

    [Fact]
    public void SideFilter_EvenSidesOnly_2Up_ReturnsPass2SidesOnly()
    {
        var pages = Enumerable.Range(1, 8).ToArray();
        var plan = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
            SideFilter = PrintSideFilter.EvenSidesOnly,
            ReversePass2Order = true
        });

        Assert.Equal(2, plan.Pass1Sheets.Count);
        Assert.Empty(plan.Pass2Sheets);
        Assert.Equal(1, plan.Pass1Sheets[0].PassNumber);
        Assert.Equal(new int?[] { 7, 8 }, plan.Pass1Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 3, 4 }, plan.Pass1Sheets[1].PageSlots);
    }

    [Fact]
    public void SideFilter_OddAndEven_1Up_WorksInSingleSidedMode()
    {
        var pages = Enumerable.Range(1, 5).ToArray();
        var oddPlan = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided1Up,
            SideFilter = PrintSideFilter.OddSidesOnly
        });
        var evenPlan = _svc.BuildPlan(pages, new PrintOptions
        {
            LayoutMode = PrintLayoutMode.SingleSided1Up,
            SideFilter = PrintSideFilter.EvenSidesOnly,
            ReversePass2Order = false
        });

        Assert.Equal(3, oddPlan.Pass1Sheets.Count); // 1, 3, 5
        Assert.Equal(2, evenPlan.Pass1Sheets.Count); // 2, 4
        Assert.Equal(new int?[] { 2 }, evenPlan.Pass1Sheets[0].PageSlots);
        Assert.Equal(new int?[] { 4 }, evenPlan.Pass1Sheets[1].PageSlots);
    }

    [Fact]
    public async Task CompositeDocumentSource_MapsPagesAcrossChildDocuments()
    {
        var doc1 = new StubDocSource("a.pdf", 2);
        var doc2 = new StubDocSource("b.pdf", 3);
        using var composite = new CompositeDocumentSource([doc1, doc2]);

        Assert.Equal(5, composite.PageCount);
        using var b1 = await composite.RenderPageAsync(1, 72, CancellationToken.None);
        using var b3 = await composite.RenderPageAsync(3, 72, CancellationToken.None);
        using var b5 = await composite.RenderPageAsync(5, 72, CancellationToken.None);

        Assert.Equal(new[] { 1 }, doc1.RenderedPages);
        Assert.Equal(new[] { 1, 3 }, doc2.RenderedPages);
    }

    [Fact]
    public void AutoOrientation_1Up_LandscapePage_UsesLandscapeSheet()
    {
        var plan = _svc.BuildPlan(
            [1, 2],
            new PrintOptions { LayoutMode = PrintLayoutMode.SingleSided1Up, Orientation = PaperOrientation.Auto },
            _ => true);

        Assert.All(plan.Pass1Sheets, s => Assert.True(s.IsLandscape));
    }

    [Fact]
    public void AutoOrientation_1Up_MixedPages_SingleSided_OrientsEachSheetIndividually()
    {
        // Page 1 portrait, Page 2 landscape, Page 3 portrait
        var plan = _svc.BuildPlan(
            [1, 2, 3],
            new PrintOptions { LayoutMode = PrintLayoutMode.SingleSided1Up, Orientation = PaperOrientation.Auto },
            p => p == 2);

        Assert.False(plan.Pass1Sheets[0].IsLandscape);
        Assert.True(plan.Pass1Sheets[1].IsLandscape);
        Assert.False(plan.Pass1Sheets[2].IsLandscape);
    }

    [Fact]
    public void AutoOrientation_2Up_LandscapeSlides_UsesPortraitSheet()
    {
        var plan = _svc.BuildPlan(
            [1, 2, 3, 4],
            new PrintOptions { LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential, Orientation = PaperOrientation.Auto },
            _ => true);

        Assert.False(plan.Pass1Sheets[0].IsLandscape);
        Assert.False(plan.Pass2Sheets[0].IsLandscape);
    }

    [Fact]
    public void AutoOrientation_2Up_PortraitPages_UsesLandscapeSheet()
    {
        var plan = _svc.BuildPlan(
            [1, 2, 3, 4],
            new PrintOptions { LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential, Orientation = PaperOrientation.Auto },
            _ => false);

        Assert.True(plan.Pass1Sheets[0].IsLandscape);
        Assert.True(plan.Pass2Sheets[0].IsLandscape);
    }

    private sealed class StubDocSource(string name, int count) : IDocumentSource
    {
        public string DisplayName => name;
        public string OriginalFilePath => name;
        public int PageCount => count;
        public List<int> RenderedPages { get; } = [];
        public bool IsPageLandscape(int oneBasedPageNumber) => false;

        public Task<SkiaSharp.SKBitmap> RenderPageAsync(int oneBasedPageNumber, int dpi, CancellationToken ct)
        {
            RenderedPages.Add(oneBasedPageNumber);
            return Task.FromResult(new SkiaSharp.SKBitmap(10, 10));
        }

        public void Dispose() { }
    }
}

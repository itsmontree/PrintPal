using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using Xunit;

namespace HpM1132Studio.Tests;

public class CheckpointServiceTests
{
    [Fact]
    public void SaveAndLoadCheckpoint_RoundTripsCorrectly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HpM1132CpTest_" + Guid.NewGuid().ToString("N"));
        var svc = new CheckpointService(tempDir);

        var cp = new PrintCheckpoint
        {
            FilePath = @"C:\docs\report.pdf",
            DisplayName = "report.pdf",
            CurrentPass = 2,
            NextSheetIndex = 3,
            TotalSheetsInPass = 10,
            Options = new PrintOptions
            {
                PrinterName = "HP LaserJet Professional M1132 MFP",
                LayoutMode = PrintLayoutMode.ManualDuplex2UpSequential,
                ImmediatePrintMode = true
            }
        };

        svc.SaveCheckpoint(cp);
        var loaded = svc.LoadCheckpoint();

        Assert.NotNull(loaded);
        Assert.Equal(cp.FilePath, loaded!.FilePath);
        Assert.Equal(2, loaded.CurrentPass);
        Assert.Equal(3, loaded.NextSheetIndex);
        Assert.Equal(PrintLayoutMode.ManualDuplex2UpSequential, loaded.Options.LayoutMode);

        svc.ClearCheckpoint();
        Assert.Null(svc.LoadCheckpoint());

        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
}

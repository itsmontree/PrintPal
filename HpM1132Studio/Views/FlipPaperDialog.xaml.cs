using HpM1132Studio.Core.Models;
using HpM1132Studio.Services;
using Microsoft.UI.Xaml.Controls;

namespace HpM1132Studio.Views;

public sealed partial class FlipPaperDialog : ContentDialog
{
    public FlipPaperDialog(DuplexFlipEdge flipEdge, bool removeLastSheetBeforePass2)
    {
        InitializeComponent();
        var loc = LocalizationService.Instance;

        Title = loc["FlipDialogTitle"];
        PrimaryButtonText = loc["FlipDialogConfirm"];
        CloseButtonText = loc["FlipDialogCancel"];

        Step1Text.Text = loc["FlipDialogStep1"];
        Step2Text.Text = loc["FlipDialogStep2"];
        FlipEdgeBadge.Text = flipEdge == DuplexFlipEdge.LongEdge
            ? loc["FlipLongEdge"]
            : loc["FlipShortEdge"];

        if (loc.CurrentLanguage == "en-US")
        {
            DiagramOutLabel.Text = "Top Output Bin\n(Face-down)";
            DiagramInLabel.Text = "Bottom Input Tray\n(Blank side up)";
        }

        if (removeLastSheetBeforePass2)
        {
            RemoveTopSheetBar.IsOpen = true;
            RemoveTopSheetBar.Message = loc["FlipDialogRemoveWarn"];
        }
    }
}

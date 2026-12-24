using System.Collections.ObjectModel;
using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using HpM1132Studio.Helpers;
using HpM1132Studio.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace HpM1132Studio.Views;

public sealed class ScannedPageItem
{
    public required ScannedPage Page { get; init; }
    public required BitmapImage Thumbnail { get; set; }
    public string Label { get; set; } = string.Empty;
}

public sealed partial class ScanPage : Page
{
    private readonly WiaScannerService _scanner = new();
    private readonly TwainScannerService _twain = new();
    private readonly CheckpointService _history = new();
    private readonly ObservableCollection<ScannedPageItem> _items = new();
    private IReadOnlyList<ScannerDeviceInfo> _devices = [];
    private CancellationTokenSource? _scanCts;
    private bool _isRefreshingScanners;
    private bool _isPanningPreview;
    private Windows.Foundation.Point _panStartPoint;
    private double _panStartH;
    private double _panStartV;

    public ScanPage()
    {
        InitializeComponent();
        PagesListView.ItemsSource = _items;

        DpiCombo.SelectedIndex = 3; // 300 DPI
        ColorCombo.SelectedIndex = 0; // Color
        ImageFormatCombo.SelectedIndex = 0; // PNG

        RefreshScanners();
        Loaded += (_, _) =>
        {
            if (!_devices.Any(d => d.UseTwain))
                RefreshScanners();
        };
        ApplyLocalizedStrings();
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyLocalizedStrings();
    }

    private void ApplyLocalizedStrings()
    {
        var loc = LocalizationService.Instance;
        ScannerLabel.Text = loc["ScanDevicesLabel"];
        DpiLabel.Text = loc["ScanDpiLabel"];
        ColorLabel.Text = loc["ScanColorLabel"];
        ((ComboBoxItem)ColorCombo.Items[0]).Content = loc["ColorModeColor"];
        ((ComboBoxItem)ColorCombo.Items[1]).Content = loc["ColorModeGray"];
        ((ComboBoxItem)ColorCombo.Items[2]).Content = loc["ColorModeBW"];

        ScanNowBtn.Content = loc["ScanNowBtn"];
        CancelScanBtn.Content = loc["CancelScanBtn"];
        ScanWiaDialogBtn.Content = loc["ScanWiaDialogBtn"];
        RotateLeftBtn.Label = loc["RotateLeft"];
        RotateRightBtn.Label = loc["RotateRight"];
        MoveLeftBtn.Label = loc["MoveLeft"];
        MoveRightBtn.Label = loc["MoveRight"];
        DeletePageBtn.Label = loc["DeletePage"];
        ClearAllBtn.Content = loc["ClearAll"];
        ExportPdfBtn.Content = loc["ExportPdf"];
        ExportImagesBtn.Content = loc["ExportImages"];
        EmptyScanHint.Text = loc["NoScannedPages"];
    }

    private async void RefreshScanners()
    {
        if (_isRefreshingScanners) return;
        _isRefreshingScanners = true;
        try
        {
            var twainDevices = await _twain.ListSourcesAsync();
            var wiaDevices = _scanner.ListScanners();

            var combined = new List<ScannerDeviceInfo>(twainDevices.Count + wiaDevices.Count);
            combined.AddRange(twainDevices);
            combined.AddRange(wiaDevices);
            _devices = combined;

            ScannerCombo.ItemsSource = _devices.Select(d => d.Name).ToList();
            if (_devices.Count > 0)
                ScannerCombo.SelectedIndex = 0;
            else
                ScannerCapsText.Text = string.Empty;
        }
        finally
        {
            _isRefreshingScanners = false;
        }
    }

    private async void ScannerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ScannerCombo.SelectedIndex < 0 || ScannerCombo.SelectedIndex >= _devices.Count)
        {
            ScannerCapsText.Text = string.Empty;
            return;
        }

        var device = _devices[ScannerCombo.SelectedIndex];
        if (device.UseTwain)
        {
            ScannerCapsText.Text = $"{LocalizationService.Instance["DriverCapsLabel"]} TWAIN 32-bit (24-bit Color, Gray, B&W)";
            return;
        }

        string caps = await _scanner.GetScannerCapabilitiesAsync(device.DeviceId);
        ScannerCapsText.Text = $"{LocalizationService.Instance["DriverCapsLabel"]} {caps}";
    }

    private void RefreshScannersBtn_Click(object sender, RoutedEventArgs e) => RefreshScanners();

    private void ScanPreviewScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ScanPreviewScrollViewer.ViewportWidth > 0 && ScanPreviewScrollViewer.ViewportHeight > 0)
        {
            SelectedScanImage.MaxWidth = Math.Max(220, ScanPreviewScrollViewer.ViewportWidth - 8);
            SelectedScanImage.MaxHeight = Math.Max(220, ScanPreviewScrollViewer.ViewportHeight - 8);
        }
    }

    private void ScanPreviewScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        ScanZoomResetBtn.Content = $"{Math.Round(ScanPreviewScrollViewer.ZoomFactor * 100)}%";
    }

    private void ScanZoomOutBtn_Click(object sender, RoutedEventArgs e)
    {
        float next = Math.Max(0.5f, ScanPreviewScrollViewer.ZoomFactor - 0.25f);
        ScanPreviewScrollViewer.ChangeView(null, null, next);
    }

    private void ScanZoomInBtn_Click(object sender, RoutedEventArgs e)
    {
        float next = Math.Min(4.0f, ScanPreviewScrollViewer.ZoomFactor + 0.25f);
        ScanPreviewScrollViewer.ChangeView(null, null, next);
    }

    private void ScanZoomResetBtn_Click(object sender, RoutedEventArgs e)
    {
        ScanPreviewScrollViewer.ChangeView(0, 0, 1.0f);
    }

    private void ScanPreviewPanHost_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse) return;
        var pt = e.GetCurrentPoint(ScanPreviewScrollViewer);
        if (!pt.Properties.IsLeftButtonPressed) return;

        _panStartPoint = pt.Position;
        _panStartH = ScanPreviewScrollViewer.HorizontalOffset;
        _panStartV = ScanPreviewScrollViewer.VerticalOffset;
        _isPanningPreview = true;
        ScanPreviewPanHost.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void ScanPreviewPanHost_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPanningPreview) return;
        var pt = e.GetCurrentPoint(ScanPreviewScrollViewer);
        double dx = pt.Position.X - _panStartPoint.X;
        double dy = pt.Position.Y - _panStartPoint.Y;

        double targetH = Math.Clamp(_panStartH - dx, 0, ScanPreviewScrollViewer.ScrollableWidth);
        double targetV = Math.Clamp(_panStartV - dy, 0, ScanPreviewScrollViewer.ScrollableHeight);
        ScanPreviewScrollViewer.ChangeView(targetH, targetV, null, disableAnimation: true);
        e.Handled = true;
    }

    private void ScanPreviewPanHost_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPanningPreview) return;
        _isPanningPreview = false;
        ScanPreviewPanHost.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void ScanPreviewPanHost_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isPanningPreview = false;
    }

    private async void ScanNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ScannerCombo.SelectedIndex < 0 || ScannerCombo.SelectedIndex >= _devices.Count)
        {
            ScanStatusText.Text = "No WIA scanner detected.";
            return;
        }

        var device = _devices[ScannerCombo.SelectedIndex];
        int dpi = int.Parse(((ComboBoxItem)DpiCombo.SelectedItem).Tag?.ToString() ?? "300");
        var color = Enum.Parse<ScanColorMode>(((ComboBoxItem)ColorCombo.SelectedItem).Tag?.ToString() ?? "Color");

        ScanNowBtn.IsEnabled = false;
        CancelScanBtn.IsEnabled = true;
        ScanRing.IsActive = true;
        ScanStatusText.Text = LocalizationService.Instance["ScanningStatus"];
        App.MainWindowInstance?.SetScanningBusy(true);

        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();

        var progress = new Progress<string>(msg =>
        {
            if (msg.StartsWith("BUSY_RETRY:", StringComparison.Ordinal) &&
                int.TryParse(msg.AsSpan("BUSY_RETRY:".Length), out int attempt))
            {
                ScanStatusText.Text = string.Format(LocalizationService.Instance["ScannerBusyRetry"], attempt);
            }
            else
            {
                ScanStatusText.Text = msg;
            }
        });

        try
        {
            var scanOptions = new ScanOptions { Dpi = dpi, ColorMode = color };
            ScannedPage? page = device.UseTwain
                ? await _twain.ScanPageAsync(device.DeviceId, scanOptions, _items.Count + 1, showUi: false, _scanCts.Token)
                : await _scanner.ScanPageAsync(device.DeviceId, scanOptions, _items.Count + 1, _scanCts.Token, progress);

            if (page == null)
            {
                ScanStatusText.Text = LocalizationService.Instance["ScanCancelled"];
                return;
            }

            var thumb = await BitmapConversionHelper.FromFilePathAsync(page.FilePath);
            var item = new ScannedPageItem
            {
                Page = page,
                Thumbnail = thumb,
                Label = $"#{_items.Count + 1} ({dpi} DPI)"
            };
            _items.Add(item);
            SelectedScanImage.Source = thumb;
            PagesListView.SelectedItem = item;
            PagesListView.ScrollIntoView(item);
            UpdateControlsState();
            ScanStatusText.Text = $"Scanned {page.WidthPx}×{page.HeightPx} px @ {dpi} DPI";
        }
        catch (OperationCanceledException)
        {
            ScanStatusText.Text = LocalizationService.Instance["ScanCancelled"];
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = ex.Message;
        }
        finally
        {
            App.MainWindowInstance?.SetScanningBusy(false);
            ScanNowBtn.IsEnabled = true;
            CancelScanBtn.IsEnabled = false;
            ScanRing.IsActive = false;
        }
    }

    private void CancelScanBtn_Click(object sender, RoutedEventArgs e)
    {
        _scanCts?.Cancel();
    }

    private async void ScanWiaDialogBtn_Click(object sender, RoutedEventArgs e)
    {
        int dpi = int.Parse(((ComboBoxItem)DpiCombo.SelectedItem).Tag?.ToString() ?? "300");
        var color = Enum.Parse<ScanColorMode>(((ComboBoxItem)ColorCombo.SelectedItem).Tag?.ToString() ?? "Color");

        ScanNowBtn.IsEnabled = false;
        ScanWiaDialogBtn.IsEnabled = false;
        ScanRing.IsActive = true;
        ScanStatusText.Text = LocalizationService.Instance["ScanningStatus"];
        App.MainWindowInstance?.SetScanningBusy(true);

        try
        {
            var twainDevice = _devices.FirstOrDefault(d => d.UseTwain);
            var page = twainDevice != null
                ? await _twain.ScanPageAsync(twainDevice.DeviceId, new ScanOptions { Dpi = dpi, ColorMode = color }, _items.Count + 1, showUi: true, CancellationToken.None)
                : await _scanner.ScanWithWiaDialogAsync(new ScanOptions { Dpi = dpi, ColorMode = color }, _items.Count + 1, CancellationToken.None);

            if (page == null)
            {
                ScanStatusText.Text = LocalizationService.Instance["ScanCancelled"];
                return;
            }

            var thumb = await BitmapConversionHelper.FromFilePathAsync(page.FilePath);
            var item = new ScannedPageItem
            {
                Page = page,
                Thumbnail = thumb,
                Label = $"#{_items.Count + 1} ({dpi} DPI)"
            };
            _items.Add(item);
            SelectedScanImage.Source = thumb;
            PagesListView.SelectedItem = item;
            PagesListView.ScrollIntoView(item);
            UpdateControlsState();
            ScanStatusText.Text = $"Scanned {page.WidthPx}×{page.HeightPx} px (WIA Dialog)";
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = ex.Message;
        }
        finally
        {
            App.MainWindowInstance?.SetScanningBusy(false);
            ScanNowBtn.IsEnabled = true;
            ScanWiaDialogBtn.IsEnabled = true;
            ScanRing.IsActive = false;
        }
    }

    private async void PagesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PagesListView.SelectedItem is ScannedPageItem item)
            SelectedScanImage.Source = await BitmapConversionHelper.FromFilePathAsync(item.Page.FilePath);
        else
            SelectedScanImage.Source = null;

        UpdateControlsState();
    }

    private void RotateLeftBtn_Click(object sender, RoutedEventArgs e) => RotateSelected(-90);
    private void RotateRightBtn_Click(object sender, RoutedEventArgs e) => RotateSelected(90);

    private async void RotateSelected(int deg)
    {
        if (PagesListView.SelectedItem is not ScannedPageItem item) return;
        _scanner.RotatePage(item.Page, deg);
        var fresh = await BitmapConversionHelper.FromFilePathAsync(item.Page.FilePath);
        item.Thumbnail = fresh;
        SelectedScanImage.Source = fresh;
        int idx = _items.IndexOf(item);
        _items[idx] = item;
        PagesListView.SelectedIndex = idx;
    }

    private void MoveLeftBtn_Click(object sender, RoutedEventArgs e)
    {
        int idx = PagesListView.SelectedIndex;
        if (idx <= 0) return;
        _items.Move(idx, idx - 1);
        RelabelPages();
    }

    private void MoveRightBtn_Click(object sender, RoutedEventArgs e)
    {
        int idx = PagesListView.SelectedIndex;
        if (idx < 0 || idx >= _items.Count - 1) return;
        _items.Move(idx, idx + 1);
        RelabelPages();
    }

    private void DeletePageBtn_Click(object sender, RoutedEventArgs e)
    {
        int idx = PagesListView.SelectedIndex;
        if (idx < 0) return;
        _items.RemoveAt(idx);
        RelabelPages();
        if (_items.Count > 0)
            PagesListView.SelectedIndex = Math.Min(idx, _items.Count - 1);
        UpdateControlsState();
    }

    private void ClearAllBtn_Click(object sender, RoutedEventArgs e)
    {
        _items.Clear();
        SelectedScanImage.Source = null;
        UpdateControlsState();
    }

    private void RelabelPages()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            _items[i].Page.PageNumber = i + 1;
            _items[i].Label = $"#{i + 1} ({_items[i].Page.Dpi} DPI)";
        }
    }

    private void UpdateControlsState()
    {
        bool hasAny = _items.Count > 0;
        bool hasSel = PagesListView.SelectedItem != null;
        EmptyScanHint.Visibility = hasAny ? Visibility.Collapsed : Visibility.Visible;

        RotateLeftBtn.IsEnabled = hasSel;
        RotateRightBtn.IsEnabled = hasSel;
        MoveLeftBtn.IsEnabled = hasSel && PagesListView.SelectedIndex > 0;
        MoveRightBtn.IsEnabled = hasSel && PagesListView.SelectedIndex < _items.Count - 1;
        DeletePageBtn.IsEnabled = hasSel;

        ExportPdfBtn.IsEnabled = hasAny;
        ExportImagesBtn.IsEnabled = hasAny;
        ClearAllBtn.IsEnabled = hasAny;
    }

    private async void ExportPdfBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0) return;

        var picker = new FileSavePicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindowInstance!));
        picker.FileTypeChoices.Add("PDF Document", [".pdf"]);
        picker.SuggestedFileName = $"Scan_{DateTime.Now:yyyyMMdd_HHmm}";

        var file = await picker.PickSaveFileAsync();
        if (file == null) return;

        await _scanner.ExportToPdfAsync(_items.Select(i => i.Page).ToList(), file.Path);
        _history.AppendHistory(new JobHistoryEntry
        {
            JobType = "Scan",
            Title = Path.GetFileName(file.Path),
            Target = "PDF",
            PageCount = _items.Count,
            Status = "Saved"
        });
        ScanStatusText.Text = $"Saved PDF: {file.Path}";
    }

    private async void ExportImagesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0) return;

        var picker = new FolderPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindowInstance!));
        picker.FileTypeFilter.Add("*");

        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;

        var fmt = Enum.Parse<ScanImageFormat>(((ComboBoxItem)ImageFormatCombo.SelectedItem).Tag?.ToString() ?? "Png");
        var saved = await _scanner.ExportToImagesAsync(
            _items.Select(i => i.Page).ToList(),
            folder.Path,
            $"Scan_{DateTime.Now:yyyyMMdd_HHmm}",
            fmt);

        _history.AppendHistory(new JobHistoryEntry
        {
            JobType = "Scan",
            Title = $"Scan_{DateTime.Now:yyyyMMdd_HHmm}",
            Target = fmt.ToString().ToUpperInvariant(),
            PageCount = saved.Count,
            Status = "Saved"
        });
        ScanStatusText.Text = $"Saved {saved.Count} image(s) to {folder.Path}";
    }
}

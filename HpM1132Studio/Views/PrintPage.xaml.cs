using System.Collections.ObjectModel;
using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using HpM1132Studio.Helpers;
using HpM1132Studio.Services;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace HpM1132Studio.Views;

public sealed class LoadedFileEntry
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public required IDocumentSource Source { get; init; }
    public string DisplayName => Source.DisplayName;
    public string PageCountText => $"{Source.PageCount}p";
}

public sealed partial class PrintPage : Page
{
    private readonly SpoolerMonitorService _spooler = new();
    private readonly DocumentSourceService _docLoader = new();
    private readonly SheetImpositionService _imposition = new();
    private readonly SheetCompositor _compositor = new();
    private readonly CheckpointService _checkpoints = new();
    private readonly StreamingPrintEngine _engine;

    private readonly ObservableCollection<LoadedFileEntry> _loadedFiles = new();
    private IDocumentSource? _activePreviewSource;
    private PrintPlan? _plan;
    private int _previewPass = 1;
    private int _previewSheetIdx = 0;
    private bool _isInitializing = true;
    private bool _updatingMarginPreset;
    private bool _isPanningPreview;
    private Windows.Foundation.Point _panStartPoint;
    private double _panStartH;
    private double _panStartV;
    private readonly DispatcherTimer _printerStatusTimer;

    public PrintPage()
    {
        InitializeComponent();
        var backend = new GdiPrintBackend(_spooler);
        _engine = new StreamingPrintEngine(_compositor, backend, _checkpoints);
        _engine.ProgressChanged += Engine_ProgressChanged;

        FilesListView.ItemsSource = _loadedFiles;

        LoadPrinters();
        LayoutModeCombo.SelectedIndex = 0; // SingleSided1Up (Default)
        DuplexOptionsPanel.Visibility = Visibility.Collapsed;
        TwoUpGapPanel.Visibility = Visibility.Collapsed;
        SideFilterCombo.SelectedIndex = 0; // AllSides
        OrientationCombo.SelectedIndex = 0; // Auto
        FlipEdgeCombo.SelectedIndex = 0;   // LongEdge
        PaperSizeCombo.SelectedIndex = 0;  // A4
        CopyGroupingCombo.SelectedIndex = 0; // SeparateCopies
        MarginPresetCombo.SelectedIndex = 0; // Safe 4.2mm
        MultiFileModeCombo.SelectedIndex = 0; // SequentialPerFile
        ImmediatePrintToggle.IsOn = AppSettingsService.Instance.Current.DefaultImmediatePrint;

        ApplyLocalizedStrings();
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyLocalizedStrings();
        _isInitializing = false;

        _printerStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _printerStatusTimer.Tick += (_, _) => UpdateSelectedPrinterBadge();
        Loaded += (_, _) =>
        {
            _printerStatusTimer.Start();
            if (App.MainWindowInstance != null)
                App.MainWindowInstance.DeviceBusyChanged += MainWindow_DeviceBusyChanged;
            UpdateSelectedPrinterBadge();
        };
        Unloaded += (_, _) =>
        {
            _printerStatusTimer.Stop();
            if (App.MainWindowInstance != null)
                App.MainWindowInstance.DeviceBusyChanged -= MainWindow_DeviceBusyChanged;
        };

        UpdateCopyGroupingVisibility();
        CheckForUnfinishedCheckpoint();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string param)
        {
            if (param == "resume")
                await ResumeFromCheckpointAsync();
            else if (File.Exists(param))
                await AppendFilesAsync([param]);
        }
    }

    private void ApplyLocalizedStrings()
    {
        var loc = LocalizationService.Instance;
        SelectFileBtn.Content = loc["AddFilesBtn"];
        ClearFilesBtn.Content = loc["ClearFilesBtn"];
        DropHintText.Text = loc["DropHint"];
        if (_loadedFiles.Count == 0)
            FileNameText.Text = loc["NoFileLoaded"];

        MultiFileModeLabel.Text = loc["MultiFileModeLabel"];
        ((ComboBoxItem)MultiFileModeCombo.Items[0]).Content = loc["MultiFileSequential"];
        ((ComboBoxItem)MultiFileModeCombo.Items[1]).Content = loc["MultiFileMerged"];

        PreviewTitleText.Text = loc["PreviewTitle"];
        Pass1Toggle.Content = loc["Pass1"];
        Pass2Toggle.Content = loc["Pass2"];
        PrevSheetBtn.Content = loc["PrevSheet"];
        NextSheetBtn.Content = loc["NextSheet"];
        OddSheetWarnBar.Message = loc["RemoveLastSheetWarn"];

        PrinterLabel.Text = loc["PrinterLabel"];
        LayoutModeLabel.Text = loc["LayoutModeLabel"];

        ((ComboBoxItem)LayoutModeCombo.Items[0]).Content = loc["ModeSingle1Up"];
        ((ComboBoxItem)LayoutModeCombo.Items[1]).Content = loc["ModeSingle2Up"];
        ((ComboBoxItem)LayoutModeCombo.Items[2]).Content = loc["ModeDuplex1Up"];
        ((ComboBoxItem)LayoutModeCombo.Items[3]).Content = loc["ModeDuplex2Up"];
        ((ComboBoxItem)LayoutModeCombo.Items[4]).Content = loc["ModeBooklet"];

        SideFilterLabel.Text = loc["SideFilterLabel"];
        ((ComboBoxItem)SideFilterCombo.Items[0]).Content = loc["SideFilterAll"];
        ((ComboBoxItem)SideFilterCombo.Items[1]).Content = loc["SideFilterOdd"];
        ((ComboBoxItem)SideFilterCombo.Items[2]).Content = loc["SideFilterEven"];

        OrientationLabel.Text = loc["OrientationLabel"];
        ((ComboBoxItem)OrientationCombo.Items[0]).Content = loc["OrientationAuto"];
        ((ComboBoxItem)OrientationCombo.Items[1]).Content = loc["OrientationPortrait"];
        ((ComboBoxItem)OrientationCombo.Items[2]).Content = loc["OrientationLandscape"];

        FlipEdgeLabel.Text = loc["FlipEdgeLabel"];
        ((ComboBoxItem)FlipEdgeCombo.Items[0]).Content = loc["FlipLongEdge"];
        ((ComboBoxItem)FlipEdgeCombo.Items[1]).Content = loc["FlipShortEdge"];
        ReversePass2Check.Content = loc["ReversePass2"];

        PageRangeLabel.Text = loc["PageRangeLabel"];
        PageRangeBox.PlaceholderText = loc["PageRangePlaceholder"];
        CopiesLabel.Text = loc["CopiesLabel"];
        CopyGroupingLabel.Text = loc["CopyGroupingLabel"];
        ((ComboBoxItem)CopyGroupingCombo.Items[0]).Content = loc["CopyGroupingSeparate"];
        ((ComboBoxItem)CopyGroupingCombo.Items[1]).Content = loc["CopyGroupingMerge"];
        PaperSizeLabel.Text = loc["PaperSizeLabel"];

        MarginsExpander.Header = loc["MarginsLabel"];
        ((ComboBoxItem)MarginPresetCombo.Items[0]).Content = loc["MarginPresetSafe"];
        ((ComboBoxItem)MarginPresetCombo.Items[1]).Content = loc["MarginPresetNone"];
        ((ComboBoxItem)MarginPresetCombo.Items[2]).Content = loc["MarginPresetStandard"];
        ((ComboBoxItem)MarginPresetCombo.Items[3]).Content = loc["MarginPresetCustom"];
        MarginTopBox.Header = loc["MarginTop"];
        MarginBottomBox.Header = loc["MarginBottom"];
        MarginLeftBox.Header = loc["MarginLeft"];
        MarginRightBox.Header = loc["MarginRight"];
        TwoUpGapBox.Header = loc["TwoUpGapLabel"];

        ImmediatePrintToggle.Header = loc["ImmediatePrintLabel"];
        ToolTipService.SetToolTip(ImmediatePrintToggle, loc["ImmediatePrintDesc"]);
        ForcePrintToggle.Header = loc["ForcePrintToggle"];
        ToolTipService.SetToolTip(ForcePrintToggle, loc["ForcePrintDesc"]);

        StartPrintBtn.Content = loc["StartPrint"];
        PausePrintBtn.Content = loc["PausePrint"];
        CancelPrintBtn.Content = loc["CancelPrint"];

        CheckpointBar.Title = loc["CheckpointFoundTitle"];
        ResumeCheckpointBtn.Content = loc["ResumeBtn"];
        DiscardCheckpointBtn.Content = loc["DiscardBtn"];

        OutOfPaperBar.Title = loc["OutOfPaperTitle"];
        ContinueSheetBtn.Content = loc["ContinueFromSheet"];
        StepBackSheetBtn.Content = loc["StepBackAndContinue"];
        ForcePrintNowBtn.Content = loc["ForcePrintNowBtn"];
        CancelPausedBtn.Content = loc["CancelPrint"];

        UpdateSelectedPrinterBadge();
    }

    private void LoadPrinters()
    {
        var printers = _spooler.GetInstalledPrinters();
        PrinterCombo.ItemsSource = printers;

        string preferred = AppSettingsService.Instance.Current.DefaultPrinter;
        if (!string.IsNullOrEmpty(preferred) && printers.Contains(preferred))
            PrinterCombo.SelectedItem = preferred;
        else if (printers.Count > 0)
            PrinterCombo.SelectedIndex = 0;

        UpdateSelectedPrinterBadge();
    }

    private void PrinterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelectedPrinterBadge();
        if (!_isInitializing) RebuildPlanAndPreview();
    }

    private void MainWindow_DeviceBusyChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(UpdateSelectedPrinterBadge);
    }

    private void UpdateSelectedPrinterBadge()
    {
        var loc = LocalizationService.Instance;
        string? printerName = PrinterCombo.SelectedItem as string;
        App.MainWindowInstance?.SetSelectedPrinter(printerName);

        if (string.IsNullOrWhiteSpace(printerName))
        {
            PrinterStatusDot.Fill = new SolidColorBrush(Colors.Gray);
            PrinterStatusText.Text = loc["StatusUnknown"];
            return;
        }

        var info = _spooler.GetPrinterStatus(printerName);
        bool isBusy = App.MainWindowInstance?.IsDeviceBusy ?? false;
        var effectiveState = (info.HealthState == PrinterHealthState.Ready && isBusy)
            ? PrinterHealthState.Printing
            : info.HealthState;

        var (color, stateText) = effectiveState switch
        {
            PrinterHealthState.Ready => (ColorHelper.FromArgb(255, 16, 124, 16), $"{loc["OnlineBadge"]} - {loc["StatusReady"]}"),
            PrinterHealthState.Printing => (ColorHelper.FromArgb(255, 0, 120, 212), $"{loc["OnlineBadge"]} - {loc["StatusBusy"]}"),
            PrinterHealthState.PaperOut => (ColorHelper.FromArgb(255, 202, 80, 16), $"{loc["OnlineBadge"]} - {loc["StatusPaperOut"]}"),
            PrinterHealthState.PaperJam => (ColorHelper.FromArgb(255, 197, 15, 31), $"{loc["OnlineBadge"]} - {loc["StatusPaperJam"]}"),
            PrinterHealthState.Offline => (ColorHelper.FromArgb(255, 128, 128, 128), loc["OfflineBadge"]),
            PrinterHealthState.Error => (ColorHelper.FromArgb(255, 197, 15, 31), $"{loc["OnlineBadge"]} - {loc["StatusError"]}"),
            _ => (ColorHelper.FromArgb(255, 128, 128, 128), loc["StatusUnknown"])
        };

        PrinterStatusDot.Fill = new SolidColorBrush(color);
        PrinterStatusText.Text = stateText;
    }

    private void CheckForUnfinishedCheckpoint()
    {
        var cp = _checkpoints.LoadCheckpoint();
        if (cp != null && File.Exists(cp.FilePath))
        {
            var loc = LocalizationService.Instance;
            CheckpointBar.Message = string.Format(
                loc["CheckpointFoundMsg"],
                cp.DisplayName,
                cp.CurrentPass,
                cp.NextSheetIndex + 1,
                Math.Max(1, cp.TotalSheetsInPass));
            CheckpointBar.IsOpen = true;
        }
    }

    private void RefreshPrintersBtn_Click(object sender, RoutedEventArgs e) => LoadPrinters();

    private async void SelectFileBtn_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hwnd = WindowNative.GetWindowHandle(App.MainWindowInstance!);
        InitializeWithWindow.Initialize(picker, hwnd);

        foreach (var ext in new[] { ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx" })
            picker.FileTypeFilter.Add(ext);

        var files = await picker.PickMultipleFilesAsync();
        if (files != null && files.Count > 0)
        {
            await AppendFilesAsync(files.Select(f => f.Path).ToList());
        }
    }

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
            e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private async void Page_Drop(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var paths = items.OfType<StorageFile>().Select(f => f.Path).ToList();
            if (paths.Count > 0)
                await AppendFilesAsync(paths);
        }
    }

    private async Task AppendFilesAsync(IReadOnlyList<string> paths)
    {
        try
        {
            App.MainWindowInstance?.SetLoadingState(true, LocalizationService.Instance["LoadingProgress"] + "...");

            var statusProgress = new Progress<string>(msg => App.MainWindowInstance?.SetPrintStatusMessage(msg));
            foreach (var path in paths)
            {
                var doc = await _docLoader.OpenAsync([path], statusProgress);
                _loadedFiles.Add(new LoadedFileEntry { Source = doc });
            }

            RefreshFilesUi();
            if (FilesListView.SelectedIndex < 0 && _loadedFiles.Count > 0)
                FilesListView.SelectedIndex = 0;

            App.MainWindowInstance?.SetPrintStatusMessage(string.Empty);
            RebuildPlanAndPreview();
        }
        catch (Exception ex)
        {
            App.MainWindowInstance?.SetPrintStatusMessage(ex.Message);
        }
        finally
        {
            App.MainWindowInstance?.SetLoadingState(false);
        }
    }

    private void RefreshFilesUi()
    {
        bool hasFiles = _loadedFiles.Count > 0;
        FilesListView.Visibility = hasFiles ? Visibility.Visible : Visibility.Collapsed;
        DropHintText.Visibility = hasFiles ? Visibility.Collapsed : Visibility.Visible;
        ClearFilesBtn.IsEnabled = hasFiles;
        MultiFileModePanel.Visibility = _loadedFiles.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        if (!hasFiles)
        {
            FileNameText.Text = LocalizationService.Instance["NoFileLoaded"];
            PreviewImage.Source = null;
            SheetInfoText.Text = "-";
            OddSheetWarnBar.IsOpen = false;
        }
        else
        {
            int totalPages = _loadedFiles.Sum(f => f.Source.PageCount);
            FileNameText.Text = $"{_loadedFiles.Count} file(s) — {totalPages} pages";
        }
    }

    private void FilesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing) RebuildPlanAndPreview();
    }

    private void MoveFileUpBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            int idx = IndexOfFile(id);
            if (idx > 0)
            {
                _loadedFiles.Move(idx, idx - 1);
                FilesListView.SelectedIndex = idx - 1;
                RebuildPlanAndPreview();
            }
        }
    }

    private void MoveFileDownBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            int idx = IndexOfFile(id);
            if (idx >= 0 && idx < _loadedFiles.Count - 1)
            {
                _loadedFiles.Move(idx, idx + 1);
                FilesListView.SelectedIndex = idx + 1;
                RebuildPlanAndPreview();
            }
        }
    }

    private void RemoveFileBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            int idx = IndexOfFile(id);
            if (idx >= 0)
            {
                var entry = _loadedFiles[idx];
                _loadedFiles.RemoveAt(idx);
                entry.Source.Dispose();
                RefreshFilesUi();
                if (_loadedFiles.Count > 0)
                    FilesListView.SelectedIndex = Math.Min(idx, _loadedFiles.Count - 1);
                RebuildPlanAndPreview();
            }
        }
    }

    private void ClearFilesBtn_Click(object sender, RoutedEventArgs e)
    {
        ClearAllLoadedFiles();
    }

    private void ClearAllLoadedFiles()
    {
        foreach (var f in _loadedFiles)
            f.Source.Dispose();
        _loadedFiles.Clear();
        _activePreviewSource = null;
        _plan = null;
        RefreshFilesUi();
    }

    private int IndexOfFile(string id)
    {
        for (int i = 0; i < _loadedFiles.Count; i++)
            if (_loadedFiles[i].Id == id) return i;
        return -1;
    }

    private PrintOptions BuildCurrentOptions()
    {
        string modeTag = (LayoutModeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ManualDuplex2UpSequential";
        string sideTag = (SideFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "AllSides";
        string orientTag = (OrientationCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
        string flipTag = (FlipEdgeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "LongEdge";
        string paperTag = (PaperSizeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "A4";
        string copyGroupTag = (CopyGroupingCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "SeparateCopies";
        string multiTag = (MultiFileModeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "SequentialPerFile";

        double SafeVal(NumberBox box, double fallback) =>
            double.IsNaN(box.Value) ? fallback : Math.Max(0, box.Value);

        return new PrintOptions
        {
            PrinterName = PrinterCombo.SelectedItem as string ?? string.Empty,
            LayoutMode = Enum.Parse<PrintLayoutMode>(modeTag),
            SideFilter = Enum.Parse<PrintSideFilter>(sideTag),
            Orientation = Enum.Parse<PaperOrientation>(orientTag),
            FlipEdge = Enum.Parse<DuplexFlipEdge>(flipTag),
            PaperSize = Enum.Parse<PaperSizeKind>(paperTag),
            CopyGrouping = Enum.Parse<CopyGroupingMode>(copyGroupTag),
            MultiFileMode = Enum.Parse<MultiFilePrintMode>(multiTag),
            MarginTopMm = SafeVal(MarginTopBox, 4.2),
            MarginBottomMm = SafeVal(MarginBottomBox, 4.2),
            MarginLeftMm = SafeVal(MarginLeftBox, 4.2),
            MarginRightMm = SafeVal(MarginRightBox, 4.2),
            TwoUpGapMm = SafeVal(TwoUpGapBox, 4.0),
            Copies = (int)Math.Max(1, double.IsNaN(CopiesBox.Value) ? 1 : CopiesBox.Value),
            PageRange = PageRangeBox.Text,
            ReversePass2Order = ReversePass2Check.IsChecked ?? true,
            ImmediatePrintMode = ImmediatePrintToggle.IsOn,
            ForcePrintNoWait = ForcePrintToggle.IsOn,
            PrintDpi = 300
        };
    }

    private IDocumentSource? ResolvePreviewSource(PrintOptions options)
    {
        if (_loadedFiles.Count == 0) return null;
        if (_loadedFiles.Count > 1 && options.MultiFileMode == MultiFilePrintMode.MergedSingleBatch)
            return new CompositeDocumentSource(_loadedFiles.Select(f => f.Source).ToList(), ownsChildren: false);

        if (FilesListView.SelectedItem is LoadedFileEntry selected)
            return selected.Source;

        return _loadedFiles[0].Source;
    }

    private void RebuildPlanAndPreview()
    {
        var options = BuildCurrentOptions();
        _activePreviewSource = ResolvePreviewSource(options);
        if (_activePreviewSource == null) return;

        try
        {
            var pages = PageRangeParser.Parse(options.PageRange, _activePreviewSource.PageCount);
            _plan = _imposition.BuildPlan(pages, options, _activePreviewSource.IsPageLandscape);

            Pass2Toggle.IsEnabled = _plan.IsManualDuplex;
            if (!_plan.IsManualDuplex && _previewPass == 2)
            {
                _previewPass = 1;
                Pass1Toggle.IsChecked = true;
                Pass2Toggle.IsChecked = false;
            }

            OddSheetWarnBar.IsOpen = _plan.RemoveLastSheetBeforePass2;
            _previewSheetIdx = 0;
            _ = RenderPreviewAsync();
        }
        catch (Exception ex)
        {
            SheetInfoText.Text = ex.Message;
        }
    }

    private async Task RenderPreviewAsync()
    {
        if (_activePreviewSource == null || _plan == null) return;

        var sheets = _previewPass == 1 ? _plan.Pass1Sheets : _plan.Pass2Sheets;
        if (sheets.Count == 0)
        {
            PreviewImage.Source = null;
            SheetInfoText.Text = "-";
            return;
        }

        _previewSheetIdx = Math.Clamp(_previewSheetIdx, 0, sheets.Count - 1);
        var sheet = sheets[_previewSheetIdx];
        var options = BuildCurrentOptions();

        SheetInfoText.Text = $"Pass {_previewPass} — {_previewSheetIdx + 1}/{sheets.Count}  {sheet.FormatSlotsLabel()}";
        PrevSheetBtn.IsEnabled = _previewSheetIdx > 0;
        NextSheetBtn.IsEnabled = _previewSheetIdx < sheets.Count - 1;

        PreviewLoadingRing.IsActive = true;
        try
        {
            using var skBmp = await _compositor.ComposeSheetAsync(_activePreviewSource, sheet, options, 150, drawMarginGuide: true, CancellationToken.None);
            PreviewImage.Source = await BitmapConversionHelper.ToSoftwareBitmapSourceAsync(skBmp);
        }
        finally
        {
            PreviewLoadingRing.IsActive = false;
        }
    }

    private void PreviewScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (PreviewScrollViewer.ViewportWidth > 0 && PreviewScrollViewer.ViewportHeight > 0)
        {
            PreviewImage.MaxWidth = Math.Max(220, PreviewScrollViewer.ViewportWidth - 8);
            PreviewImage.MaxHeight = Math.Max(220, PreviewScrollViewer.ViewportHeight - 8);
        }
    }

    private void PreviewScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        ZoomResetBtn.Content = $"{Math.Round(PreviewScrollViewer.ZoomFactor * 100)}%";
    }

    private void ZoomOutBtn_Click(object sender, RoutedEventArgs e)
    {
        float next = Math.Max(0.5f, PreviewScrollViewer.ZoomFactor - 0.25f);
        PreviewScrollViewer.ChangeView(null, null, next);
    }

    private void ZoomInBtn_Click(object sender, RoutedEventArgs e)
    {
        float next = Math.Min(4.0f, PreviewScrollViewer.ZoomFactor + 0.25f);
        PreviewScrollViewer.ChangeView(null, null, next);
    }

    private void ZoomResetBtn_Click(object sender, RoutedEventArgs e)
    {
        PreviewScrollViewer.ChangeView(0, 0, 1.0f);
    }

    private void PreviewPanHost_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse) return;
        var pt = e.GetCurrentPoint(PreviewScrollViewer);
        if (!pt.Properties.IsLeftButtonPressed) return;

        _panStartPoint = pt.Position;
        _panStartH = PreviewScrollViewer.HorizontalOffset;
        _panStartV = PreviewScrollViewer.VerticalOffset;
        _isPanningPreview = true;
        PreviewPanHost.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void PreviewPanHost_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPanningPreview) return;
        var pt = e.GetCurrentPoint(PreviewScrollViewer);
        double dx = pt.Position.X - _panStartPoint.X;
        double dy = pt.Position.Y - _panStartPoint.Y;

        double targetH = Math.Clamp(_panStartH - dx, 0, PreviewScrollViewer.ScrollableWidth);
        double targetV = Math.Clamp(_panStartV - dy, 0, PreviewScrollViewer.ScrollableHeight);
        PreviewScrollViewer.ChangeView(targetH, targetV, null, disableAnimation: true);
        e.Handled = true;
    }

    private void PreviewPanHost_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPanningPreview) return;
        _isPanningPreview = false;
        PreviewPanHost.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void PreviewPanHost_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isPanningPreview = false;
    }

    private void LayoutModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string modeTag = (LayoutModeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
        bool isDuplex = modeTag.StartsWith("ManualDuplex", StringComparison.Ordinal);
        bool isTwoUp = modeTag is "SingleSided2Up" or "ManualDuplex2UpSequential" or "ManualDuplexBooklet";
        DuplexOptionsPanel.Visibility = isDuplex ? Visibility.Visible : Visibility.Collapsed;
        TwoUpGapPanel.Visibility = isTwoUp ? Visibility.Visible : Visibility.Collapsed;
        UpdateCopyGroupingVisibility();
        RebuildPlanAndPreview();
    }

    private void UpdateCopyGroupingVisibility()
    {
        string modeTag = (LayoutModeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
        int copies = (int)Math.Max(1, double.IsNaN(CopiesBox.Value) ? 1 : CopiesBox.Value);
        bool show = copies > 1 && modeTag != "ManualDuplexBooklet";
        CopyGroupingPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void MarginPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _updatingMarginPreset) return;
        string tag = (MarginPresetCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Custom";
        if (tag == "Custom") return;

        double val = tag switch
        {
            "Safe" => 4.2,
            "None" => 0.0,
            "Standard" => 10.0,
            _ => 4.2
        };

        _updatingMarginPreset = true;
        MarginTopBox.Value = val;
        MarginBottomBox.Value = val;
        MarginLeftBox.Value = val;
        MarginRightBox.Value = val;
        _updatingMarginPreset = false;
        RebuildPlanAndPreview();
    }

    private void MarginBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_isInitializing || _updatingMarginPreset) return;
        _updatingMarginPreset = true;
        MarginPresetCombo.SelectedIndex = 3; // Custom
        _updatingMarginPreset = false;
        RebuildPlanAndPreview();
    }

    private void Settings_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing) RebuildPlanAndPreview();
    }

    private void Settings_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitializing) RebuildPlanAndPreview();
    }

    private void PageRangeBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isInitializing) RebuildPlanAndPreview();
    }

    private void CopiesBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_isInitializing)
        {
            UpdateCopyGroupingVisibility();
            RebuildPlanAndPreview();
        }
    }

    private void ImmediatePrintToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppSettingsService.Instance.Current.DefaultImmediatePrint = ImmediatePrintToggle.IsOn;
        AppSettingsService.Instance.Save();
    }

    private void Pass1Toggle_Click(object sender, RoutedEventArgs e)
    {
        _previewPass = 1;
        Pass1Toggle.IsChecked = true;
        Pass2Toggle.IsChecked = false;
        _previewSheetIdx = 0;
        _ = RenderPreviewAsync();
    }

    private void Pass2Toggle_Click(object sender, RoutedEventArgs e)
    {
        _previewPass = 2;
        Pass1Toggle.IsChecked = false;
        Pass2Toggle.IsChecked = true;
        _previewSheetIdx = 0;
        _ = RenderPreviewAsync();
    }

    private void PrevSheetBtn_Click(object sender, RoutedEventArgs e)
    {
        _previewSheetIdx--;
        _ = RenderPreviewAsync();
    }

    private void NextSheetBtn_Click(object sender, RoutedEventArgs e)
    {
        _previewSheetIdx++;
        _ = RenderPreviewAsync();
    }

    private async void StartPrintBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedFiles.Count == 0) return;
        var options = BuildCurrentOptions();
        if (string.IsNullOrWhiteSpace(options.PrinterName)) return;

        if (!options.ForcePrintNoWait)
        {
            var status = _spooler.GetPrinterStatus(options.PrinterName);
            if (status.HealthState == PrinterHealthState.Offline)
            {
                var loc = LocalizationService.Instance;
                var warn = new ContentDialog
                {
                    Title = loc["OfflinePrintWarnTitle"],
                    Content = string.Format(loc["OfflinePrintWarnMsg"], options.PrinterName),
                    PrimaryButtonText = loc["PrintAnywayBtn"],
                    CloseButtonText = loc["CancelPrint"],
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = XamlRoot
                };
                if (await warn.ShowAsync() != ContentDialogResult.Primary)
                    return;
            }
        }

        CheckpointBar.IsOpen = false;
        OutOfPaperBar.IsOpen = false;
        SetPrintingUiState(true);

        try
        {
            if (_loadedFiles.Count > 1 && options.MultiFileMode == MultiFilePrintMode.MergedSingleBatch)
            {
                using var composite = new CompositeDocumentSource(_loadedFiles.Select(f => f.Source).ToList(), ownsChildren: false);
                var pages = PageRangeParser.Parse(options.PageRange, composite.PageCount);
                _plan = _imposition.BuildPlan(pages, options, composite.IsPageLandscape);
                await _engine.StartAsync(composite, _plan, options);
                await HandlePostPassAsync(options);
            }
            else
            {
                for (int i = 0; i < _loadedFiles.Count; i++)
                {
                    var entry = _loadedFiles[i];
                    App.MainWindowInstance?.SetPrintStatusMessage($"[{i + 1}/{_loadedFiles.Count}] {entry.DisplayName}");
                    var pages = PageRangeParser.Parse(options.PageRange, entry.Source.PageCount);
                    _plan = _imposition.BuildPlan(pages, options, entry.Source.IsPageLandscape);
                    await _engine.StartAsync(entry.Source, _plan, options);
                    await HandlePostPassAsync(options);
                    if (_engine.State != PrintSessionState.Completed)
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            App.MainWindowInstance?.SetPrintStatusMessage(ex.Message);
            SetPrintingUiState(false);
        }
    }

    private async Task HandlePostPassAsync(PrintOptions options)
    {
        if (_engine.State == PrintSessionState.WaitingForPaperFlip && _plan != null)
        {
            var dialog = new FlipPaperDialog(options.FlipEdge, _plan.RemoveLastSheetBeforePass2)
            {
                XamlRoot = XamlRoot
            };
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                await _engine.StartPass2Async();
                await HandlePostPassAsync(options);
                return;
            }
            else
            {
                _engine.Pause();
                SetPrintingUiState(false);
                return;
            }
        }

        if (_engine.State == PrintSessionState.PausedOutOfPaper)
        {
            var loc = LocalizationService.Instance;
            int total = _engine.CurrentPass == 1
                ? (_plan?.Pass1Sheets.Count ?? 1)
                : (_plan?.Pass2Sheets.Count ?? 1);
            OutOfPaperBar.Message = string.Format(
                loc["OutOfPaperMsg"],
                _engine.NextSheetIndex + 1,
                total,
                _engine.CurrentPass);
            OutOfPaperBar.IsOpen = true;
        }

        SetPrintingUiState(false);
    }

    private async void ContinueSheetBtn_Click(object sender, RoutedEventArgs e)
    {
        OutOfPaperBar.IsOpen = false;
        SetPrintingUiState(true);
        await _engine.ResumeAsync(stepBackOneSheet: false);
        await HandlePostPassAsync(BuildCurrentOptions());
    }

    private async void StepBackSheetBtn_Click(object sender, RoutedEventArgs e)
    {
        OutOfPaperBar.IsOpen = false;
        SetPrintingUiState(true);
        await _engine.ResumeAsync(stepBackOneSheet: true);
        await HandlePostPassAsync(BuildCurrentOptions());
    }

    private async void ForcePrintNowBtn_Click(object sender, RoutedEventArgs e)
    {
        OutOfPaperBar.IsOpen = false;
        ForcePrintToggle.IsOn = true;
        SetPrintingUiState(true);
        await _engine.ResumeAsync(stepBackOneSheet: false, forcePrintNoWait: true);
        await HandlePostPassAsync(BuildCurrentOptions());
    }

    private void PausePrintBtn_Click(object sender, RoutedEventArgs e)
    {
        _engine.Pause();
        SetPrintingUiState(false);
    }

    private void CancelPrintBtn_Click(object sender, RoutedEventArgs e)
    {
        OutOfPaperBar.IsOpen = false;
        _engine.Cancel();
        SetPrintingUiState(false);
    }

    private async void ResumeCheckpointBtn_Click(object sender, RoutedEventArgs e)
    {
        await ResumeFromCheckpointAsync();
    }

    private async Task ResumeFromCheckpointAsync()
    {
        var cp = _checkpoints.LoadCheckpoint();
        if (cp == null || !File.Exists(cp.FilePath))
        {
            CheckpointBar.IsOpen = false;
            return;
        }

        CheckpointBar.IsOpen = false;
        ClearAllLoadedFiles();
        await AppendFilesAsync([cp.FilePath]);
        if (_loadedFiles.Count == 0) return;

        var doc = _loadedFiles[0].Source;
        var pages = PageRangeParser.Parse(cp.Options.PageRange, doc.PageCount);
        _plan = _imposition.BuildPlan(pages, cp.Options, doc.IsPageLandscape);

        SetPrintingUiState(true);
        await _engine.StartAsync(doc, _plan, cp.Options, cp.CurrentPass, cp.NextSheetIndex);
        await HandlePostPassAsync(cp.Options);
    }

    private void DiscardCheckpointBtn_Click(object sender, RoutedEventArgs e)
    {
        _checkpoints.ClearCheckpoint();
        CheckpointBar.IsOpen = false;
    }

    private void SetPrintingUiState(bool isPrinting)
    {
        App.MainWindowInstance?.SetPrintingBusy(isPrinting);
        StartPrintBtn.IsEnabled = !isPrinting;
        PausePrintBtn.IsEnabled = isPrinting;
        CancelPrintBtn.IsEnabled = isPrinting || _engine.State == PrintSessionState.PausedOutOfPaper;
        SelectFileBtn.IsEnabled = !isPrinting;
        ClearFilesBtn.IsEnabled = !isPrinting && _loadedFiles.Count > 0;
        UpdateSelectedPrinterBadge();
    }

    private void Engine_ProgressChanged(object? sender, PrintProgressSnapshot snap)
    {
        App.MainWindowInstance?.UpdatePrintProgress(snap);
    }
}

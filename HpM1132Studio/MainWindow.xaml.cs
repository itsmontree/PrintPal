using System.Runtime.InteropServices;
using HpM1132Studio.Core.Models;
using HpM1132Studio.Core.Services;
using HpM1132Studio.Services;
using HpM1132Studio.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace HpM1132Studio;

public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private readonly SpoolerMonitorService _spooler = new();
    private readonly TrayIconService _trayIcon;
    private bool _isExiting;

    public string? ActivePrinterName { get; private set; }
    public PrintHookService PrintHook { get; } = new();
    public bool IsPrinting { get; private set; }
    public bool IsScanning { get; private set; }
    public bool IsDeviceBusy => IsPrinting || IsScanning;
    public event EventHandler? DeviceBusyChanged;

    public MainWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "PrintPal.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        _trayIcon = new TrayIconService(
            hwnd,
            iconPath,
            () => DispatcherQueue.TryEnqueue(RestoreFromTray),
            () => DispatcherQueue.TryEnqueue(ExitApplication),
            () => (LocalizationService.Instance["TrayOpen"], LocalizationService.Instance["TrayExit"]));

        AppWindow.Closing += AppWindow_Closing;

        ActivePrinterName = !string.IsNullOrWhiteSpace(AppSettingsService.Instance.Current.DefaultPrinter)
            ? AppSettingsService.Instance.Current.DefaultPrinter
            : _spooler.GetInstalledPrinters().FirstOrDefault();

        ApplyLocalizedLabels();
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyLocalizedLabels();

        PrintHook.DocumentCaptured += PrintHook_DocumentCaptured;
        if (AppSettingsService.Instance.Current.PrintHookEnabled)
        {
            PrintHook.StartWatching();
        }
        Closed += (_, _) =>
        {
            _trayIcon.Dispose();
            PrintHook.Dispose();
        };

        NavView.SelectedItem = NavPrintItem;
    }

    private void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (!_isExiting && AppSettingsService.Instance.Current.MinimizeToTrayOnClose)
        {
            args.Cancel = true;
            HideToTray();
        }
        else
        {
            _trayIcon.Dispose();
        }
    }

    public void HideToTray()
    {
        _trayIcon.Show();
        AppWindow.Hide();
    }

    public void RestoreFromTray()
    {
        AppWindow.Show();
        Activate();
        SetForegroundWindow(WindowNative.GetWindowHandle(this));
    }

    public void ExitApplication()
    {
        _isExiting = true;
        _trayIcon.Dispose();
        PrintHook.Dispose();
        Close();
    }

    private void PrintHook_DocumentCaptured(object? sender, string pdfPath)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            NavView.SelectedItem = NavPrintItem;
            ContentFrame.Navigate(typeof(PrintPage), pdfPath);
            RestoreFromTray();
        });
    }

    public void SetPrintingBusy(bool busy)
    {
        if (IsPrinting == busy) return;
        IsPrinting = busy;
        DeviceBusyChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetScanningBusy(bool busy)
    {
        if (IsScanning == busy) return;
        IsScanning = busy;
        DeviceBusyChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSelectedPrinter(string? printerName)
    {
        if (!string.IsNullOrWhiteSpace(printerName))
            ActivePrinterName = printerName;
    }

    public void NavigateToPrintWithResume()
    {
        NavView.SelectedItem = NavPrintItem;
        ContentFrame.Navigate(typeof(PrintPage), "resume");
    }

    private void ApplyLocalizedLabels()
    {
        var loc = LocalizationService.Instance;
        Title = loc["AppTitle"];
        TitleText.Text = loc["AppTitle"];
        NavPrintItem.Content = loc["NavPrint"];
        NavScanItem.Content = loc["NavScan"];
        NavJobsItem.Content = loc["NavJobsQueue"];
        NavSettingsItem.Content = loc["NavSettings"];
        SidebarLoadLabel.Text = loc["LoadingProgress"];
        SidebarPrintLabel.Text = loc["PrintingProgress"];
        UpdateCompactRingTooltips();
    }

    private void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateSidebarProgressMode(NavView.IsPaneOpen);
    }

    private void NavView_PaneOpening(NavigationView sender, object args)
    {
        UpdateSidebarProgressMode(true);
    }

    private void NavView_PaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args)
    {
        UpdateSidebarProgressMode(false);
    }

    private void NavView_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
    {
        UpdateSidebarProgressMode(NavView.IsPaneOpen);
    }

    private void UpdateSidebarProgressMode(bool isPaneOpen)
    {
        SidebarProgressExpanded.Visibility = isPaneOpen ? Visibility.Visible : Visibility.Collapsed;
        SidebarProgressCompact.Visibility = isPaneOpen ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetLoadingState(bool isIndeterminate, string? statusMessage = null)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            SidebarLoadBar.IsIndeterminate = isIndeterminate;
            SidebarLoadRing.IsIndeterminate = isIndeterminate;
            if (statusMessage != null)
                ApplyStatusMessage(statusMessage);
            UpdateCompactRingTooltips();
        });
    }

    public void SetPrintStatusMessage(string? statusMessage)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ApplyStatusMessage(statusMessage ?? string.Empty);
            UpdateCompactRingTooltips();
        });
    }

    public void UpdatePrintProgress(PrintProgressSnapshot snap)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            int total = Math.Max(1, snap.TotalSheetsInPass);
            double loadPct = Math.Clamp(snap.LoadedSheets * 100.0 / total, 0, 100);
            double printPct = Math.Clamp(snap.PrintedSheets * 100.0 / total, 0, 100);

            SidebarLoadBar.IsIndeterminate = false;
            SidebarLoadBar.Maximum = total;
            SidebarLoadBar.Value = snap.LoadedSheets;
            SidebarLoadRing.IsIndeterminate = false;
            SidebarLoadRing.Value = loadPct;

            SidebarPrintBar.Maximum = total;
            SidebarPrintBar.Value = snap.PrintedSheets;
            SidebarPrintRing.Value = printPct;

            string status = string.IsNullOrEmpty(snap.ActiveSheetDescription)
                ? snap.StatusMessage
                : $"{snap.StatusMessage} {snap.ActiveSheetDescription}";
            ApplyStatusMessage(status);
            UpdateCompactRingTooltips();
        });
    }

    private void ApplyStatusMessage(string status)
    {
        SidebarStatusText.Text = status;
        SidebarStatusText.Visibility = string.IsNullOrWhiteSpace(status) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateCompactRingTooltips()
    {
        var loc = LocalizationService.Instance;
        string loadTip = SidebarLoadBar.IsIndeterminate
            ? $"{loc["LoadingProgress"]}..."
            : loc["LoadingProgress"];
        string printTip = loc["PrintingProgress"];
        if (!string.IsNullOrWhiteSpace(SidebarStatusText.Text))
            printTip += $"\n{SidebarStatusText.Text}";

        ToolTipService.SetToolTip(SidebarLoadRing, loadTip);
        ToolTipService.SetToolTip(SidebarPrintRing, printTip);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;

        switch (item.Tag?.ToString())
        {
            case "Print":
                ContentFrame.Navigate(typeof(PrintPage));
                break;
            case "Scan":
                ContentFrame.Navigate(typeof(ScanPage));
                break;
            case "Jobs":
                ContentFrame.Navigate(typeof(JobsPage));
                break;
            case "Settings":
                ContentFrame.Navigate(typeof(SettingsPage));
                break;
        }
    }
}

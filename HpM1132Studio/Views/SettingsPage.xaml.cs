using HpM1132Studio.Core.Services;
using HpM1132Studio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HpM1132Studio.Views;

public sealed partial class SettingsPage : Page
{
    private readonly SpoolerMonitorService _spooler = new();
    private bool _isInitializing = true;

    public SettingsPage()
    {
        InitializeComponent();
        LoadInitialValues();
        ApplyLocalizedStrings();
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyLocalizedStrings();
        _isInitializing = false;
    }

    private void LoadInitialValues()
    {
        var settings = AppSettingsService.Instance.Current;
        LanguageCombo.SelectedIndex = settings.Language == "en-US" ? 1 : 0;
        ThemeCombo.SelectedIndex = settings.Theme switch
        {
            "Light" => 1,
            "Dark" => 2,
            _ => 0
        };

        var printers = _spooler.GetInstalledPrinters();
        DefaultPrinterCombo.ItemsSource = printers;
        if (!string.IsNullOrEmpty(settings.DefaultPrinter) && printers.Contains(settings.DefaultPrinter))
            DefaultPrinterCombo.SelectedItem = settings.DefaultPrinter;
        else if (printers.Count > 0)
            DefaultPrinterCombo.SelectedIndex = 0;

        bool hasLibre = OfficeConverterService.FindLibreOfficePath() != null;
        bool hasMsOffice = OfficeConverterService.IsMicrosoftOfficeAvailable();
        OfficeStatusValue.Text = (hasLibre, hasMsOffice) switch
        {
            (true, true) => "LibreOffice + Microsoft Office (Ready)",
            (true, false) => "LibreOffice (Ready)",
            (false, true) => "Microsoft Office COM (Ready)",
            _ => "Not detected (PDF & Images still supported)"
        };

        PrintHookToggle.IsOn = settings.PrintHookEnabled;
        StartWithWindowsToggle.IsOn = StartupService.IsEnabled();
        MinimizeToTrayToggle.IsOn = settings.MinimizeToTrayOnClose;
        UpdatePrintHookStatusText();
    }

    private void ApplyLocalizedStrings()
    {
        var loc = LocalizationService.Instance;
        LanguageLabel.Text = loc["SettingsLanguage"];
        ThemeLabel.Text = loc["SettingsTheme"];
        ((ComboBoxItem)ThemeCombo.Items[0]).Content = loc["ThemeSystem"];
        ((ComboBoxItem)ThemeCombo.Items[1]).Content = loc["ThemeLight"];
        ((ComboBoxItem)ThemeCombo.Items[2]).Content = loc["ThemeDark"];
        DefaultPrinterLabel.Text = loc["SettingsDefaultPrinter"];
        OfficeStatusLabel.Text = loc["SettingsOfficeStatus"];
        PrintHookLabel.Text = loc["SettingsPrintHookLabel"];
        PrintHookDescText.Text = loc["SettingsPrintHookDesc"];
        StartWithWindowsLabel.Text = loc["SettingsStartWithWindows"];
        StartWithWindowsDescText.Text = loc["SettingsStartWithWindowsDesc"];
        MinimizeToTrayLabel.Text = loc["SettingsMinimizeToTray"];
        MinimizeToTrayDescText.Text = loc["SettingsMinimizeToTrayDesc"];
        UpdatePrintHookStatusText();
    }

    private void UpdatePrintHookStatusText()
    {
        var loc = LocalizationService.Instance;
        bool enabled = AppSettingsService.Instance.Current.PrintHookEnabled;
        bool installed = App.MainWindowInstance?.PrintHook.IsVirtualPrinterInstalled() == true;
        PrintHookStatusText.Text = (enabled && installed)
            ? loc["PrintHookStatusOn"]
            : loc["PrintHookStatusOff"];
    }

    private async void PrintHookToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var hook = App.MainWindowInstance?.PrintHook;
        if (hook == null) return;

        PrintHookToggle.IsEnabled = false;
        try
        {
            if (PrintHookToggle.IsOn)
            {
                bool ok = hook.IsVirtualPrinterInstalled() || await hook.InstallVirtualPrinterAsync();
                if (ok)
                {
                    hook.StartWatching();
                    AppSettingsService.Instance.Current.PrintHookEnabled = true;
                }
                else
                {
                    _isInitializing = true;
                    PrintHookToggle.IsOn = false;
                    _isInitializing = false;
                    AppSettingsService.Instance.Current.PrintHookEnabled = false;
                }
            }
            else
            {
                hook.StopWatching();
                if (hook.IsVirtualPrinterInstalled())
                    await hook.UninstallVirtualPrinterAsync();
                AppSettingsService.Instance.Current.PrintHookEnabled = false;
            }
            AppSettingsService.Instance.Save();
            UpdatePrintHookStatusText();
        }
        finally
        {
            PrintHookToggle.IsEnabled = true;
        }
    }

    private void StartWithWindowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        bool enable = StartWithWindowsToggle.IsOn;
        StartupService.SetEnabled(enable);
        AppSettingsService.Instance.Current.StartWithWindows = enable;
        AppSettingsService.Instance.Save();
    }

    private void MinimizeToTrayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        AppSettingsService.Instance.Current.MinimizeToTrayOnClose = MinimizeToTrayToggle.IsOn;
        AppSettingsService.Instance.Save();
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string lang = (LanguageCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "vi-VN";
        LocalizationService.Instance.CurrentLanguage = lang;
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string theme = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "System";
        AppSettingsService.Instance.Current.Theme = theme;
        AppSettingsService.Instance.Save();
        App.ApplySavedTheme();
    }

    private void DefaultPrinterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (DefaultPrinterCombo.SelectedItem is string printer)
        {
            AppSettingsService.Instance.Current.DefaultPrinter = printer;
            AppSettingsService.Instance.Save();
        }
    }
}

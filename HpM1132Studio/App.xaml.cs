using HpM1132Studio.Services;
using Microsoft.UI.Xaml;

namespace HpM1132Studio;

public partial class App : Application
{
    public static MainWindow? MainWindowInstance { get; private set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindowInstance = new MainWindow();
        ApplySavedTheme();

        bool isStartupLaunch = Environment.GetCommandLineArgs()
            .Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));

        if (isStartupLaunch && AppSettingsService.Instance.Current.MinimizeToTrayOnClose)
            MainWindowInstance.HideToTray();
        else
            MainWindowInstance.Activate();
    }

    public static void ApplySavedTheme()
    {
        if (MainWindowInstance?.Content is FrameworkElement root)
        {
            root.RequestedTheme = AppSettingsService.Instance.Current.Theme switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HpM1132Studio");
            Directory.CreateDirectory(logDir);
            File.AppendAllText(
                Path.Combine(logDir, "crash.log"),
                $"[{DateTime.Now:O}] {e.Exception}\n");
        }
        catch { }
    }
}

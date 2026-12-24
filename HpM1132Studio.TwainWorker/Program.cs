using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text.Json;
using NTwain;
using NTwain.Data;

namespace HpM1132Studio.TwainWorker;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Contains("--list", StringComparer.OrdinalIgnoreCase))
        {
            return RunList();
        }

        if (args.Contains("--scan", StringComparer.OrdinalIgnoreCase))
        {
            string? sourceName = GetArgValue(args, "--source");
            int dpi = int.TryParse(GetArgValue(args, "--dpi"), out int d) ? d : 300;
            string color = GetArgValue(args, "--color") ?? "Color";
            string? outPath = GetArgValue(args, "--out");
            bool showUi = args.Contains("--show-ui", StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(outPath))
            {
                Console.Error.WriteLine("Missing --out path.");
                return 1;
            }

            return RunScan(sourceName, dpi, color, outPath, showUi);
        }

        Console.Error.WriteLine("Usage: --list | --scan --source <name> --dpi <int> --color <Color|Grayscale|BlackAndWhite> --out <pngPath> [--show-ui]");
        return 1;
    }

    private static string? GetArgValue(string[] args, string key)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(key, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }

    private static TwainSession CreateSession()
    {
        PlatformInfo.Current.PreferNewDSM = false; // Use C:\Windows\twain_32.dll for legacy 32-bit HP M1130 DS
        var appId = TWIdentity.CreateFromAssembly(DataGroups.Image, Assembly.GetExecutingAssembly());
        return new TwainSession(appId);
    }

    private static int RunList()
    {
        var session = CreateSession();
        try
        {
            var rc = session.Open();
            if (rc != ReturnCode.Success)
            {
                Console.WriteLine("[]");
                return 0;
            }

            var names = session.Select(s => s.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            Console.WriteLine(JsonSerializer.Serialize(names));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        finally
        {
            try { session.Close(); } catch { }
        }
    }

    private static int RunScan(string? sourceName, int dpi, string colorMode, string outPath, bool showUi)
    {
        int exitCode = 2;
        bool saved = false;

        using var hiddenForm = new Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-32000, -32000),
            Size = new Size(1, 1),
            Opacity = 0
        };

        // Ensure WinForms SynchronizationContext is installed before opening TwainSession
        var syncCtx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(syncCtx);

        TwainSession? session = null;
        DataSource? activeSource = null;

        hiddenForm.Shown += (_, _) =>
        {
            try
            {
                session = CreateSession();
                if (session.Open(new NTwain.WindowsFormsMessageLoopHook(hiddenForm.Handle)) != ReturnCode.Success)
                {
                    Console.Error.WriteLine("Failed to open TWAIN DSM.");
                    exitCode = 1;
                    hiddenForm.Close();
                    return;
                }

                activeSource = !string.IsNullOrWhiteSpace(sourceName)
                    ? session.FirstOrDefault(s => s.Name.Equals(sourceName, StringComparison.OrdinalIgnoreCase))
                    : null;

                activeSource ??= session.FirstOrDefault(s =>
                    s.Name.Contains("M1130", StringComparison.OrdinalIgnoreCase) ||
                    s.Name.Contains("M1132", StringComparison.OrdinalIgnoreCase)) ?? session.FirstOrDefault();

                if (activeSource == null)
                {
                    Console.Error.WriteLine("No TWAIN scanner source found.");
                    exitCode = 1;
                    hiddenForm.Close();
                    return;
                }

                session.TransferError += (_, e) =>
                {
                    Console.Error.WriteLine($"TWAIN transfer error: {e.Exception?.Message ?? e.ReturnCode.ToString()}");
                    exitCode = 1;
                };

                session.DataTransferred += (_, e) =>
                {
                    try
                    {
                        using var stream = e.GetNativeImageStream();
                        if (stream != null)
                        {
                            using var img = Image.FromStream(stream);
                            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                            img.Save(outPath, ImageFormat.Png);
                            saved = true;
                            exitCode = 0;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Save error: {ex.Message}");
                        exitCode = 1;
                    }
                };

                session.SourceDisabled += (_, _) =>
                {
                    if (!saved && exitCode == 2)
                        exitCode = 2; // User cancelled
                    hiddenForm.BeginInvoke(() => hiddenForm.Close());
                };

                if (activeSource.Open() != ReturnCode.Success)
                {
                    Console.Error.WriteLine($"Failed to open TWAIN source '{activeSource.Name}'.");
                    exitCode = 1;
                    hiddenForm.Close();
                    return;
                }

                var pixelType = colorMode switch
                {
                    "Grayscale" => PixelType.Gray,
                    "BlackAndWhite" => PixelType.BlackWhite,
                    _ => PixelType.RGB
                };

                if (activeSource.Capabilities.ICapPixelType.IsSupported)
                    activeSource.Capabilities.ICapPixelType.SetValue(pixelType);

                if (activeSource.Capabilities.ICapXResolution.IsSupported)
                    activeSource.Capabilities.ICapXResolution.SetValue(new TWFix32 { Whole = (short)dpi });
                if (activeSource.Capabilities.ICapYResolution.IsSupported)
                    activeSource.Capabilities.ICapYResolution.SetValue(new TWFix32 { Whole = (short)dpi });

                var mode = showUi ? SourceEnableMode.ShowUI : SourceEnableMode.NoUI;
                var enableRc = activeSource.Enable(mode, false, hiddenForm.Handle);
                if (enableRc != ReturnCode.Success && !showUi)
                {
                    // Fallback to ShowUI if driver refuses NoUI
                    enableRc = activeSource.Enable(SourceEnableMode.ShowUI, false, hiddenForm.Handle);
                }

                if (enableRc != ReturnCode.Success)
                {
                    Console.Error.WriteLine($"Failed to enable TWAIN source: {enableRc}");
                    exitCode = 1;
                    hiddenForm.Close();
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                exitCode = 1;
                hiddenForm.Close();
            }
        };

        Application.Run(hiddenForm);

        try { activeSource?.Close(); } catch { }
        try { session?.Close(); } catch { }

        return saved ? 0 : exitCode;
    }
}

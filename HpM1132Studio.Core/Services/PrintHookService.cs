using System.Diagnostics;
using System.Drawing.Printing;

namespace HpM1132Studio.Core.Services;

public sealed class PrintHookService : IDisposable
{
    public const string VirtualPrinterName = "PrintPal";
    private const string LegacyVirtualPrinterName = "HP M1132 Studio";

    private readonly string _incomingDir;
    private readonly string _capturePortPath;
    private FileSystemWatcher? _watcher;
    private int _processingFlag;

    public event EventHandler<string>? DocumentCaptured;

    public string IncomingDirectory => _incomingDir;
    public string CapturePortPath => _capturePortPath;
    public bool IsWatching => _watcher != null;

    public PrintHookService()
    {
        _incomingDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio", "Incoming");
        Directory.CreateDirectory(_incomingDir);
        _capturePortPath = Path.Combine(_incomingDir, "captured.pdf");
    }

    public bool IsVirtualPrinterInstalled()
    {
        foreach (string name in PrinterSettings.InstalledPrinters)
        {
            if (name.Equals(VirtualPrinterName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public async Task<bool> InstallVirtualPrinterAsync()
    {
        Directory.CreateDirectory(_incomingDir);
        string port = _capturePortPath.Replace("'", "''");
        string script =
            $"if (-not (Get-PrinterPort -Name '{port}' -ErrorAction SilentlyContinue)) {{ Add-PrinterPort -Name '{port}' }}; " +
            $"if (-not (Get-Printer -Name '{VirtualPrinterName}' -ErrorAction SilentlyContinue)) {{ Add-Printer -Name '{VirtualPrinterName}' -DriverName 'Microsoft Print To PDF' -PortName '{port}' }}";

        bool ok = await RunElevatedPowerShellAsync(script);
        return ok && IsVirtualPrinterInstalled();
    }

    public async Task<bool> UninstallVirtualPrinterAsync()
    {
        string port = _capturePortPath.Replace("'", "''");
        string script =
            $"if (Get-Printer -Name '{VirtualPrinterName}' -ErrorAction SilentlyContinue) {{ Remove-Printer -Name '{VirtualPrinterName}' }}; " +
            $"if (Get-Printer -Name '{LegacyVirtualPrinterName}' -ErrorAction SilentlyContinue) {{ Remove-Printer -Name '{LegacyVirtualPrinterName}' }}; " +
            $"if (Get-PrinterPort -Name '{port}' -ErrorAction SilentlyContinue) {{ Remove-PrinterPort -Name '{port}' }}";

        await RunElevatedPowerShellAsync(script);
        return !IsVirtualPrinterInstalled();
    }

    public void StartWatching()
    {
        if (_watcher != null) return;
        Directory.CreateDirectory(_incomingDir);

        _watcher = new FileSystemWatcher(_incomingDir, "captured.pdf")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        _watcher.Created += OnCapturedFileEvent;
        _watcher.Changed += OnCapturedFileEvent;

        if (File.Exists(_capturePortPath))
            _ = ProcessCapturedFileAsync();
    }

    public void StopWatching()
    {
        if (_watcher == null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Created -= OnCapturedFileEvent;
        _watcher.Changed -= OnCapturedFileEvent;
        _watcher.Dispose();
        _watcher = null;
    }

    private void OnCapturedFileEvent(object sender, FileSystemEventArgs e)
    {
        _ = ProcessCapturedFileAsync();
    }

    private async Task ProcessCapturedFileAsync()
    {
        if (Interlocked.CompareExchange(ref _processingFlag, 1, 0) != 0)
            return;

        try
        {
            string? copiedPath = null;
            for (int i = 0; i < 40; i++) // Up to ~10 seconds for spooler to finish writing PDF
            {
                await Task.Delay(250);
                if (!File.Exists(_capturePortPath))
                    continue;

                try
                {
                    var fi = new FileInfo(_capturePortPath);
                    if (fi.Length == 0) continue;

                    using var testStream = new FileStream(_capturePortPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    if (testStream.Length == 0) continue;

                    copiedPath = Path.Combine(_incomingDir, $"job_{DateTime.Now:yyyyMMdd_HHmmss_fff}.pdf");
                    using var dest = File.Create(copiedPath);
                    await testStream.CopyToAsync(dest);
                    break;
                }
                catch (IOException)
                {
                    // File still locked by spooler
                }
            }

            if (copiedPath != null)
            {
                try { File.Delete(_capturePortPath); } catch { }
                DocumentCaptured?.Invoke(this, copiedPath);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _processingFlag, 0);
        }
    }

    private static async Task<bool> RunElevatedPowerShellAsync(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{command}\"",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var proc = Process.Start(psi);
            if (proc == null) return false;
            await proc.WaitForExitAsync();
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        StopWatching();
    }
}

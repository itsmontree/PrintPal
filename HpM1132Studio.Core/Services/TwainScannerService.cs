using System.Diagnostics;
using System.Text.Json;
using HpM1132Studio.Core.Models;
using SkiaSharp;

namespace HpM1132Studio.Core.Services;

public sealed class TwainScannerService
{
    private readonly string _scanTempDir;

    public TwainScannerService()
    {
        _scanTempDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio", "Scans");
        Directory.CreateDirectory(_scanTempDir);
    }

    private static string? FindWorkerPath()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "TwainWorker", "HpM1132Studio.TwainWorker.exe");
        return File.Exists(path) ? path : null;
    }

    public async Task<IReadOnlyList<ScannerDeviceInfo>> ListSourcesAsync(CancellationToken ct = default)
    {
        string? worker = FindWorkerPath();
        if (worker == null) return [];

        for (int attempt = 0; attempt < 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = worker,
                    Arguments = "--list",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null) continue;

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

                string stdout = await proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
                await proc.WaitForExitAsync(timeoutCts.Token);

                if (proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(stdout))
                {
                    var names = JsonSerializer.Deserialize<List<string>>(stdout.Trim()) ?? [];
                    if (names.Count > 0)
                    {
                        return names
                            .Select(n => new ScannerDeviceInfo(
                                DeviceId: n,
                                Name: $"{n} [TWAIN - Color]",
                                IsHpM1132: n.Contains("M1130", StringComparison.OrdinalIgnoreCase) ||
                                           n.Contains("M1132", StringComparison.OrdinalIgnoreCase),
                                UseWinRt: false,
                                UseTwain: true))
                            .OrderByDescending(s => s.IsHpM1132)
                            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                            .ToList();
                    }
                }
            }
            catch when (attempt < 2 && !ct.IsCancellationRequested)
            {
                // Retry if TWAIN DSM was momentarily busy
            }

            if (attempt < 2)
                await Task.Delay(400, ct);
        }

        return [];
    }

    public async Task<ScannedPage?> ScanPageAsync(
        string? sourceName,
        ScanOptions options,
        int pageNumber,
        bool showUi,
        CancellationToken ct)
    {
        string worker = FindWorkerPath()
            ?? throw new FileNotFoundException("HpM1132Studio.TwainWorker.exe not found.");

        Directory.CreateDirectory(_scanTempDir);
        string outPath = Path.Combine(_scanTempDir, $"scan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.png");

        var args = new List<string>
        {
            "--scan",
            "--dpi", options.Dpi.ToString(),
            "--color", options.ColorMode.ToString(),
            "--out", $"\"{outPath}\""
        };
        if (!string.IsNullOrWhiteSpace(sourceName))
        {
            args.Add("--source");
            args.Add($"\"{sourceName}\"");
        }
        if (showUi)
        {
            args.Add("--show-ui");
        }

        var psi = new ProcessStartInfo
        {
            FileName = worker,
            Arguments = string.Join(' ', args),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start TWAIN worker.");

        using var reg = ct.Register(() =>
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
        });

        string stderr = await proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode == 2)
            return null; // User cancelled

        if (proc.ExitCode != 0 || !File.Exists(outPath))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr)
                ? $"TWAIN scan failed (exit code {proc.ExitCode})."
                : stderr.Trim());

        using var codec = SKCodec.Create(outPath);
        int w = codec?.Info.Width ?? 0;
        int h = codec?.Info.Height ?? 0;

        return new ScannedPage
        {
            FilePath = outPath,
            PageNumber = pageNumber,
            Dpi = options.Dpi,
            WidthPx = w,
            HeightPx = h,
            RotationDegrees = 0
        };
    }
}

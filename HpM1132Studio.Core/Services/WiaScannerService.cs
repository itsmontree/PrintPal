using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HpM1132Studio.Core.Models;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using SkiaSharp;
using Windows.Devices.Enumeration;
using Windows.Devices.Scanners;
using Windows.Storage;

namespace HpM1132Studio.Core.Services;

public sealed class WiaScannerService
{
    private const int WiaDeviceTypeScanner = 1;
    private const int WiaPropertyCurrentIntent = 6146;
    private const int WiaPropertyHorizontalRes = 6147;
    private const int WiaPropertyVerticalRes = 6148;
    private const string WiaFormatBmp = "{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}";
    private const string WiaFormatPng = "{B96B3CAF-0728-11D3-9D7B-0000F81EF32E}";

    private readonly string _scanTempDir;
    private readonly SemaphoreSlim _scanLock = new(1, 1);

    public WiaScannerService()
    {
        _scanTempDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio", "Scans");
        Directory.CreateDirectory(_scanTempDir);
    }

    public IReadOnlyList<ScannerDeviceInfo> ListScanners()
    {
        var result = new List<ScannerDeviceInfo>();
        try
        {
            var winRtDevices = DeviceInformation.FindAllAsync(DeviceClass.ImageScanner).AsTask().GetAwaiter().GetResult();
            foreach (var dev in winRtDevices)
            {
                bool isHp = dev.Name.Contains("M1132", StringComparison.OrdinalIgnoreCase) ||
                            dev.Name.Contains("M1130", StringComparison.OrdinalIgnoreCase);
                result.Add(new ScannerDeviceInfo(dev.Id, dev.Name, isHp, UseWinRt: true));
            }
        }
        catch
        {
            // Fallback to legacy WIA COM enumeration below
        }

        if (result.Count == 0)
        {
            var dmType = Type.GetTypeFromProgID("WIA.DeviceManager");
            if (dmType != null)
            {
                dynamic? dm = null;
                try
                {
                    dm = Activator.CreateInstance(dmType);
                    if (dm != null)
                    {
                        foreach (dynamic info in dm.DeviceInfos)
                        {
                            try
                            {
                                if ((int)info.Type == WiaDeviceTypeScanner)
                                {
                                    string id = (string)info.DeviceID;
                                    string name = (string)info.Properties["Name"].Value;
                                    bool isHp = name.Contains("M1132", StringComparison.OrdinalIgnoreCase) ||
                                                name.Contains("M1130", StringComparison.OrdinalIgnoreCase);
                                    result.Add(new ScannerDeviceInfo(id, name, isHp, UseWinRt: false));
                                }
                            }
                            catch { }
                        }
                    }
                }
                finally
                {
                    ReleaseCom(dm);
                }
            }
        }

        return result
            .OrderByDescending(s => s.IsHpM1132)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ScannedPage> ScanPageAsync(
        string deviceId,
        ScanOptions options,
        int pageNumber,
        CancellationToken ct,
        IProgress<string>? statusProgress = null)
    {
        if (deviceId.StartsWith(@"\\", StringComparison.Ordinal) ||
            deviceId.StartsWith("SWD", StringComparison.OrdinalIgnoreCase))
        {
            return await ScanWithWinRtAsync(deviceId, options, pageNumber, ct, statusProgress);
        }

        return await ScanWithWiaComStaAsync(deviceId, options, pageNumber, ct);
    }

    public async Task<string> GetScannerCapabilitiesAsync(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return string.Empty;

        if (!deviceId.StartsWith(@"\\", StringComparison.Ordinal) &&
            !deviceId.StartsWith("SWD", StringComparison.OrdinalIgnoreCase))
        {
            return "Legacy WIA COM";
        }

        try
        {
            var scanner = await ImageScanner.FromIdAsync(deviceId);
            if (scanner == null) return "Unavailable";

            if (scanner.IsScanSourceSupported(ImageScannerScanSource.Flatbed))
            {
                var cfg = scanner.FlatbedConfiguration;
                bool c = cfg.IsColorModeSupported(ImageScannerColorMode.Color);
                bool g = cfg.IsColorModeSupported(ImageScannerColorMode.Grayscale);
                bool m = cfg.IsColorModeSupported(ImageScannerColorMode.Monochrome);
                return $"Color: {(c ? "Yes" : "No")}, Gray: {(g ? "Yes" : "No")}, B&W: {(m ? "Yes" : "No")} ({cfg.MinResolution.DpiX:0}–{cfg.MaxResolution.DpiX:0} DPI)";
            }

            return "Flatbed not reported";
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public Task<ScannedPage?> ScanWithWiaDialogAsync(
        ScanOptions options,
        int pageNumber,
        CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<ScannedPage?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var staThread = new Thread(() =>
        {
            dynamic? commonDialog = null;
            dynamic? imageFile = null;
            try
            {
                ct.ThrowIfCancellationRequested();
                var dlgType = Type.GetTypeFromProgID("WIA.CommonDialog")
                    ?? throw new InvalidOperationException("WIA.CommonDialog is not available.");
                commonDialog = Activator.CreateInstance(dlgType)!;

                // DeviceType: 1 = Scanner, Intent: options.ColorMode, Bias: 1 = MaximizeQuality
                imageFile = commonDialog.ShowAcquireImage(
                    1,
                    (int)options.ColorMode,
                    1,
                    WiaFormatBmp,
                    false,
                    true,
                    false);

                if (imageFile == null)
                {
                    tcs.SetResult(null);
                    return;
                }

                Directory.CreateDirectory(_scanTempDir);
                string outPath = Path.Combine(_scanTempDir, $"scan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.png");
                var (w, h) = SaveWiaImageAsPng((object)imageFile, outPath);

                tcs.SetResult(new ScannedPage
                {
                    FilePath = outPath,
                    PageNumber = pageNumber,
                    Dpi = options.Dpi,
                    WidthPx = w,
                    HeightPx = h,
                    RotationDegrees = 0
                });
            }
            catch (OperationCanceledException)
            {
                tcs.TrySetCanceled(ct);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
            finally
            {
                ReleaseCom(imageFile);
                ReleaseCom(commonDialog);
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.IsBackground = true;
        staThread.Start();
        return tcs.Task;
    }

    private async Task<ScannedPage> ScanWithWinRtAsync(
        string deviceId,
        ScanOptions options,
        int pageNumber,
        CancellationToken ct,
        IProgress<string>? statusProgress)
    {
        await _scanLock.WaitAsync(ct);
        string jobDir = Path.Combine(_scanTempDir, "job_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(jobDir);
            var folder = await StorageFolder.GetFolderFromPathAsync(jobDir);

            int[] retryDelaysMs = [1500, 2000, 2500, 3000];
            ImageScannerScanResult? scanResult = null;

            for (int attempt = 0; attempt <= retryDelaysMs.Length; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var scanner = await ImageScanner.FromIdAsync(deviceId)
                        ?? throw new InvalidOperationException($"Scanner '{deviceId}' could not be opened.");

                    ImageScannerScanSource source = scanner.IsScanSourceSupported(ImageScannerScanSource.Flatbed)
                        ? ImageScannerScanSource.Flatbed
                        : scanner.DefaultScanSource;

                    if (source == ImageScannerScanSource.Flatbed)
                    {
                        var cfg = scanner.FlatbedConfiguration;

                        if (cfg.IsFormatSupported(ImageScannerFormat.DeviceIndependentBitmap))
                            cfg.Format = ImageScannerFormat.DeviceIndependentBitmap;
                        else if (cfg.IsFormatSupported(ImageScannerFormat.Jpeg))
                            cfg.Format = ImageScannerFormat.Jpeg;
                        else if (cfg.IsFormatSupported(ImageScannerFormat.Png))
                            cfg.Format = ImageScannerFormat.Png;
                        else if (cfg.IsFormatSupported(ImageScannerFormat.Tiff))
                            cfg.Format = ImageScannerFormat.Tiff;

                        float dpiX = Math.Clamp(options.Dpi, cfg.MinResolution.DpiX, cfg.MaxResolution.DpiX);
                        float dpiY = Math.Clamp(options.Dpi, cfg.MinResolution.DpiY, cfg.MaxResolution.DpiY);
                        cfg.DesiredResolution = new ImageScannerResolution { DpiX = dpiX, DpiY = dpiY };

                        var targetColor = options.ColorMode switch
                        {
                            ScanColorMode.Grayscale => ImageScannerColorMode.Grayscale,
                            ScanColorMode.BlackAndWhite => ImageScannerColorMode.Monochrome,
                            _ => ImageScannerColorMode.Color
                        };
                        if (cfg.IsColorModeSupported(targetColor))
                            cfg.ColorMode = targetColor;

                        if (targetColor == ImageScannerColorMode.Color && cfg.ColorMode != ImageScannerColorMode.Color)
                        {
                            if (cfg.IsFormatSupported(ImageScannerFormat.Jpeg))
                                cfg.Format = ImageScannerFormat.Jpeg;
                            else if (cfg.IsFormatSupported(ImageScannerFormat.Png))
                                cfg.Format = ImageScannerFormat.Png;

                            if (cfg.IsColorModeSupported(ImageScannerColorMode.Color))
                                cfg.ColorMode = ImageScannerColorMode.Color;
                        }
                    }

                    scanResult = await scanner.ScanFilesToFolderAsync(source, folder).AsTask(ct);
                    break;
                }
                catch (Exception ex) when (attempt < retryDelaysMs.Length && !ct.IsCancellationRequested && IsScannerBusyException(ex))
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    statusProgress?.Report($"BUSY_RETRY:{attempt + 1}");
                    await Task.Delay(retryDelaysMs[attempt], ct);
                }
            }

            string? scannedFilePath = scanResult?.ScannedFiles?.FirstOrDefault()?.Path;
            if (string.IsNullOrEmpty(scannedFilePath) || !File.Exists(scannedFilePath))
                scannedFilePath = Directory.GetFiles(jobDir).FirstOrDefault();

            if (string.IsNullOrEmpty(scannedFilePath) || !File.Exists(scannedFilePath))
                throw new InvalidOperationException("Scanner finished but returned no image file.");

            string finalPngPath = Path.Combine(_scanTempDir, $"scan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.png");
            var (w, h) = DecodeAndSaveAsPng(scannedFilePath, finalPngPath);

            return new ScannedPage
            {
                FilePath = finalPngPath,
                PageNumber = pageNumber,
                Dpi = options.Dpi,
                WidthPx = w,
                HeightPx = h,
                RotationDegrees = 0
            };
        }
        finally
        {
            _scanLock.Release();
            if (Directory.Exists(jobDir))
            {
                try { Directory.Delete(jobDir, recursive: true); } catch { }
            }
        }
    }

    private static bool IsScannerBusyException(Exception ex)
    {
        const int WIA_ERROR_BUSY = unchecked((int)0x80210006);
        return ex.HResult == WIA_ERROR_BUSY ||
               ex.Message.Contains("busy", StringComparison.OrdinalIgnoreCase);
    }

    private static (int width, int height) DecodeAndSaveAsPng(string sourcePath, string destPngPath)
    {
        using var decoded = SKBitmap.Decode(sourcePath);
        if (decoded != null)
        {
            using var encoded = decoded.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.Open(destPngPath, FileMode.Create, FileAccess.Write);
            encoded.SaveTo(fs);
            return (decoded.Width, decoded.Height);
        }

        // Fallback via System.Drawing.Bitmap for driver-specific BMP/TIFF/DIB streams
        using var gdi = new System.Drawing.Bitmap(sourcePath);
        gdi.Save(destPngPath, ImageFormat.Png);
        return (gdi.Width, gdi.Height);
    }

    private Task<ScannedPage> ScanWithWiaComStaAsync(
        string deviceId,
        ScanOptions options,
        int pageNumber,
        CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<ScannedPage>(TaskCreationOptions.RunContinuationsAsynchronously);

        var staThread = new Thread(() =>
        {
            dynamic? dm = null;
            dynamic? device = null;
            dynamic? item = null;
            dynamic? imageFile = null;
            dynamic? commonDialog = null;

            try
            {
                ct.ThrowIfCancellationRequested();
                var dmType = Type.GetTypeFromProgID("WIA.DeviceManager")
                    ?? throw new InvalidOperationException("WIA.DeviceManager is not available on this system.");

                dm = Activator.CreateInstance(dmType);
                dynamic? targetInfo = null;
                foreach (dynamic info in dm!.DeviceInfos)
                {
                    if ((string)info.DeviceID == deviceId)
                    {
                        targetInfo = info;
                        break;
                    }
                }

                if (targetInfo == null)
                    throw new InvalidOperationException($"Scanner '{deviceId}' not found.");

                try
                {
                    device = targetInfo.Connect();
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"[Connect] {ex.Message}", ex);
                }

                item = device.Items[1];
                SetWiaProperty(item.Properties, WiaPropertyCurrentIntent, (int)options.ColorMode);
                SetWiaProperty(item.Properties, WiaPropertyHorizontalRes, options.Dpi);
                SetWiaProperty(item.Properties, WiaPropertyVerticalRes, options.Dpi);

                ct.ThrowIfCancellationRequested();
                try
                {
                    imageFile = TransferWithFallback(item, out commonDialog);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"[Transfer] {ex.Message}", ex);
                }

                string outPath = Path.Combine(_scanTempDir, $"scan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.png");
                int w, h;
                try
                {
                    (w, h) = SaveWiaImageAsPng((object)imageFile, outPath);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"[Save] {ex.Message}", ex);
                }

                tcs.SetResult(new ScannedPage
                {
                    FilePath = outPath,
                    PageNumber = pageNumber,
                    Dpi = options.Dpi,
                    WidthPx = w,
                    HeightPx = h,
                    RotationDegrees = 0
                });
            }
            catch (OperationCanceledException)
            {
                tcs.TrySetCanceled(ct);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
            finally
            {
                ReleaseCom(commonDialog);
                ReleaseCom(imageFile);
                ReleaseCom(item);
                ReleaseCom(device);
                ReleaseCom(dm);
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.IsBackground = true;
        staThread.Start();
        return tcs.Task;
    }

    private static dynamic TransferWithFallback(dynamic item, out dynamic? commonDialog)
    {
        commonDialog = null;
        try
        {
            return item.Transfer(WiaFormatBmp);
        }
        catch
        {
            try
            {
                return item.Transfer();
            }
            catch
            {
                var dlgType = Type.GetTypeFromProgID("WIA.CommonDialog")
                    ?? throw new InvalidOperationException("WIA.CommonDialog is not available.");
                commonDialog = Activator.CreateInstance(dlgType)!;
                return commonDialog.ShowTransfer(item, WiaFormatBmp, false);
            }
        }
    }

    private static (int width, int height) SaveWiaImageAsPng(object imageFileObj, string outPath)
    {
        dynamic imageFile = imageFileObj;
        byte[]? rawBytes = null;
        try
        {
            rawBytes = (byte[])imageFile.FileData.BinaryData;
        }
        catch
        {
            // Fallback if BinaryData is unavailable
        }

        if (rawBytes != null && rawBytes.Length > 0)
        {
            using var decoded = SKBitmap.Decode(rawBytes)
                ?? throw new InvalidDataException("Failed to decode scanned image bytes.");
            using var encoded = decoded.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.Open(outPath, FileMode.Create, FileAccess.Write);
            encoded.SaveTo(fs);
            return (decoded.Width, decoded.Height);
        }

        string tempRaw = Path.Combine(Path.GetTempPath(), $"wia_{Guid.NewGuid():N}.tmp");
        try
        {
            imageFile.SaveFile(tempRaw);
            using var decoded = SKBitmap.Decode(tempRaw)
                ?? throw new InvalidDataException("Failed to decode scanned image file.");
            using var encoded = decoded.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.Open(outPath, FileMode.Create, FileAccess.Write);
            encoded.SaveTo(fs);
            return (decoded.Width, decoded.Height);
        }
        finally
        {
            if (File.Exists(tempRaw))
            {
                try { File.Delete(tempRaw); } catch { }
            }
        }
    }

    public void RotatePage(ScannedPage page, int deltaDegrees)
    {
        if (!File.Exists(page.FilePath)) return;

        using var original = SKBitmap.Decode(page.FilePath);
        if (original == null) return;

        int normalized = ((deltaDegrees % 360) + 360) % 360;
        if (normalized == 0) return;

        int newW = normalized is 90 or 270 ? original.Height : original.Width;
        int newH = normalized is 90 or 270 ? original.Width : original.Height;

        using var rotated = new SKBitmap(newW, newH, original.ColorType, original.AlphaType);
        using var canvas = new SKCanvas(rotated);
        canvas.Translate(newW / 2f, newH / 2f);
        canvas.RotateDegrees(normalized);
        canvas.Translate(-original.Width / 2f, -original.Height / 2f);
        canvas.DrawBitmap(original, 0, 0);
        canvas.Flush();

        using var data = rotated.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Open(page.FilePath, FileMode.Create, FileAccess.Write);
        data.SaveTo(fs);

        page.WidthPx = newW;
        page.HeightPx = newH;
        page.RotationDegrees = (page.RotationDegrees + normalized) % 360;
    }

    public Task ExportToPdfAsync(IReadOnlyList<ScannedPage> pages, string outputPdfPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            using var doc = new PdfDocument();
            foreach (var page in pages)
            {
                ct.ThrowIfCancellationRequested();
                if (!File.Exists(page.FilePath)) continue;

                var pdfPage = doc.AddPage();
                using var xImg = XImage.FromFile(page.FilePath);

                // Size PDF page to match scanned physical inches (72 points per inch)
                double dpi = page.Dpi > 0 ? page.Dpi : 300;
                pdfPage.Width = XUnit.FromPoint(xImg.PixelWidth * 72.0 / dpi);
                pdfPage.Height = XUnit.FromPoint(xImg.PixelHeight * 72.0 / dpi);

                using var gfx = XGraphics.FromPdfPage(pdfPage);
                gfx.DrawImage(xImg, 0, 0, pdfPage.Width.Point, pdfPage.Height.Point);
            }

            doc.Save(outputPdfPath);
        }, ct);
    }

    public Task<IReadOnlyList<string>> ExportToImagesAsync(
        IReadOnlyList<ScannedPage> pages,
        string outputFolder,
        string baseFileName,
        ScanImageFormat format,
        CancellationToken ct = default)
    {
        return Task.Run<IReadOnlyList<string>>(() =>
        {
            Directory.CreateDirectory(outputFolder);
            var savedPaths = new List<string>();
            string ext = format switch
            {
                ScanImageFormat.Png => ".png",
                ScanImageFormat.Jpeg => ".jpg",
                ScanImageFormat.Tiff => ".tiff",
                _ => ".png"
            };

            for (int i = 0; i < pages.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var p = pages[i];
                if (!File.Exists(p.FilePath)) continue;

                string suffix = pages.Count > 1 ? $"_{i + 1:D3}" : string.Empty;
                string destPath = Path.Combine(outputFolder, $"{baseFileName}{suffix}{ext}");

                if (format == ScanImageFormat.Png)
                {
                    File.Copy(p.FilePath, destPath, overwrite: true);
                }
                else if (format == ScanImageFormat.Jpeg)
                {
                    using var bmp = SKBitmap.Decode(p.FilePath);
                    using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 92);
                    using var fs = File.Open(destPath, FileMode.Create, FileAccess.Write);
                    data.SaveTo(fs);
                }
                else if (format == ScanImageFormat.Tiff)
                {
                    using var gdi = new System.Drawing.Bitmap(p.FilePath);
                    gdi.Save(destPath, ImageFormat.Tiff);
                }

                savedPaths.Add(destPath);
            }

            return savedPaths;
        }, ct);
    }

    private static void SetWiaProperty(dynamic properties, int propId, object value)
    {
        try
        {
            foreach (dynamic prop in properties)
            {
                if ((int)prop.PropertyID == propId)
                {
                    prop.Value = value;
                    return;
                }
            }
        }
        catch
        {
            // Some drivers only support a subset of WIA properties or clamp values
        }
    }

    private static void ReleaseCom(object? obj)
    {
        if (obj != null && Marshal.IsComObject(obj))
        {
            try { Marshal.FinalReleaseComObject(obj); } catch { }
        }
    }
}

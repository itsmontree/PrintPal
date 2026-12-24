using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HpM1132Studio.Core.Services;

public sealed class OfficeConverterNotFoundException : Exception
{
    public OfficeConverterNotFoundException(string message) : base(message) { }
}

public sealed class OfficeConverterService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx"
    };

    public static bool IsOfficeDocument(string filePath) =>
        SupportedExtensions.Contains(Path.GetExtension(filePath));

    public static string? FindLibreOfficePath()
    {
        string[] candidates =
        [
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
        ];

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(dir.Trim(), "soffice.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    public static bool IsMicrosoftOfficeAvailable()
    {
        return Type.GetTypeFromProgID("Word.Application") != null ||
               Type.GetTypeFromProgID("Excel.Application") != null ||
               Type.GetTypeFromProgID("PowerPoint.Application") != null;
    }

    public async Task<string> ConvertToPdfAsync(string inputPath, CancellationToken ct)
    {
        if (!File.Exists(inputPath))
            throw new FileNotFoundException("Office file not found.", inputPath);

        string tempDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio", "Temp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        string? soffice = FindLibreOfficePath();
        if (soffice != null)
        {
            var pdfPath = await ConvertWithLibreOfficeAsync(soffice, inputPath, tempDir, ct);
            if (File.Exists(pdfPath))
                return pdfPath;
        }

        string outPdf = Path.Combine(tempDir, Path.GetFileNameWithoutExtension(inputPath) + ".pdf");
        bool converted = await Task.Run(() => ConvertWithMsOfficeCom(inputPath, outPdf), ct);
        if (converted && File.Exists(outPdf))
            return outPdf;

        throw new OfficeConverterNotFoundException(
            "Neither LibreOffice nor Microsoft Office is available to convert Office documents to PDF.");
    }

    private static async Task<string> ConvertWithLibreOfficeAsync(
        string sofficePath, string inputPath, string outDir, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = sofficePath,
            Arguments = $"--headless --norestore --convert-to pdf --outdir \"{outDir}\" \"{inputPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start LibreOffice.");

        await process.WaitForExitAsync(ct);
        return Path.Combine(outDir, Path.GetFileNameWithoutExtension(inputPath) + ".pdf");
    }

    private static bool ConvertWithMsOfficeCom(string inputPath, string outputPdfPath)
    {
        string ext = Path.GetExtension(inputPath).ToLowerInvariant();
        return ext switch
        {
            ".doc" or ".docx" => ConvertWord(inputPath, outputPdfPath),
            ".xls" or ".xlsx" => ConvertExcel(inputPath, outputPdfPath),
            ".ppt" or ".pptx" => ConvertPowerPoint(inputPath, outputPdfPath),
            _ => false
        };
    }

    private static bool ConvertWord(string inputPath, string outputPdfPath)
    {
        var progId = Type.GetTypeFromProgID("Word.Application");
        if (progId == null) return false;

        dynamic? app = null;
        dynamic? doc = null;
        try
        {
            app = Activator.CreateInstance(progId);
            if (app == null) return false;
            app.Visible = false;
            app.DisplayAlerts = 0;
            doc = app.Documents.Open(inputPath, ReadOnly: true, Visible: false);
            doc.ExportAsFixedFormat(outputPdfPath, 17); // wdExportFormatPDF = 17
            return true;
        }
        finally
        {
            try { doc?.Close(false); } catch { }
            try { app?.Quit(false); } catch { }
            ReleaseCom(doc);
            ReleaseCom(app);
        }
    }

    private static bool ConvertExcel(string inputPath, string outputPdfPath)
    {
        var progId = Type.GetTypeFromProgID("Excel.Application");
        if (progId == null) return false;

        dynamic? app = null;
        dynamic? wb = null;
        try
        {
            app = Activator.CreateInstance(progId);
            if (app == null) return false;
            app.Visible = false;
            app.DisplayAlerts = false;
            wb = app.Workbooks.Open(inputPath, ReadOnly: true);
            wb.ExportAsFixedFormat(0, outputPdfPath); // xlTypePDF = 0
            return true;
        }
        finally
        {
            try { wb?.Close(false); } catch { }
            try { app?.Quit(); } catch { }
            ReleaseCom(wb);
            ReleaseCom(app);
        }
    }

    private static bool ConvertPowerPoint(string inputPath, string outputPdfPath)
    {
        var progId = Type.GetTypeFromProgID("PowerPoint.Application");
        if (progId == null) return false;

        dynamic? app = null;
        dynamic? pres = null;
        try
        {
            app = Activator.CreateInstance(progId);
            if (app == null) return false;
            pres = app.Presentations.Open(inputPath, WithWindow: 0);
            pres.SaveAs(outputPdfPath, 32); // ppSaveAsPDF = 32
            return true;
        }
        finally
        {
            try { pres?.Close(); } catch { }
            try { app?.Quit(); } catch { }
            ReleaseCom(pres);
            ReleaseCom(app);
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

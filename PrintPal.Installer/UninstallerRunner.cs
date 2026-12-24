using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace PrintPal.Installer;

internal static class UninstallerRunner
{
    public static void Run()
    {
        bool isVi = DetectVietnamese();
        string title = isVi ? "Gỡ cài đặt PrintPal" : "Uninstall PrintPal";
        string confirmMsg = isVi
            ? "Bạn có chắc chắn muốn gỡ cài đặt PrintPal khỏi máy tính không?"
            : "Are you sure you want to uninstall PrintPal from your computer?";

        if (MessageBox.Show(confirmMsg, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        foreach (var proc in Process.GetProcessesByName("PrintPal"))
        {
            try { proc.Kill(); proc.WaitForExit(3000); } catch { }
        }

        string installDir = Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory)
                            ?? AppContext.BaseDirectory;

        // Remove shortcuts
        TryDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PrintPal.lnk"));
        TryDeleteDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "PrintPal"));
        TryDeleteFile(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar", "PrintPal.lnk"));

        // Remove registry keys
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            runKey?.DeleteValue("PrintPal", throwOnMissingValue: false);
        }
        catch { }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PrintPal", throwOnMissingSubKey: false);
        }
        catch { }

        // Delete installed files except self (Uninstall.exe)
        string selfName = Path.GetFileName(Environment.ProcessPath ?? "Uninstall.exe");
        try
        {
            foreach (var dir in Directory.GetDirectories(installDir))
                TryDeleteDirectory(dir);

            foreach (var file in Directory.GetFiles(installDir))
            {
                if (!Path.GetFileName(file).Equals(selfName, StringComparison.OrdinalIgnoreCase))
                    TryDeleteFile(file);
            }
        }
        catch { }

        // Schedule self-cleanup after exit
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{installDir}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch { }

        string doneMsg = isVi
            ? "PrintPal đã được gỡ cài đặt hoàn toàn."
            : "PrintPal has been completely uninstalled.";
        MessageBox.Show(doneMsg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static bool DetectVietnamese()
    {
        try
        {
            string settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HpM1132Studio", "settings.json");
            if (File.Exists(settingsPath))
            {
                var node = JsonNode.Parse(File.ReadAllText(settingsPath));
                string? lang = node?["Language"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(lang))
                    return lang.StartsWith("vi", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch { }

        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("vi", StringComparison.OrdinalIgnoreCase);
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}

using System.IO;
using System.Text.Json;

namespace HpM1132Studio.Services;

public sealed class AppSettings
{
    public string Language { get; set; } = "vi-VN";
    public string Theme { get; set; } = "System"; // System, Light, Dark
    public string DefaultPrinter { get; set; } = string.Empty;
    public bool DefaultImmediatePrint { get; set; } = true;
    public bool PrintHookEnabled { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = true;
}

public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public static AppSettingsService Instance { get; } = new();
    public AppSettings Current { get; private set; }

    private AppSettingsService()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio");
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
        Current = Load();

        string installerLangPath = Path.Combine(dir, "installer-lang.txt");
        if (File.Exists(installerLangPath))
        {
            try
            {
                string lang = File.ReadAllText(installerLangPath).Trim();
                if (lang is "vi-VN" or "en-US")
                {
                    Current.Language = lang;
                    Save();
                }
                File.Delete(installerLangPath);
            }
            catch { }
        }
    }

    private AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
            return new AppSettings();
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath), JsonOptions)
                ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(Current, JsonOptions));
    }
}

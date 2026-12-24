using System.Text.Json;
using HpM1132Studio.Core.Models;

namespace HpM1132Studio.Core.Services;

public sealed class CheckpointService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _checkpointPath;
    private readonly string _historyPath;

    public CheckpointService(string? baseDirectory = null)
    {
        string root = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HpM1132Studio");
        Directory.CreateDirectory(root);
        _checkpointPath = Path.Combine(root, "checkpoint.json");
        _historyPath = Path.Combine(root, "history.json");
    }

    public void SaveCheckpoint(PrintCheckpoint checkpoint)
    {
        checkpoint.SavedAtUtc = DateTime.UtcNow;
        string json = JsonSerializer.Serialize(checkpoint, JsonOptions);
        File.WriteAllText(_checkpointPath, json);
    }

    public PrintCheckpoint? LoadCheckpoint()
    {
        if (!File.Exists(_checkpointPath))
            return null;

        try
        {
            string json = File.ReadAllText(_checkpointPath);
            return JsonSerializer.Deserialize<PrintCheckpoint>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public void ClearCheckpoint()
    {
        if (File.Exists(_checkpointPath))
        {
            try { File.Delete(_checkpointPath); } catch { }
        }
    }

    public IReadOnlyList<JobHistoryEntry> LoadHistory()
    {
        if (!File.Exists(_historyPath))
            return [];

        try
        {
            string json = File.ReadAllText(_historyPath);
            return JsonSerializer.Deserialize<List<JobHistoryEntry>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void AppendHistory(JobHistoryEntry entry)
    {
        var list = LoadHistory().ToList();
        list.Insert(0, entry);
        if (list.Count > 100)
            list = list.Take(100).ToList();

        string json = JsonSerializer.Serialize(list, JsonOptions);
        File.WriteAllText(_historyPath, json);
    }

    public void ClearHistory()
    {
        if (File.Exists(_historyPath))
        {
            try { File.Delete(_historyPath); } catch { }
        }
    }
}

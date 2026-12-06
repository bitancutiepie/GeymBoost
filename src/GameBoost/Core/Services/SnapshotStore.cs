using System.IO;
using System.Text.Json;
using GameBoost.Core.Models;

namespace GameBoost.Core.Services;

public sealed class SnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string SnapshotFilePath { get; }

    public SnapshotStore(string? baseDirectory = null)
    {
        var dir = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameBoost");
        Directory.CreateDirectory(dir);
        SnapshotFilePath = Path.Combine(dir, "active_session.json");
    }

    public void SaveAtomic(SessionSnapshot snapshot)
    {
        var dir = Path.GetDirectoryName(SnapshotFilePath)!;
        Directory.CreateDirectory(dir);

        var tempPath = SnapshotFilePath + ".tmp";
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SnapshotFilePath, overwrite: true);
    }

    public SessionSnapshot? LoadActive()
    {
        if (!File.Exists(SnapshotFilePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(SnapshotFilePath);
            var snapshot = JsonSerializer.Deserialize<SessionSnapshot>(json, JsonOptions);
            return snapshot is { IsActive: true } ? snapshot : null;
        }
        catch
        {
            return null;
        }
    }

    public void Delete()
    {
        try
        {
            if (File.Exists(SnapshotFilePath))
            {
                File.Delete(SnapshotFilePath);
            }
        }
        catch
        {
            // Non-fatal cleanup error.
        }
    }
}

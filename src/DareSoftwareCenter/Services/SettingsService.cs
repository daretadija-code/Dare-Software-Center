using System.IO;
using System.Text.Json;
using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly AppPaths _paths;

    public AppSettings Current { get; private set; } = new();

    public SettingsService(AppPaths paths)
    {
        _paths = paths;
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_paths.SettingsFilePath))
            {
                var json = File.ReadAllText(_paths.SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null)
                {
                    Current = loaded;
                    return;
                }
            }
        }
        catch
        {
            // Fall back to default settings if corrupted
        }

        Current = new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_paths.SettingsFilePath)!);
            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_paths.SettingsFilePath, json);
        }
        catch
        {
            // Ignore write errors gracefully
        }
    }
}

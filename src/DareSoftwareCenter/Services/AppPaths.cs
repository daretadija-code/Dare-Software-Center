using System.IO;

namespace DareSoftwareCenter.Services;

public sealed class AppPaths
{
    public string BaseDirectory { get; }
    public bool IsPortable { get; }
    public string DataDirectory { get; }
    public string LogsDirectory { get; }
    public string DownloadsDirectory { get; }
    public string UpdatesDirectory { get; }
    public string SettingsFilePath { get; }
    public string BundledCatalogPath { get; }
    public string WritableCatalogPath { get; }

    public AppPaths(string? overrideBaseDir = null)
    {
        BaseDirectory = overrideBaseDir ?? AppContext.BaseDirectory;
        IsPortable = File.Exists(Path.Combine(BaseDirectory, "portable.flag"));

        if (IsPortable)
        {
            DataDirectory = Path.Combine(BaseDirectory, "UserData");
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DataDirectory = Path.Combine(localAppData, "Dare Software Center");
        }

        LogsDirectory = Path.Combine(DataDirectory, "Logs");
        DownloadsDirectory = Path.Combine(DataDirectory, "Downloads");
        UpdatesDirectory = Path.Combine(DataDirectory, "Updates");
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
        BundledCatalogPath = Path.Combine(BaseDirectory, "Data", "catalog.db");
        WritableCatalogPath = Path.Combine(DataDirectory, "catalog.db");

        EnsureDirectories();
    }

    public string GetActiveCatalogPath()
    {
        if (File.Exists(WritableCatalogPath))
        {
            if (!File.Exists(BundledCatalogPath))
                return WritableCatalogPath;

            var writableTime = File.GetLastWriteTimeUtc(WritableCatalogPath);
            var bundledTime = File.GetLastWriteTimeUtc(BundledCatalogPath);
            if (writableTime >= bundledTime && new FileInfo(WritableCatalogPath).Length > 100_000)
                return WritableCatalogPath;
        }

        return BundledCatalogPath;
    }

    private void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(DownloadsDirectory);
        Directory.CreateDirectory(UpdatesDirectory);
    }
}

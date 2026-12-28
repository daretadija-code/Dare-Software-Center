namespace DareSoftwareCenter.Models;

public sealed class AppSettings
{
    public string Language { get; set; } = "sr-Latn";
    public bool SilentInstall { get; set; } = true;
    public string InstallScope { get; set; } = "default"; // default | user | machine
    public double FontScale { get; set; } = 1.0; // 1.0 | 1.15 | 1.3
    public bool HighContrastOverride { get; set; }
    public bool AnnounceProgressUpdates { get; set; } = true;
    public bool AutoCheckUpdatesOnStartup { get; set; } = true;
    public bool AutoCheckAppUpdatesOnStartup { get; set; } = true;
    public bool UseSystemLanguageForInstalledApps { get; set; } = true;
    public int MaxSearchResults { get; set; } = 500;
}

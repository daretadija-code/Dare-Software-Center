using System.ComponentModel;
using System.Runtime.CompilerServices;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Models;

public sealed class InstalledApp : INotifyPropertyChanged
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string WingetId { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string QuietUninstallString { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public string InstallLocation { get; set; } = string.Empty;
    public string Architecture { get; set; } = string.Empty; // x64 | x86 | arm64 | ""
    public bool FromWinGet { get; set; }
    public bool FromRegistry { get; set; }

    public bool HasUpdate => !string.IsNullOrWhiteSpace(AvailableVersion)
                             && Services.VersionComparer.IsNewer(Version, AvailableVersion);

    public bool CanUninstall => !string.IsNullOrWhiteSpace(WingetId)
                                || !string.IsNullOrWhiteSpace(QuietUninstallString)
                                || !string.IsNullOrWhiteSpace(UninstallString);

    public string DetectionSourceLabel
    {
        get
        {
            var loc = LocalizationService.Instance;
            if (FromWinGet && FromRegistry) return loc["Source.WinGetAndRegistry"];
            if (FromWinGet) return "WinGet";
            return loc["Source.Registry"];
        }
    }

    public string DisplayId => !string.IsNullOrWhiteSpace(WingetId) ? WingetId : (!string.IsNullOrWhiteSpace(ProductCode) ? ProductCode : "-");

    public string AccessibleSummary
    {
        get
        {
            var loc = LocalizationService.Instance;
            var pub = string.IsNullOrWhiteSpace(Publisher) ? loc["Common.Unknown"] : Publisher;
            var ver = string.IsNullOrWhiteSpace(Version) ? loc["Common.Unknown"] : Version;
            return $"{Name}, {loc["Col.Version"]} {ver}, {loc["Col.Publisher"]} {pub}, {loc["Col.Source"]} {DetectionSourceLabel}";
        }
    }

    public void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(DetectionSourceLabel));
        OnPropertyChanged(nameof(AccessibleSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

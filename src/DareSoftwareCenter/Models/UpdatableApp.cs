using System.ComponentModel;
using System.Runtime.CompilerServices;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Models;

public sealed class UpdatableApp : INotifyPropertyChanged
{
    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
    public string Source { get; set; } = "WinGet";
    public string OfficialSourceUrl { get; set; } = string.Empty;
    public bool IsTrackedByWinGet { get; set; } = true;
    public bool HasAccessibilityWarning { get; set; }
    public string AccessibilityWarningNote { get; set; } = string.Empty;

    public string StatusText
    {
        get
        {
            var loc = LocalizationService.Instance;
            return HasAccessibilityWarning
                ? loc["Status.UpdateAvailableWithA11yWarning"]
                : loc["Status.UpdateAvailable"];
        }
    }

    public string SourceDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Source))
                return "WinGet";
            if (Source.Equals("WinGet Katalog", StringComparison.OrdinalIgnoreCase)
                || Source.Equals("WinGet Catalog", StringComparison.OrdinalIgnoreCase))
                return LocalizationService.Instance["Source.WinGetCatalog"];
            return Source;
        }
    }

    public string AccessibleSummary
    {
        get
        {
            var loc = LocalizationService.Instance;
            var cur = string.IsNullOrWhiteSpace(CurrentVersion) ? loc["Common.Unknown"] : CurrentVersion;
            var avail = string.IsNullOrWhiteSpace(AvailableVersion) ? loc["Common.Unknown"] : AvailableVersion;
            return $"{Name}, {loc["Col.CurrentVersion"]} {cur}, {loc["Col.AvailableVersion"]} {avail}, {loc["Col.Status"]} {StatusText}, {loc["Col.Source"]} {SourceDisplay}, ID {Id}";
        }
    }

    public void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(SourceDisplay));
        OnPropertyChanged(nameof(AccessibleSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

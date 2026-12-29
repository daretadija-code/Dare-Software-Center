namespace DareSoftwareCenter.Models;

public sealed class UpdatableApp
{
    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
    public string Source { get; set; } = "WinGet";
    public string OfficialSourceUrl { get; set; } = string.Empty;
    public bool IsTrackedByWinGet { get; set; } = true;

    public string StatusText => Localization.LocalizationService.Instance["Status.UpdateAvailable"];

    public string AccessibleSummary
    {
        get
        {
            var loc = Localization.LocalizationService.Instance;
            var cur = string.IsNullOrWhiteSpace(CurrentVersion) ? loc["Common.Unknown"] : CurrentVersion;
            var avail = string.IsNullOrWhiteSpace(AvailableVersion) ? loc["Common.Unknown"] : AvailableVersion;
            var src = string.IsNullOrWhiteSpace(Source) ? "WinGet" : Source;
            return $"{Name}, {loc["Col.CurrentVersion"]} {cur}, {loc["Col.AvailableVersion"]} {avail}, {loc["Col.Status"]} {StatusText}, {loc["Col.Source"]} {src}, ID {Id}";
        }
    }
}

namespace DareSoftwareCenter.Models;

public sealed class UpdatableApp
{
    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
    public string Source { get; set; } = "winget";

    public string AccessibleSummary
    {
        get
        {
            var loc = Localization.LocalizationService.Instance;
            return $"{Name}, {loc["Col.CurrentVersion"]} {CurrentVersion}, {loc["Col.AvailableVersion"]} {AvailableVersion}, ID {Id}";
        }
    }
}

namespace DareSoftwareCenter.Models;

public sealed class CategoryInfo
{
    public string Id { get; set; } = string.Empty;
    public string LocalizationKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Count { get; set; }

    public string DisplayWithCount => $"{DisplayName} ({Count:N0})";

    public string AccessibleSummary => $"{DisplayName}, {Count:N0} {Localization.LocalizationService.Instance["Common.ProgramsCountSuffix"]}. {Description}";
}

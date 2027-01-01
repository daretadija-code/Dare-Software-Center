using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Models;

public sealed class AppPackage : INotifyPropertyChanged
{
    private bool _isInstalled;
    private string _installedVersion = string.Empty;
    private bool _hasUpdate;

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string LatestVersion { get; set; } = string.Empty;
    public string Moniker { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Commands { get; set; } = string.Empty;
    public string CategoryId { get; set; } = "other";
    public string CategoryName { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int FeaturedRank { get; set; }

    public bool IsInstalled
    {
        get => _isInstalled;
        set
        {
            if (_isInstalled != value)
            {
                _isInstalled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(AccessibleSummary));
            }
        }
    }

    public string InstalledVersion
    {
        get => _installedVersion;
        set
        {
            if (_installedVersion != value)
            {
                _installedVersion = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(AccessibleSummary));
            }
        }
    }

    public bool HasUpdate
    {
        get => _hasUpdate;
        set
        {
            if (_hasUpdate != value)
            {
                _hasUpdate = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(AccessibleSummary));
            }
        }
    }

    public string StatusText
    {
        get
        {
            var loc = LocalizationService.Instance;
            if (HasUpdate) return loc["Status.UpdateAvailable"];
            if (IsInstalled) return loc["Status.Installed"];
            return loc["Status.Available"];
        }
    }

    public Services.ProgramAccessibilityInfo AccessibilityInfo => Services.ProgramAccessibilityService.GetInfo(Id);

    public string AccessibilityStatusText => AccessibilityInfo.GetRatingLabel();

    public bool HasAccessibilityWarning => AccessibilityInfo.RequiresWarningBeforeInstall;

    /// <summary>
    /// Returns a language-appropriate summary for the UI so Serbian database summaries
    /// never leak into other languages when the user switches interface language.
    /// </summary>
    public string DisplaySummary
    {
        get
        {
            var loc = LocalizationService.Instance;
            var lang = loc.CurrentLanguage;

            if (lang.Equals("sr-Latn", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(Summary))
                return Summary;

            var catKey = $"Summary.Cat.{(string.IsNullOrWhiteSpace(CategoryId) ? "other" : CategoryId)}";
            var catText = loc[catKey];
            var pubPart = string.IsNullOrWhiteSpace(Publisher) || Publisher.Equals("Nepoznato", StringComparison.OrdinalIgnoreCase)
                ? loc["Summary.OfficialPublisher"]
                : Publisher;

            if (!string.IsNullOrWhiteSpace(Tags))
            {
                var topTags = string.Join(", ",
                    Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(4));
                if (!string.IsNullOrWhiteSpace(topTags))
                    return loc.Format("Summary.WithTags", catText, pubPart, topTags);
            }

            return loc.Format("Summary.NoTags", catText, pubPart);
        }
    }

    public string AccessibleSummary
    {
        get
        {
            var loc = LocalizationService.Instance;
            var pub = string.IsNullOrWhiteSpace(Publisher) || Publisher.Equals("Nepoznato", StringComparison.OrdinalIgnoreCase)
                ? loc["Common.Unknown"]
                : Publisher;
            var ver = string.IsNullOrWhiteSpace(LatestVersion) ? loc["Common.Unknown"] : LatestVersion;
            var cat = string.IsNullOrWhiteSpace(CategoryName) ? loc[$"Cat.{CategoryId}"] : CategoryName;
            var a11yInfo = AccessibilityInfo;
            var a11yPart = a11yInfo.Rating != Services.ProgramAccessibilityRating.NotVerified
                ? $", {loc["Col.Accessibility"]} {a11yInfo.GetRatingLabel()}"
                : string.Empty;
            return $"{Name}, {loc["Col.Version"]} {ver}, {loc["Col.Publisher"]} {pub}, {loc["Col.Category"]} {cat}, {loc["Col.Status"]} {StatusText}{a11yPart}. ID: {Id}";
        }
    }

    public void RefreshLocalizedProperties()
    {
        CategoryName = LocalizationService.Instance[$"Cat.{CategoryId}"];
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(AccessibilityStatusText));
        OnPropertyChanged(nameof(CategoryName));
        OnPropertyChanged(nameof(DisplaySummary));
        OnPropertyChanged(nameof(AccessibleSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

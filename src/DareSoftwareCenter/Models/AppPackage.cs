using System.ComponentModel;
using System.Runtime.CompilerServices;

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
            var loc = Localization.LocalizationService.Instance;
            if (HasUpdate) return loc["Status.UpdateAvailable"];
            if (IsInstalled) return loc["Status.Installed"];
            return loc["Status.Available"];
        }
    }

    public string AccessibleSummary
    {
        get
        {
            var loc = Localization.LocalizationService.Instance;
            var pub = string.IsNullOrWhiteSpace(Publisher) ? loc["Common.Unknown"] : Publisher;
            var ver = string.IsNullOrWhiteSpace(LatestVersion) ? loc["Common.Unknown"] : LatestVersion;
            var cat = string.IsNullOrWhiteSpace(CategoryName) ? CategoryId : CategoryName;
            return $"{Name}, {loc["Col.Version"]} {ver}, {loc["Col.Publisher"]} {pub}, {loc["Col.Category"]} {cat}, {loc["Col.Status"]} {StatusText}. ID: {Id}";
        }
    }

    public void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CategoryName));
        OnPropertyChanged(nameof(AccessibleSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

using System.ComponentModel;
using System.Runtime.CompilerServices;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Services;

public sealed class SettingsTabDefinition : INotifyPropertyChanged
{
    private bool _isEnabled = true;
    private int _visiblePosition;
    private int _visibleTotal;

    public string Key { get; init; } = string.Empty;
    public int CanonicalNumber { get; init; } // 1..30
    public string TitleLocKey { get; init; } = string.Empty;
    public bool CanDisable { get; init; } = true;

    public string DisplayTitle => LocalizationService.Instance[TitleLocKey];

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            var effective = CanDisable ? value : true;
            if (_isEnabled != effective)
            {
                _isEnabled = effective;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AccessibleLabel));
            }
        }
    }

    public int VisiblePosition
    {
        get => _visiblePosition;
        set
        {
            if (_visiblePosition != value)
            {
                _visiblePosition = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PositionSummary));
                OnPropertyChanged(nameof(AccessibleLabel));
            }
        }
    }

    public int VisibleTotal
    {
        get => _visibleTotal;
        set
        {
            if (_visibleTotal != value)
            {
                _visibleTotal = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PositionSummary));
                OnPropertyChanged(nameof(AccessibleLabel));
            }
        }
    }

    public string PositionSummary => IsEnabled && VisiblePosition > 0
        ? LocalizationService.Instance.Format("SettingsTabs.PositionFmt", VisiblePosition, VisibleTotal)
        : LocalizationService.Instance["SettingsTabs.DisabledBadge"];

    public string AccessibleLabel
    {
        get
        {
            var loc = LocalizationService.Instance;
            var state = IsEnabled ? loc["SettingsTabs.StateEnabled"] : loc["SettingsTabs.StateDisabled"];
            return IsEnabled && VisiblePosition > 0
                ? $"{DisplayTitle} ({VisiblePosition}/{VisibleTotal}) — {state}"
                : $"{DisplayTitle} — {state}";
        }
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(PositionSummary));
        OnPropertyChanged(nameof(AccessibleLabel));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? prop = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

/// <summary>
/// Manages Dare Software Center's 30-tab Settings architecture (modeled after Dare World Radio).
/// Guarantees 100% accurate PositionInSet / SizeOfSet calculations for NVDA and JAWS whenever
/// tabs are enabled or disabled, and preserves the exact positions of the 4 general tabs:
///   - Tab 8: Updates (Ažuriranja)
///   - Tab 13: What's New &amp; Changed (Šta je novo i izmenjeno)
///   - Tab 14: Download Statistics (Statistika preuzimanja)
///   - Tab 15: Update Statistics (Statistika ažuriranja)
/// </summary>
public sealed class SettingsTabManager
{
    public const int TotalTabCount = 30;

    public const string KeyGeneral = "general";
    public const string KeyUpdates = "updates";
    public const string KeyWhatsNew = "whats_new";
    public const string KeyDownloadStats = "download_stats";
    public const string KeyUpdateStats = "update_stats";
    public const string KeyTabVisibility = "tab_visibility";

    private readonly List<SettingsTabDefinition> _tabs;

    public IReadOnlyList<SettingsTabDefinition> Tabs => _tabs;

    public int EnabledTabCount => _tabs.Count(t => t.IsEnabled);

    public SettingsTabManager(IEnumerable<string>? disabledTabKeys = null)
    {
        _tabs = CreateCanonical30Tabs();
        ApplyDisabledKeys(disabledTabKeys);
    }

    public void ApplyDisabledKeys(IEnumerable<string>? disabledTabKeys)
    {
        var disabled = new HashSet<string>(
            (disabledTabKeys ?? Array.Empty<string>()).Where(k => !string.IsNullOrWhiteSpace(k)),
            StringComparer.OrdinalIgnoreCase);

        foreach (var tab in _tabs)
        {
            tab.IsEnabled = !tab.CanDisable || !disabled.Contains(tab.Key);
        }

        RecalculateVisiblePositions();
    }

    public void SetTabEnabled(string key, bool enabled)
    {
        var tab = _tabs.FirstOrDefault(t => t.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (tab is null || !tab.CanDisable) return;
        tab.IsEnabled = enabled;
        RecalculateVisiblePositions();
    }

    public void EnableAllTabs()
    {
        foreach (var tab in _tabs)
            tab.IsEnabled = true;
        RecalculateVisiblePositions();
    }

    public List<string> GetDisabledTabKeys()
        => _tabs.Where(t => !t.IsEnabled).Select(t => t.Key).ToList();

    public void RecalculateVisiblePositions()
    {
        var visibleCount = _tabs.Count(t => t.IsEnabled);
        var pos = 0;
        foreach (var tab in _tabs)
        {
            if (tab.IsEnabled)
            {
                pos++;
                tab.VisiblePosition = pos;
                tab.VisibleTotal = visibleCount;
            }
            else
            {
                tab.VisiblePosition = 0;
                tab.VisibleTotal = visibleCount;
            }
        }
    }

    public SettingsTabDefinition? GetTabByKey(string key)
        => _tabs.FirstOrDefault(t => t.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public int GetCanonicalIndex(string key)
        => _tabs.FindIndex(t => t.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public void RefreshLocalization()
    {
        foreach (var tab in _tabs)
            tab.RefreshLocalization();
    }

    private static List<SettingsTabDefinition> CreateCanonical30Tabs() =>
    [
        new() { CanonicalNumber = 1,  Key = KeyGeneral,       TitleLocKey = "SetTab.01.General",       CanDisable = false },
        new() { CanonicalNumber = 2,  Key = "installation",   TitleLocKey = "SetTab.02.Installation" },
        new() { CanonicalNumber = 3,  Key = "catalog",        TitleLocKey = "SetTab.03.Catalog" },
        new() { CanonicalNumber = 4,  Key = "appearance",     TitleLocKey = "SetTab.04.Appearance" },
        new() { CanonicalNumber = 5,  Key = "accessibility",  TitleLocKey = "SetTab.05.Accessibility" },
        new() { CanonicalNumber = 6,  Key = "privacy",        TitleLocKey = "SetTab.06.Privacy" },
        new() { CanonicalNumber = 7,  Key = "downloads",      TitleLocKey = "SetTab.07.Downloads" },
        new() { CanonicalNumber = 8,  Key = KeyUpdates,       TitleLocKey = "SetTab.08.Updates" },
        new() { CanonicalNumber = 9,  Key = "help",           TitleLocKey = "SetTab.09.Help" },
        new() { CanonicalNumber = 10, Key = "shortcuts",      TitleLocKey = "SetTab.10.Shortcuts" },
        new() { CanonicalNumber = 11, Key = "winget",         TitleLocKey = "SetTab.11.WinGet" },
        new() { CanonicalNumber = 12, Key = "software_upd",   TitleLocKey = "SetTab.12.SoftwareUpdates" },
        new() { CanonicalNumber = 13, Key = KeyWhatsNew,      TitleLocKey = "SetTab.13.WhatsNew" },
        new() { CanonicalNumber = 14, Key = KeyDownloadStats, TitleLocKey = "SetTab.14.DownloadStats" },
        new() { CanonicalNumber = 15, Key = KeyUpdateStats,   TitleLocKey = "SetTab.15.UpdateStats" },
        new() { CanonicalNumber = 16, Key = "import_export",  TitleLocKey = "SetTab.16.ImportExport" },
        new() { CanonicalNumber = 17, Key = "layout",         TitleLocKey = "SetTab.17.Layout" },
        new() { CanonicalNumber = 18, Key = "task_queue",     TitleLocKey = "SetTab.18.TaskQueue" },
        new() { CanonicalNumber = 19, Key = "notifications",  TitleLocKey = "SetTab.19.Notifications" },
        new() { CanonicalNumber = 20, Key = "about",          TitleLocKey = "SetTab.20.About" },
        new() { CanonicalNumber = 21, Key = "categories",     TitleLocKey = "SetTab.21.Categories" },
        new() { CanonicalNumber = 22, Key = "fallback_mode",  TitleLocKey = "SetTab.22.FallbackMode" },
        new() { CanonicalNumber = 23, Key = "personalization",TitleLocKey = "SetTab.23.Personalization" },
        new() { CanonicalNumber = 24, Key = "network",        TitleLocKey = "SetTab.24.Network" },
        new() { CanonicalNumber = 25, Key = "uninstall",      TitleLocKey = "SetTab.25.Uninstall" },
        new() { CanonicalNumber = 26, Key = "performance",    TitleLocKey = "SetTab.26.Performance" },
        new() { CanonicalNumber = 27, Key = "storage_cache",  TitleLocKey = "SetTab.27.StorageCache" },
        new() { CanonicalNumber = 28, Key = "backup_rollback",TitleLocKey = "SetTab.28.BackupRollback" },
        new() { CanonicalNumber = 29, Key = KeyTabVisibility, TitleLocKey = "SetTab.29.TabVisibility", CanDisable = false },
        new() { CanonicalNumber = 30, Key = "diagnostics",    TitleLocKey = "SetTab.30.Diagnostics" }
    ];
}

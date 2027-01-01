using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;

namespace DareSoftwareCenter.ViewModels;

public sealed partial class MainViewModel
{
    // ==================== VERSION 4.3 — 30-TAB SETTINGS, 4 NEW GENERAL TABS & AUDACITY ====================

    public ObservableCollection<SettingsTabDefinition> SettingsTabs { get; } = new();
    public ObservableCollection<VersionReleaseDisplayItem> VersionHistoryItems { get; } = new();
    public ObservableCollection<ReleaseDownloadInfo> StatsReleases { get; } = new();
    public ObservableCollection<UpdateStatsEventRecord> UpdateStatsEvents { get; } = new();

    private bool _rememberLastSettingsTab = true;
    private int _lastSettingsTabIndex;
    private string _updateCheckInterval = "Startup";
    private bool _verifyUpdateSha256Strict = true;
    private bool _keepPreUpdateBackup = true;
    private bool _showWhatsNewAfterUpdate = true;
    private bool _autoLoadDownloadStats = true;
    private bool _includePrereleasesInStats;
    private bool _showAccessibilityInfoInLists = true;
    private bool _confirmBeforeInstall = true;
    private bool _confirmBeforeUninstall = true;
    private bool _confirmBeforeExternalLinks;
    private bool _autoCleanOldUpdateArtifacts = true;
    private bool _verboseDiagnosticLogging;
    private string _defaultStartupPage = "Home";
    private bool _rememberLastPage;
    private bool _compactMode;
    private bool _enhancedFocusIndicator = true;
    private int _networkTimeoutSeconds = 18;
    private bool _preferQuietRegistryUninstall = true;
    private bool _autoClearCompletedTasks;

    // Tab 8: Updates
    private string _appUpdateTabStatusText = string.Empty;
    private bool _isCheckingAppUpdatesTab;

    // Tab 13: What's New & Changed
    private bool _showAllVersionHistory;
    private string _whatsNewStatusText = string.Empty;

    // Tab 14: Download Statistics (GitHub Releases — package downloads, NOT unique people)
    private bool _isLoadingDownloadStatsTab;
    private DownloadStatisticsSnapshot? _downloadStatsSnapshot;
    private string _statsTotalDownloadsDisplay = "—";
    private string _statsSetupDownloadsDisplay = "—";
    private string _statsPortableDownloadsDisplay = "—";
    private string _statsLatestVersionDisplay = "—";
    private string _statsLastRefreshedDisplay = "—";
    private string _statsTabStatusText = string.Empty;

    // Tab 15: Update Statistics (Real local self-update records — strictly separate from downloads)
    private AppUpdateStatisticsData _updateStatsData = new();
    private string _updateStatsTabStatusText = string.Empty;

    // Tab 30: Diagnostics & Tab 27: Storage
    private string _storageSummaryText = string.Empty;
    private string _diagnosticsSelfCheckText = string.Empty;

    public event Action? SettingsTabsVisibilityChanged;

    public bool RememberLastSettingsTab { get => _rememberLastSettingsTab; set => SetProperty(ref _rememberLastSettingsTab, value); }
    public int LastSettingsTabIndex { get => _lastSettingsTabIndex; set => SetProperty(ref _lastSettingsTabIndex, value); }
    public string UpdateCheckInterval { get => _updateCheckInterval; set => SetProperty(ref _updateCheckInterval, value); }
    public bool VerifyUpdateSha256Strict { get => _verifyUpdateSha256Strict; set => SetProperty(ref _verifyUpdateSha256Strict, value); }
    public bool KeepPreUpdateBackup { get => _keepPreUpdateBackup; set => SetProperty(ref _keepPreUpdateBackup, value); }
    public bool ShowWhatsNewAfterUpdate { get => _showWhatsNewAfterUpdate; set => SetProperty(ref _showWhatsNewAfterUpdate, value); }
    public bool AutoLoadDownloadStats { get => _autoLoadDownloadStats; set => SetProperty(ref _autoLoadDownloadStats, value); }
    public bool IncludePrereleasesInStats { get => _includePrereleasesInStats; set => SetProperty(ref _includePrereleasesInStats, value); }
    public bool ShowAccessibilityInfoInLists { get => _showAccessibilityInfoInLists; set => SetProperty(ref _showAccessibilityInfoInLists, value); }
    public bool ConfirmBeforeInstall { get => _confirmBeforeInstall; set => SetProperty(ref _confirmBeforeInstall, value); }
    public bool ConfirmBeforeUninstall { get => _confirmBeforeUninstall; set => SetProperty(ref _confirmBeforeUninstall, value); }
    public bool ConfirmBeforeExternalLinks { get => _confirmBeforeExternalLinks; set => SetProperty(ref _confirmBeforeExternalLinks, value); }
    public bool AutoCleanOldUpdateArtifacts { get => _autoCleanOldUpdateArtifacts; set => SetProperty(ref _autoCleanOldUpdateArtifacts, value); }
    public bool VerboseDiagnosticLogging { get => _verboseDiagnosticLogging; set => SetProperty(ref _verboseDiagnosticLogging, value); }
    public string DefaultStartupPage { get => _defaultStartupPage; set => SetProperty(ref _defaultStartupPage, value); }
    public bool RememberLastPage { get => _rememberLastPage; set => SetProperty(ref _rememberLastPage, value); }
    public bool CompactMode { get => _compactMode; set => SetProperty(ref _compactMode, value); }
    public bool EnhancedFocusIndicator { get => _enhancedFocusIndicator; set => SetProperty(ref _enhancedFocusIndicator, value); }
    public int NetworkTimeoutSeconds { get => _networkTimeoutSeconds; set => SetProperty(ref _networkTimeoutSeconds, Math.Clamp(value, 5, 60)); }
    public bool PreferQuietRegistryUninstall { get => _preferQuietRegistryUninstall; set => SetProperty(ref _preferQuietRegistryUninstall, value); }
    public bool AutoClearCompletedTasks { get => _autoClearCompletedTasks; set => SetProperty(ref _autoClearCompletedTasks, value); }

    // Tab 8 properties
    public string CurrentAppVersionDisplay => $"Dare Software Center {AppUpdateService.AppVersion}";
    public string OfficialRepoUrlDisplay => AppUpdateService.OfficialRepoUrl;
    public string OfficialReleasesUrlDisplay => AppUpdateService.OfficialReleasesPageUrl;
    public string AppUpdateTabStatusText { get => _appUpdateTabStatusText; set => SetProperty(ref _appUpdateTabStatusText, value); }
    public bool IsCheckingAppUpdatesTab { get => _isCheckingAppUpdatesTab; set => SetProperty(ref _isCheckingAppUpdatesTab, value); }

    // Tab 13 properties
    public bool ShowAllVersionHistory
    {
        get => _showAllVersionHistory;
        set
        {
            if (SetProperty(ref _showAllVersionHistory, value))
            {
                RebuildVersionHistoryItems();
                OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
            }
        }
    }

    public string ToggleAllVersionHistoryButtonText => ShowAllVersionHistory
        ? Loc["WhatsNew.BtnShowLatestOnly"]
        : Loc["WhatsNew.BtnShowAllVersions"];

    public string LatestVersionBannerTitle => VersionHistory.LatestRelease is { } rel
        ? $"Dare Software Center {rel.Version} ({rel.ReleaseDate})"
        : CurrentAppVersionDisplay;

    public string LatestVersionBannerSummary => VersionHistory.LatestRelease is { } rel
        ? VersionHistoryService.ResolveLocalizedText(rel.SummarySr, rel.SummaryEn, Loc.CurrentLanguage)
        : string.Empty;

    public string WhatsNewStatusText { get => _whatsNewStatusText; set => SetProperty(ref _whatsNewStatusText, value); }

    // Tab 14 properties
    public bool IsLoadingDownloadStatsTab { get => _isLoadingDownloadStatsTab; set => SetProperty(ref _isLoadingDownloadStatsTab, value); }
    public string StatsTotalDownloadsDisplay { get => _statsTotalDownloadsDisplay; set => SetProperty(ref _statsTotalDownloadsDisplay, value); }
    public string StatsSetupDownloadsDisplay { get => _statsSetupDownloadsDisplay; set => SetProperty(ref _statsSetupDownloadsDisplay, value); }
    public string StatsPortableDownloadsDisplay { get => _statsPortableDownloadsDisplay; set => SetProperty(ref _statsPortableDownloadsDisplay, value); }
    public string StatsLatestVersionDisplay { get => _statsLatestVersionDisplay; set => SetProperty(ref _statsLatestVersionDisplay, value); }
    public string StatsLastRefreshedDisplay { get => _statsLastRefreshedDisplay; set => SetProperty(ref _statsLastRefreshedDisplay, value); }
    public string StatsTabStatusText { get => _statsTabStatusText; set => SetProperty(ref _statsTabStatusText, value); }
    public bool HasDownloadStatsData => _downloadStatsSnapshot is not null;

    // Tab 15 properties
    public string UpdateStatsSuccessfulDisplay => _updateStatsData.TotalSuccessfulUpdates.ToString("N0");
    public string UpdateStatsPackagesDownloadedDisplay => _updateStatsData.TotalUpdatePackagesDownloaded.ToString("N0");
    public string UpdateStatsFailedDisplay => _updateStatsData.TotalFailedOrRolledBackUpdates.ToString("N0");
    public string UpdateStatsChecksDisplay => _updateStatsData.TotalChecksPerformed.ToString("N0");
    public string UpdateStatsLastSuccessfulDisplay => _updateStatsData.LastSuccessfulUpdateUtc.HasValue
        ? $"{_updateStatsData.LastSuccessfulUpdateUtc.Value.ToLocalTime():dd.MM.yyyy. HH:mm} ({_updateStatsData.LastSuccessfulFromVersion} → {_updateStatsData.LastSuccessfulToVersion})"
        : "—";
    public string UpdateStatsLastCheckDisplay => _updateStatsData.LastCheckUtc.HasValue
        ? _updateStatsData.LastCheckUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
        : "—";
    public string UpdateStatsTabStatusText { get => _updateStatsTabStatusText; set => SetProperty(ref _updateStatsTabStatusText, value); }

    // Tab 29 properties (30-tab visibility)
    public string EnabledTabsSummaryText =>
        Loc.Format("SettingsTabs.ActiveCountFmt", SettingsTabsManager.EnabledTabCount, SettingsTabManager.TotalTabCount);

    // Tab 27 & 30 properties
    public string StorageSummaryText { get => _storageSummaryText; set => SetProperty(ref _storageSummaryText, value); }
    public string DiagnosticsSelfCheckText { get => _diagnosticsSelfCheckText; set => SetProperty(ref _diagnosticsSelfCheckText, value); }

    private void InitializeVersion43State()
    {
        SettingsTabs.Clear();
        foreach (var tab in SettingsTabsManager.Tabs)
            SettingsTabs.Add(tab);

        RebuildVersionHistoryItems();
        RefreshUpdateStats(announce: false);
        RefreshStorageSummary();
        AppUpdateTabStatusText = Loc.Format("AppUpdate.CurrentSummary", AppUpdateService.AppVersion, RunModeDisplay);
    }

    private void LoadVersion43SettingsFromModel(AppSettings s)
    {
        _rememberLastSettingsTab = s.RememberLastSettingsTab;
        _lastSettingsTabIndex = s.LastSettingsTabIndex;
        _updateCheckInterval = string.IsNullOrWhiteSpace(s.UpdateCheckInterval) ? "Startup" : s.UpdateCheckInterval;
        _verifyUpdateSha256Strict = s.VerifyUpdateSha256Strict;
        _keepPreUpdateBackup = s.KeepPreUpdateBackup;
        _showWhatsNewAfterUpdate = s.ShowWhatsNewAfterUpdate;
        _autoLoadDownloadStats = s.AutoLoadDownloadStats;
        _includePrereleasesInStats = s.IncludePrereleasesInStats;
        _showAccessibilityInfoInLists = s.ShowAccessibilityInfoInLists;
        _confirmBeforeInstall = s.ConfirmBeforeInstall;
        _confirmBeforeUninstall = s.ConfirmBeforeUninstall;
        _confirmBeforeExternalLinks = s.ConfirmBeforeExternalLinks;
        _autoCleanOldUpdateArtifacts = s.AutoCleanOldUpdateArtifacts;
        _verboseDiagnosticLogging = s.VerboseDiagnosticLogging;
        _defaultStartupPage = string.IsNullOrWhiteSpace(s.DefaultStartupPage) ? "Home" : s.DefaultStartupPage;
        _rememberLastPage = s.RememberLastPage;
        _compactMode = s.CompactMode;
        _enhancedFocusIndicator = s.EnhancedFocusIndicator;
        _networkTimeoutSeconds = Math.Clamp(s.NetworkTimeoutSeconds <= 0 ? 18 : s.NetworkTimeoutSeconds, 5, 60);
        _preferQuietRegistryUninstall = s.PreferQuietRegistryUninstall;
        _autoClearCompletedTasks = s.AutoClearCompletedTasks;
    }

    private void ApplyVersion43SettingsToModel(AppSettings s)
    {
        s.RememberLastSettingsTab = RememberLastSettingsTab;
        s.LastSettingsTabIndex = LastSettingsTabIndex;
        s.DisabledSettingsTabs = SettingsTabsManager.GetDisabledTabKeys();
        s.UpdateCheckInterval = UpdateCheckInterval;
        s.VerifyUpdateSha256Strict = VerifyUpdateSha256Strict;
        s.KeepPreUpdateBackup = KeepPreUpdateBackup;
        s.ShowWhatsNewAfterUpdate = ShowWhatsNewAfterUpdate;
        s.AutoLoadDownloadStats = AutoLoadDownloadStats;
        s.IncludePrereleasesInStats = IncludePrereleasesInStats;
        s.ShowAccessibilityInfoInLists = ShowAccessibilityInfoInLists;
        s.ConfirmBeforeInstall = ConfirmBeforeInstall;
        s.ConfirmBeforeUninstall = ConfirmBeforeUninstall;
        s.ConfirmBeforeExternalLinks = ConfirmBeforeExternalLinks;
        s.AutoCleanOldUpdateArtifacts = AutoCleanOldUpdateArtifacts;
        s.VerboseDiagnosticLogging = VerboseDiagnosticLogging;
        s.DefaultStartupPage = DefaultStartupPage;
        s.RememberLastPage = RememberLastPage;
        s.CompactMode = CompactMode;
        s.EnhancedFocusIndicator = EnhancedFocusIndicator;
        s.NetworkTimeoutSeconds = NetworkTimeoutSeconds;
        s.PreferQuietRegistryUninstall = PreferQuietRegistryUninstall;
        s.AutoClearCompletedTasks = AutoClearCompletedTasks;
    }

    private void RefreshVersion43Localization()
    {
        SettingsTabsManager.RefreshLocalization();
        RebuildVersionHistoryItems();
        RefreshUpdateStats(announce: false);
        OnPropertyChanged(nameof(EnabledTabsSummaryText));
        OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
        OnPropertyChanged(nameof(LatestVersionBannerTitle));
        OnPropertyChanged(nameof(LatestVersionBannerSummary));
        AppUpdateTabStatusText = Loc.Format("AppUpdate.CurrentSummary", AppUpdateService.AppVersion, RunModeDisplay);
    }

    // ==================== TAB 8: APP UPDATES ====================

    public async Task CheckAppUpdatesFromSettingsTabAsync()
    {
        if (IsCheckingAppUpdatesTab) return;
        IsCheckingAppUpdatesTab = true;
        AppUpdateTabStatusText = Loc["Update_Status_Checking"];
        Announcer.Announce(AppUpdateTabStatusText);

        try
        {
            var res = await AppUpdater.CheckForUpdateAsync();
            RefreshUpdateStats(announce: false);

            if (!res.Success)
            {
                AppUpdateTabStatusText = res.ErrorMessage ?? Loc["Update_Err_CheckFailed"];
                Announcer.AnnounceError(AppUpdateTabStatusText);
                return;
            }

            if (res.IsUpdateAvailable && res.LatestRelease is not null)
            {
                AppUpdateTabStatusText = Loc.Format("AppUpdate.Available", res.LatestRelease.Version, res.CurrentVersion);
                Announcer.Announce(AppUpdateTabStatusText, assertive: true);
                RunOnUi(() => PresentStartupUpdatePrompt(res));
            }
            else
            {
                // Never show update prompt when already running the latest version!
                AppUpdateTabStatusText = Loc.Format("Update_Msg_UpToDate", res.CurrentVersion);
                Announcer.Announce(AppUpdateTabStatusText);
            }
        }
        finally
        {
            IsCheckingAppUpdatesTab = false;
        }
    }

    // ==================== TAB 13: WHAT'S NEW & CHANGED ====================

    public void RebuildVersionHistoryItems()
    {
        var all = VersionHistory.BuildDisplayItems(Loc);
        VersionHistoryItems.Clear();
        var itemsToShow = ShowAllVersionHistory ? all : all.Take(1);
        foreach (var item in itemsToShow)
            VersionHistoryItems.Add(item);

        OnPropertyChanged(nameof(LatestVersionBannerTitle));
        OnPropertyChanged(nameof(LatestVersionBannerSummary));
    }

    public string CopyWhatsNewRelease(VersionReleaseDisplayItem? item = null)
    {
        var target = item ?? VersionHistoryItems.FirstOrDefault();
        var text = target?.CopyableText;
        if (string.IsNullOrWhiteSpace(text) && VersionHistory.LatestRelease is not null)
            text = VersionHistory.FormatSingleVersionForCopy(VersionHistory.LatestRelease, Loc);

        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        try { Clipboard.SetText(text); } catch { }
        var msg = Loc["WhatsNew.MsgCopied"];
        WhatsNewStatusText = msg;
        StatusBarText = msg;
        Announcer.Announce(msg);
        return text;
    }

    public string CopyWhatsNewSection(VersionReleaseSectionItem? section)
    {
        if (section is null || string.IsNullOrWhiteSpace(section.CopyText))
            return string.Empty;

        try { Clipboard.SetText(section.CopyText); } catch { }
        var msg = !string.IsNullOrWhiteSpace(section.CopiedAnnouncement)
            ? section.CopiedAnnouncement
            : Loc["WhatsNew.MsgCopied"];
        WhatsNewStatusText = msg;
        StatusBarText = msg;
        Announcer.Announce(msg);
        return section.CopyText;
    }

    public string CopyAllWhatsNewHistory()
    {
        var text = VersionHistory.FormatAllVersionsForCopy(Loc);
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        try { Clipboard.SetText(text); } catch { }
        var msg = Loc["WhatsNew.MsgAllCopied"];
        WhatsNewStatusText = msg;
        StatusBarText = msg;
        Announcer.Announce(msg);
        return text;
    }

    // ==================== TAB 14: DOWNLOAD STATISTICS (GITHUB RELEASES) ====================

    public async Task EnsureDownloadStatsLoadedForTabAsync(bool forceRefresh = false)
    {
        if (IsLoadingDownloadStatsTab) return;
        if (!forceRefresh && _downloadStatsSnapshot is not null) return;

        IsLoadingDownloadStatsTab = true;
        StatsTabStatusText = Loc["Stats.Loading"];
        if (forceRefresh) Announcer.Announce(StatsTabStatusText);

        try
        {
            var result = await DownloadStats.LoadStatisticsAsync(forceRefresh);
            _downloadStatsSnapshot = result.Snapshot;

            RunOnUi(() =>
            {
                StatsReleases.Clear();
                if (_downloadStatsSnapshot is null)
                {
                    StatsTotalDownloadsDisplay = "—";
                    StatsSetupDownloadsDisplay = "—";
                    StatsPortableDownloadsDisplay = "—";
                    StatsLatestVersionDisplay = "—";
                    StatsLastRefreshedDisplay = "—";
                    StatsTabStatusText = Loc.Format("Stats.LoadFailed", result.WarningMessage ?? Loc["Common.Unknown"]);
                }
                else
                {
                    StatsTotalDownloadsDisplay = _downloadStatsSnapshot.TotalDownloads.ToString("N0");
                    StatsSetupDownloadsDisplay = _downloadStatsSnapshot.SetupExeDownloads.ToString("N0");
                    StatsPortableDownloadsDisplay = _downloadStatsSnapshot.PortableZipDownloads.ToString("N0");
                    StatsLatestVersionDisplay = $"v{_downloadStatsSnapshot.LatestVersion} ({_downloadStatsSnapshot.LatestVersionDownloads:N0})";
                    var fetchedLocal = _downloadStatsSnapshot.FetchedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");
                    StatsLastRefreshedDisplay = fetchedLocal;

                    foreach (var rel in _downloadStatsSnapshot.Releases)
                        StatsReleases.Add(rel);

                    StatsTabStatusText = result.GitHubUnavailableFallback
                        ? Loc.Format("Stats.OfflineCacheStatus", fetchedLocal)
                        : (result.FromCache
                            ? Loc.Format("Stats.CachedStatus", fetchedLocal)
                            : Loc.Format("Stats.LiveStatus", fetchedLocal));

                    UpdateTotalDownloadsDisplay(_downloadStatsSnapshot.TotalDownloads);
                }

                OnPropertyChanged(nameof(HasDownloadStatsData));
                if (forceRefresh) Announcer.Announce(StatsTabStatusText);
            });
        }
        finally
        {
            IsLoadingDownloadStatsTab = false;
        }
    }

    public string BuildAndCopyDownloadStatsReport()
    {
        if (_downloadStatsSnapshot is null) return string.Empty;

        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center — {Loc["Stats.Title"]}");
        sb.AppendLine($"GitHub: {AppUpdateService.OfficialRepoUrl}");
        sb.AppendLine(Loc.Format("Stats.ReportRefreshed", _downloadStatsSnapshot.FetchedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")));
        sb.AppendLine();
        sb.AppendLine($"{Loc["Stats.TotalDownloads"]}: {_downloadStatsSnapshot.TotalDownloads:N0}");
        sb.AppendLine($"  {Loc["Stats.SetupDownloads"]}: {_downloadStatsSnapshot.SetupExeDownloads:N0}");
        sb.AppendLine($"  {Loc["Stats.PortableDownloads"]}: {_downloadStatsSnapshot.PortableZipDownloads:N0}");
        sb.AppendLine(Loc.Format("Stats.ReportLatestFormat", _downloadStatsSnapshot.LatestVersion, _downloadStatsSnapshot.LatestVersionDownloads));
        sb.AppendLine();
        sb.AppendLine(Loc["Stats.AccuracyDisclaimer"]);
        sb.AppendLine();
        sb.AppendLine(Loc["Stats.ReportByVersion"]);
        foreach (var r in _downloadStatsSnapshot.Releases)
            sb.AppendLine($"  - {r.AccessibleSummary}");

        var text = sb.ToString().Trim();
        try { Clipboard.SetText(text); } catch { }
        var msg = Loc["Stats.CopiedReport"];
        StatsTabStatusText = msg;
        StatusBarText = msg;
        Announcer.Announce(msg);
        return text;
    }

    // ==================== TAB 15: UPDATE STATISTICS (REAL LOCAL SELF-UPDATE EVIDENCE) ====================

    public void RefreshUpdateStats(bool announce = true)
    {
        _updateStatsData = AppUpdateStats.Load();
        RunOnUi(() =>
        {
            UpdateStatsEvents.Clear();
            foreach (var ev in _updateStatsData.Events)
                UpdateStatsEvents.Add(ev);

            OnPropertyChanged(nameof(UpdateStatsSuccessfulDisplay));
            OnPropertyChanged(nameof(UpdateStatsPackagesDownloadedDisplay));
            OnPropertyChanged(nameof(UpdateStatsFailedDisplay));
            OnPropertyChanged(nameof(UpdateStatsChecksDisplay));
            OnPropertyChanged(nameof(UpdateStatsLastSuccessfulDisplay));
            OnPropertyChanged(nameof(UpdateStatsLastCheckDisplay));

            UpdateStatsTabStatusText = Loc.Format(
                "UpdateStats.SummaryAnnounce",
                _updateStatsData.TotalSuccessfulUpdates,
                _updateStatsData.TotalUpdatePackagesDownloaded,
                _updateStatsData.TotalChecksPerformed);

            if (announce)
                Announcer.Announce(UpdateStatsTabStatusText);
        });
    }

    public string BuildAndCopyUpdateStatsReport()
    {
        _updateStatsData = AppUpdateStats.Load();
        var text = AppUpdateStats.FormatAccessibleReport(_updateStatsData, AppUpdateService.AppVersion);
        try { Clipboard.SetText(text); } catch { }
        var msg = Loc["UpdateStats.CopiedReport"];
        UpdateStatsTabStatusText = msg;
        StatusBarText = msg;
        Announcer.Announce(msg);
        return text;
    }

    // ==================== TAB 29: 30-TAB VISIBILITY MANAGEMENT ====================

    public void ToggleSettingsTabVisibility(string tabKey, bool isEnabled)
    {
        SettingsTabsManager.SetTabEnabled(tabKey, isEnabled);
        SettingsService.Current.DisabledSettingsTabs = SettingsTabsManager.GetDisabledTabKeys();
        SettingsService.Save();
        OnPropertyChanged(nameof(EnabledTabsSummaryText));
        SettingsTabsVisibilityChanged?.Invoke();
        Announcer.Announce(EnabledTabsSummaryText);
    }

    public void EnableAll30SettingsTabs()
    {
        SettingsTabsManager.EnableAllTabs();
        SettingsService.Current.DisabledSettingsTabs = new List<string>();
        SettingsService.Save();
        OnPropertyChanged(nameof(EnabledTabsSummaryText));
        SettingsTabsVisibilityChanged?.Invoke();
        Announcer.Announce(EnabledTabsSummaryText);
    }

    public void SaveRememberedSettingsTabIndex(int index)
    {
        LastSettingsTabIndex = Math.Clamp(index, 0, SettingsTabManager.TotalTabCount - 1);
        if (RememberLastSettingsTab)
        {
            SettingsService.Current.LastSettingsTabIndex = LastSettingsTabIndex;
            try { SettingsService.Save(); } catch { }
        }
    }

    // ==================== TAB 27 & 30: STORAGE, BACKUP & DIAGNOSTICS ====================

    public void RefreshStorageSummary()
    {
        long DirBytes(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            try { return Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length); }
            catch { return 0; }
        }

        var dataMb = DirBytes(Paths.DataDirectory) / (1024.0 * 1024.0);
        var logsMb = DirBytes(Paths.LogsDirectory) / (1024.0 * 1024.0);
        var dlMb = DirBytes(Paths.DownloadsDirectory) / (1024.0 * 1024.0);
        var updMb = DirBytes(Paths.UpdatesDirectory) / (1024.0 * 1024.0);
        StorageSummaryText = Loc.Format("Storage.SummaryFmt", dataMb, logsMb, dlMb, updMb);
    }

    public void CleanOldUpdateArtifactsNow()
    {
        var cleaned = AppUpdater.CleanupOldUpdateArtifacts();
        RefreshStorageSummary();
        var msg = Loc.Format("Storage.CleanedUpdateArtifacts", cleaned);
        StatusBarText = msg;
        Announcer.Announce(msg);
    }

    public void RunDiagnosticsSelfCheck()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center {AppUpdateService.AppVersion} ({RunModeDisplay})");
        sb.AppendLine($"Catalog DB: {(CatalogDb.HasDatabase ? "OK" : "MISSING")} ({TotalCatalogCount:N0} packages)");
        sb.AppendLine($"WinGet: {(IsWinGetAvailable ? WinGet.CurrentStatus.Version : "Fallback mode")}");
        sb.AppendLine($"Installed detected: {InstalledCount:N0} | Updates available: {UpdatesCount:N0}");
        sb.AppendLine($"Active Settings Tabs: {SettingsTabsManager.EnabledTabCount}/{SettingsTabManager.TotalTabCount}");
        sb.AppendLine($"Verified Self-Updates: {_updateStatsData.TotalSuccessfulUpdates:N0} | Update Checks: {_updateStatsData.TotalChecksPerformed:N0}");
        sb.AppendLine($"Data Dir: {Paths.DataDirectory}");
        DiagnosticsSelfCheckText = sb.ToString().Trim();
        Announcer.Announce(Loc["Diag.SelfCheckDone"]);
    }

    public string ExportSettingsBackupToJson(string filePath)
    {
        SaveSettings();
        var json = JsonSerializer.Serialize(SettingsService.Current, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, new UTF8Encoding(false));
        var msg = Loc.Format("ImportExport.BackupSaved", filePath);
        StatusBarText = msg;
        Announcer.Announce(msg);
        return filePath;
    }

    public bool ImportSettingsBackupFromJson(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (loaded is null) return false;

            LoadSettingsIntoProperties();
            SettingsTabsManager.ApplyDisabledKeys(loaded.DisabledSettingsTabs);
            LoadVersion43SettingsFromModel(loaded);
            SelectedLanguageCode = LocalizationService.NormalizeLanguageCode(loaded.Language);
            SelectedFontScale = loaded.FontScale;
            SilentInstall = loaded.SilentInstall;
            SelectedInstallScope = loaded.InstallScope;
            AnnounceProgress = loaded.AnnounceProgressUpdates;
            AutoCheckUpdates = loaded.AutoCheckUpdatesOnStartup;
            AutoCheckAppUpdates = loaded.AutoCheckAppUpdatesOnStartup;
            UseSystemLanguageForApps = loaded.UseSystemLanguageForInstalledApps;
            SaveSettings();
            SettingsTabsVisibilityChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("Greška pri uvozu podešavanja.", ex);
            return false;
        }
    }

    // ==================== AUDACITY 3.7.9 & 4.0 HELPERS ====================

    public bool IsAudacity3xInstalled(out string installedVersion)
    {
        installedVersion = string.Empty;
        var aud = _allInstalledApps.FirstOrDefault(a =>
            a.WingetId.Equals(ProgramAccessibilityService.AudacityLatestId, StringComparison.OrdinalIgnoreCase)
            || a.Name.Contains("Audacity", StringComparison.OrdinalIgnoreCase));

        if (aud is null) return false;
        installedVersion = aud.Version;
        if (VersionComparer.TryParse(aud.Version, out var parsed) && parsed.Segments.Length > 0 && parsed.Segments[0] == 3)
            return true;
        return false;
    }

    public void EnqueueInstallAudacity379(bool interactive = false)
    {
        var pkg = CatalogDb.GetPackageById(ProgramAccessibilityService.AudacityPrevious379Id)
                  ?? new AppPackage
                  {
                      Id = ProgramAccessibilityService.AudacityPrevious379Id,
                      Name = "Audacity 3.7.9",
                      LatestVersion = ProgramAccessibilityService.AudacityRecommendedVersion
                  };
        EnqueueInstall(pkg, interactive, ProgramAccessibilityService.AudacityRecommendedVersion);
    }

    public void EnqueueInstallAudacityLatest(bool interactive = false)
    {
        var pkg = CatalogDb.GetPackageById(ProgramAccessibilityService.AudacityLatestId)
                  ?? new AppPackage
                  {
                      Id = ProgramAccessibilityService.AudacityLatestId,
                      Name = "Audacity",
                      LatestVersion = "4.0.2"
                  };
        EnqueueInstall(pkg, interactive);
    }
}

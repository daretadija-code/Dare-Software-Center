using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;

namespace DareSoftwareCenter.ViewModels;

public enum AppPage
{
    Home = 0,
    Catalog = 1,
    Categories = 2,
    Installed = 3,
    Updates = 4,
    Tasks = 5,
    Settings = 6
}

public sealed partial class MainViewModel : ViewModelBase
{
    public AppPaths Paths { get; }
    public SettingsService SettingsService { get; }
    public LoggerService Logger { get; }
    public CatalogDatabaseService CatalogDb { get; }
    public WinGetService WinGet { get; }
    public RegistryInstalledAppsService RegistryApps { get; }
    public InstalledAppsAggregator Aggregator { get; }
    public UpdateDetectionService UpdateDetector { get; }
    public DirectManifestFallbackService FallbackService { get; }
    public OperationQueueService Queue { get; }
    public AppUpdateService AppUpdater { get; }
    public AppUpdateStatsService AppUpdateStats => AppUpdater.UpdateStats;
    public GitHubDownloadStatsService DownloadStats { get; }
    public VersionHistoryService VersionHistory { get; }
    public SettingsTabManager SettingsTabsManager { get; }
    public ScreenReaderAnnouncer Announcer { get; }
    public LocalizationService Loc => LocalizationService.Instance;

    private AppPage _activePage = AppPage.Home;
    private string _statusBarText = string.Empty;
    private bool _isLoading;
    private int _totalCatalogCount;
    private int _installedCount;
    private int _updatesCount;
    private string _winGetStatusText = string.Empty;
    private bool _isWinGetAvailable;

    // Home
    private string _homeQuickSearchText = string.Empty;
    private AppPackage? _selectedFeaturedApp;

    // Catalog
    private string _catalogSearchText = string.Empty;
    private string _selectedCatalogCategoryId = "all";
    private string _selectedSortMode = "relevance";
    private string _selectedCatalogStatusFilter = "all";
    private int _catalogTotalMatches;
    private int _catalogCurrentLimit = 300;
    private string _catalogShowingText = string.Empty;
    private bool _canLoadMoreCatalog;
    private AppPackage? _selectedCatalogApp;

    // Categories
    private CategoryInfo? _selectedCategory;
    private string _categoryFilterText = string.Empty;
    private string _selectedCategorySortMode = "default";
    private string _selectedCategoryAppsSortMode = "relevance";
    private bool _categoryInstalledOnly;
    private string _categoryAppsHeader = string.Empty;
    private AppPackage? _selectedCategoryApp;

    // Installed
    private string _installedFilterText = string.Empty;
    private string _installedCountDisplay = string.Empty;
    private InstalledApp? _selectedInstalledApp;
    private List<InstalledApp> _allInstalledApps = new();

    // Updates
    private UpdatableApp? _selectedUpdatableApp;
    private string _updatesSummaryText = string.Empty;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private int _pendingRefreshAfterCurrent;

    // Tasks / Log
    private string _logOutputText = string.Empty;

    // Settings (PERMANENT RULE: English is always the default language)
    private string _selectedLanguageCode = LocalizationService.DefaultLanguageCode;
    private double _selectedFontScale = 1.0;
    private bool _silentInstall = true;
    private string _selectedInstallScope = "default";
    private bool _announceProgress = true;
    private bool _autoCheckUpdates = true;
    private bool _autoCheckAppUpdates = true;
    private bool _useSystemLanguageForApps = true;
    private string _catalogInfoText = string.Empty;
    private string _totalDownloadsBadgeText = string.Empty;

    private Dictionary<string, InstalledApp> _installedByWingetId = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, InstalledApp> _installedByNormName = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _updatableIds = new(StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<AppPackage> FeaturedApps { get; } = new();
    public ObservableCollection<AppPackage> CatalogApps { get; } = new();
    public ObservableCollection<CategoryInfo> Categories { get; } = new();
    public ObservableCollection<CategoryInfo> BrowseCategories { get; } = new();
    public ObservableCollection<AppPackage> CategoryApps { get; } = new();
    public ObservableCollection<InstalledApp> InstalledApps { get; } = new();
    public ObservableCollection<UpdatableApp> UpdatableApps { get; } = new();
    public ObservableCollection<TaskQueueItem> Tasks => Queue.Tasks;

    public IReadOnlyList<LanguageOption> AvailableLanguages => Loc.AvailableLanguages;

    public event Action<AppPage>? PageNavigated;
    public event Action<double>? FontScaleChanged;
    public event Action<AppUpdateCheckResult>? AppUpdateDiscovered;
    public event Func<AppUpdateReleaseInfo, bool>? PromptUpdateAvailableRequested;
    public event Func<AppUpdateReleaseInfo, bool, bool>? OpenUpdateDialogWithAutoStartRequested;
    public event Action<string, string?, bool>? PostUpdateDialogRequested;
    public event EventHandler? ExitApplicationRequested;
    public event Action? LanguageApplied;

    public string? UpdatedFromVersion { get; set; }
    public string? UpdatedToVersion { get; set; }

    private bool _isUpdateDialogOpen;
    private bool _isCheckingAppUpdates;

    public MainViewModel()
    {
        Paths = new AppPaths();
        SettingsService = new SettingsService(Paths);
        Logger = new LoggerService(Paths);
        CatalogDb = new CatalogDatabaseService(Paths, Logger);
        WinGet = new WinGetService(Paths, Logger);
        RegistryApps = new RegistryInstalledAppsService();
        Aggregator = new InstalledAppsAggregator();
        UpdateDetector = new UpdateDetectionService();
        FallbackService = new DirectManifestFallbackService(Paths, Logger);
        var importer = new WinGetIndexImporter();
        Queue = new OperationQueueService(WinGet, FallbackService, CatalogDb, importer, Paths, SettingsService, Logger);
        AppUpdater = new AppUpdateService(Paths, Logger);
        DownloadStats = new GitHubDownloadStatsService(Paths, Logger);
        VersionHistory = new VersionHistoryService();
        SettingsTabsManager = new SettingsTabManager(SettingsService.Current.DisabledSettingsTabs);
        Announcer = new ScreenReaderAnnouncer { Enabled = SettingsService.Current.AnnounceProgressUpdates };

        LoadSettingsIntoProperties();
        var normalizedLang = LocalizationService.NormalizeLanguageCode(SettingsService.Current.Language);
        _selectedLanguageCode = normalizedLang;
        Loc.LoadLanguage(normalizedLang);
        InitializeVersion43State();

        Queue.AnnouncementRequested += (msg, assertive) =>
        {
            RunOnUi(() => StatusBarText = msg);
            Announcer.Announce(msg, assertive);
        };

        Queue.OutputLineReceived += line =>
        {
            RunOnUi(() =>
            {
                LogOutputText = Logger.GetSessionLog();
            });
        };

        Queue.CatalogUpdated += () =>
        {
            RunOnUi(() =>
            {
                LoadCatalogData();
                StatusBarText = Loc.Format("Catalog.Refreshed", TotalCatalogCount);
            });
        };

        Queue.InstalledStateChanged += () =>
        {
            _ = RefreshInstalledAndUpdatesAsync(announce: false);
        };

        StatusBarText = Loc["Common.Ready"];
        UpdatesSummaryText = Loc["Updates.NoneAvailable"];
        Logger.Info($"Dare Software Center {AppUpdateService.AppVersion} pokrenut (Režim: {(Paths.IsPortable ? "Portable" : "Instalirano")}, Podaci: {Paths.DataDirectory})");
        LogOutputText = Logger.GetSessionLog();
    }

    // ==================== PROPERTIES ====================

    public AppPage ActivePage
    {
        get => _activePage;
        set
        {
            if (SetProperty(ref _activePage, value))
            {
                OnPropertyChanged(nameof(IsHomeVisible));
                OnPropertyChanged(nameof(IsCatalogVisible));
                OnPropertyChanged(nameof(IsCategoriesVisible));
                OnPropertyChanged(nameof(IsInstalledVisible));
                OnPropertyChanged(nameof(IsUpdatesVisible));
                OnPropertyChanged(nameof(IsTasksVisible));
                OnPropertyChanged(nameof(IsSettingsVisible));
                PageNavigated?.Invoke(value);
                var pageTitle = GetPageDisplayName(value);
                Announcer.Announce(Loc.Format("Msg.PageChanged", pageTitle));
            }
        }
    }

    public Visibility IsHomeVisible => ActivePage == AppPage.Home ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsCatalogVisible => ActivePage == AppPage.Catalog ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsCategoriesVisible => ActivePage == AppPage.Categories ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsInstalledVisible => ActivePage == AppPage.Installed ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsUpdatesVisible => ActivePage == AppPage.Updates ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsTasksVisible => ActivePage == AppPage.Tasks ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IsSettingsVisible => ActivePage == AppPage.Settings ? Visibility.Visible : Visibility.Collapsed;

    public string StatusBarText { get => _statusBarText; set => SetProperty(ref _statusBarText, value); }
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (SetProperty(ref _isLoading, value))
                OnPropertyChanged(nameof(IsNotLoading));
        }
    }
    public bool IsNotLoading => !IsLoading;
    public int TotalCatalogCount
    {
        get => _totalCatalogCount;
        set
        {
            if (SetProperty(ref _totalCatalogCount, value))
                OnPropertyChanged(nameof(HomeCatalogCardAccessibleName));
        }
    }
    public int InstalledCount
    {
        get => _installedCount;
        set
        {
            if (SetProperty(ref _installedCount, value))
                OnPropertyChanged(nameof(HomeInstalledCardAccessibleName));
        }
    }
    public int UpdatesCount
    {
        get => _updatesCount;
        set
        {
            if (SetProperty(ref _updatesCount, value))
                OnPropertyChanged(nameof(HomeUpdatesCardAccessibleName));
        }
    }
    public string WinGetStatusText
    {
        get => _winGetStatusText;
        set
        {
            if (SetProperty(ref _winGetStatusText, value))
                OnPropertyChanged(nameof(HomeWinGetCardAccessibleName));
        }
    }
    public bool IsWinGetAvailable { get => _isWinGetAvailable; set => SetProperty(ref _isWinGetAvailable, value); }

    public string HomeCatalogCardAccessibleName => $"{Loc["Home.StatCatalog"]}: {TotalCatalogCount:N0}";
    public string HomeInstalledCardAccessibleName => $"{Loc["Home.StatInstalled"]}: {InstalledCount:N0}";
    public string HomeUpdatesCardAccessibleName => $"{Loc["Home.StatUpdates"]}: {UpdatesCount:N0}";
    public string HomeWinGetCardAccessibleName => $"{Loc["Home.StatWinGet"]}: {WinGetStatusText}";

    public string HomeQuickSearchText { get => _homeQuickSearchText; set => SetProperty(ref _homeQuickSearchText, value); }
    public AppPackage? SelectedFeaturedApp { get => _selectedFeaturedApp; set => SetProperty(ref _selectedFeaturedApp, value); }

    public string CatalogSearchText { get => _catalogSearchText; set => SetProperty(ref _catalogSearchText, value); }
    public string SelectedCatalogCategoryId
    {
        get => _selectedCatalogCategoryId;
        set
        {
            if (SetProperty(ref _selectedCatalogCategoryId, value))
            {
                _catalogCurrentLimit = 300;
                ExecuteCatalogQuery(announce: true);
            }
        }
    }
    public string SelectedSortMode
    {
        get => _selectedSortMode;
        set
        {
            if (SetProperty(ref _selectedSortMode, value))
                ExecuteCatalogQuery(announce: false);
        }
    }
    public string SelectedCatalogStatusFilter
    {
        get => _selectedCatalogStatusFilter;
        set
        {
            if (SetProperty(ref _selectedCatalogStatusFilter, value))
                ExecuteCatalogQuery(announce: true);
        }
    }
    public string CatalogShowingText { get => _catalogShowingText; set => SetProperty(ref _catalogShowingText, value); }
    public bool CanLoadMoreCatalog { get => _canLoadMoreCatalog; set => SetProperty(ref _canLoadMoreCatalog, value); }
    public AppPackage? SelectedCatalogApp { get => _selectedCatalogApp; set => SetProperty(ref _selectedCatalogApp, value); }

    public CategoryInfo? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
                LoadSelectedCategoryApps(announce: true);
        }
    }
    public string CategoryFilterText
    {
        get => _categoryFilterText;
        set
        {
            if (SetProperty(ref _categoryFilterText, value))
                LoadSelectedCategoryApps(announce: false);
        }
    }
    public string SelectedCategorySortMode
    {
        get => _selectedCategorySortMode;
        set
        {
            if (SetProperty(ref _selectedCategorySortMode, value))
                ResortBrowseCategories();
        }
    }
    public string SelectedCategoryAppsSortMode
    {
        get => _selectedCategoryAppsSortMode;
        set
        {
            if (SetProperty(ref _selectedCategoryAppsSortMode, value))
                LoadSelectedCategoryApps(announce: false);
        }
    }
    public bool CategoryInstalledOnly
    {
        get => _categoryInstalledOnly;
        set
        {
            if (SetProperty(ref _categoryInstalledOnly, value))
                LoadSelectedCategoryApps(announce: true);
        }
    }
    public string CategoryAppsHeader { get => _categoryAppsHeader; set => SetProperty(ref _categoryAppsHeader, value); }
    public AppPackage? SelectedCategoryApp { get => _selectedCategoryApp; set => SetProperty(ref _selectedCategoryApp, value); }

    public string InstalledFilterText
    {
        get => _installedFilterText;
        set
        {
            if (SetProperty(ref _installedFilterText, value))
                ApplyInstalledFilter();
        }
    }
    public string InstalledCountDisplay { get => _installedCountDisplay; set => SetProperty(ref _installedCountDisplay, value); }
    public InstalledApp? SelectedInstalledApp { get => _selectedInstalledApp; set => SetProperty(ref _selectedInstalledApp, value); }

    public UpdatableApp? SelectedUpdatableApp { get => _selectedUpdatableApp; set => SetProperty(ref _selectedUpdatableApp, value); }
    public string UpdatesSummaryText { get => _updatesSummaryText; set => SetProperty(ref _updatesSummaryText, value); }

    public string LogOutputText { get => _logOutputText; set => SetProperty(ref _logOutputText, value); }

    public string SelectedLanguageCode { get => _selectedLanguageCode; set => SetProperty(ref _selectedLanguageCode, value); }
    public double SelectedFontScale { get => _selectedFontScale; set => SetProperty(ref _selectedFontScale, value); }
    public bool SilentInstall { get => _silentInstall; set => SetProperty(ref _silentInstall, value); }
    public string SelectedInstallScope { get => _selectedInstallScope; set => SetProperty(ref _selectedInstallScope, value); }
    public bool AnnounceProgress { get => _announceProgress; set => SetProperty(ref _announceProgress, value); }
    public bool AutoCheckUpdates { get => _autoCheckUpdates; set => SetProperty(ref _autoCheckUpdates, value); }
    public bool AutoCheckAppUpdates { get => _autoCheckAppUpdates; set => SetProperty(ref _autoCheckAppUpdates, value); }
    public bool UseSystemLanguageForApps { get => _useSystemLanguageForApps; set => SetProperty(ref _useSystemLanguageForApps, value); }
    public string CatalogInfoText { get => _catalogInfoText; set => SetProperty(ref _catalogInfoText, value); }
    public string TotalDownloadsBadgeText { get => _totalDownloadsBadgeText; set => SetProperty(ref _totalDownloadsBadgeText, value); }
    public string RunModeDisplay => Paths.IsPortable ? Loc["Settings.ModePortable"] : Loc["Settings.ModeInstalled"];
    public string DataDirectoryPath => Paths.DataDirectory;

    // ==================== INITIALIZATION & DATA LOADING ====================

    public async Task InitializeAsync()
    {
        IsLoading = true;
        StatusBarText = Loc["Common.Loading"];

        LoadCatalogData();

        var wgStatus = await WinGet.CheckAvailabilityAsync();
        IsWinGetAvailable = wgStatus.IsAvailable;
        WinGetStatusText = wgStatus.IsAvailable
            ? Loc.Format("Home.WinGetReady", wgStatus.Version)
            : Loc["Home.WinGetMissing"];

        if (SettingsService.Current.AutoCheckUpdatesOnStartup)
        {
            await RefreshInstalledAndUpdatesAsync(announce: false);
        }
        else
        {
            // Still quickly load Registry installed apps locally and match against catalog (instant)
            var reg = await Task.Run(() => RegistryApps.GetInstalledApps());
            var pcMap = await Task.Run(() => CatalogDb.LoadProductCodeMap());
            var catalogIndex = await Task.Run(() => CatalogDb.LoadCatalogVersionIndex());
            var merged = Aggregator.MergeAndDeduplicate(Array.Empty<InstalledApp>(), reg, pcMap);
            var detected = UpdateDetector.DetectAllUpdates(merged, Array.Empty<UpdatableApp>(), catalogIndex.ById, catalogIndex.ByNormName);
            ApplyDetectedStateOnUi(merged, detected, announce: false);
        }

        IsLoading = false;
        StatusBarText = $"{Loc["Common.Ready"]} {TotalCatalogCount:N0} {Loc["Common.ProgramsCountSuffix"]}.";
        Announcer.Announce(Loc.Format("Msg.StartupSummary", Loc["App.Title"], TotalCatalogCount, InstalledCount));

        // Strictly verify post-update startup, clean old downloaded installer artifacts ONLY after confirmation,
        // and display the accessible localized post-update confirmation (or rollback failure) dialog (matching Dare World Radio).
        var postUpdate = AppUpdater.VerifyAndFinalizePostUpdate(UpdatedFromVersion, UpdatedToVersion);
        if (postUpdate.HasPostUpdateEvent)
        {
            if (postUpdate.IsSuccess)
            {
                var primaryMsg = Loc["Update_SuccessDialogMessage"];
                var detailMsg = Loc.Format("Update_Msg_CompletedSuccess", postUpdate.RunningVersion);
                StatusBarText = detailMsg;
                Announcer.Announce(primaryMsg, assertive: true);
                RunOnUi(() => PostUpdateDialogRequested?.Invoke(primaryMsg, detailMsg, false));
            }
            else
            {
                var failMsg = postUpdate.RolledBack && !string.IsNullOrWhiteSpace(postUpdate.TargetVersion) && !string.IsNullOrWhiteSpace(postUpdate.PreviousVersion)
                    ? Loc.Format("Update_Msg_FailedRolledBack", postUpdate.TargetVersion, postUpdate.PreviousVersion)
                    : Loc["Update_Err_InstallFailed"];
                StatusBarText = failMsg;
                Announcer.AnnounceError(failMsg);
                RunOnUi(() => PostUpdateDialogRequested?.Invoke(failMsg, postUpdate.ErrorDetail, true));
            }
        }
        else if (SettingsService.Current.AutoCheckAppUpdatesOnStartup)
        {
            _ = CheckForAppUpdateInBackgroundAsync();
        }
    }

    private async Task CheckForAppUpdateInBackgroundAsync()
    {
        if (_isCheckingAppUpdates || _isUpdateDialogOpen) return;
        _isCheckingAppUpdates = true;
        try
        {
            if (SettingsService.Current.AutoCheckAppUpdatesOnStartup)
            {
                var res = await AppUpdater.CheckForUpdateAsync();
                if (res.Success && res.IsUpdateAvailable && res.LatestRelease is not null)
                {
                    RunOnUi(() => PresentStartupUpdatePrompt(res));
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"Startup app update check skipped: {ex.Message}");
        }
        finally
        {
            _isCheckingAppUpdates = false;
        }
    }

    private void PresentStartupUpdatePrompt(AppUpdateCheckResult result)
    {
        var release = result.LatestRelease;
        if (release is null || _isUpdateDialogOpen) return;

        var msg = Loc.Format("Update_A11y_Available", release.Version);
        StatusBarText = msg;

        if (PromptUpdateAvailableRequested is not null)
        {
            _isUpdateDialogOpen = true;
            bool wantsUpdateNow;
            try
            {
                wantsUpdateNow = PromptUpdateAvailableRequested.Invoke(release);
            }
            finally
            {
                _isUpdateDialogOpen = false;
            }

            if (wantsUpdateNow)
            {
                OpenUpdateDialogInternal(release, autoStartDownload: true);
            }
        }
        else
        {
            Announcer.Announce(msg);
            AppUpdateDiscovered?.Invoke(result);
        }
    }

    public void OpenUpdateDialogInternal(AppUpdateReleaseInfo release, bool autoStartDownload)
    {
        if (_isUpdateDialogOpen) return;
        _isUpdateDialogOpen = true;
        try
        {
            var shouldExit = OpenUpdateDialogWithAutoStartRequested?.Invoke(release, autoStartDownload) ?? false;
            if (shouldExit)
            {
                ExitApplicationRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _isUpdateDialogOpen = false;
        }
    }

    public void UpdateTotalDownloadsDisplay(long totalDownloads)
    {
        TotalDownloadsBadgeText = totalDownloads.ToString("N0");
    }

    public void LoadCatalogData()
    {
        CatalogDb.ReloadMetadata();
        TotalCatalogCount = CatalogDb.TotalCatalogCount;
        CatalogInfoText = Loc.Format("Settings.CatalogInfo", TotalCatalogCount, CatalogDb.LastBuiltUtc);

        var savedCategoryId = _selectedCatalogCategoryId;
        var savedBrowseCategoryId = SelectedCategory?.Id;

        var cats = CatalogDb.GetCategories();
        Categories.Clear();
        foreach (var c in cats)
            Categories.Add(c);

        ResortBrowseCategories(cats.Where(c => c.Id != "all"));

        if (!string.IsNullOrWhiteSpace(savedCategoryId))
        {
            _selectedCatalogCategoryId = savedCategoryId;
            OnPropertyChanged(nameof(SelectedCatalogCategoryId));
        }

        var featured = CatalogDb.GetFeaturedPackages(45);
        FeaturedApps.Clear();
        foreach (var f in featured)
        {
            ApplyInstalledStatusToPackage(f);
            FeaturedApps.Add(f);
        }

        ExecuteCatalogQuery(announce: false);

        if (!string.IsNullOrWhiteSpace(savedBrowseCategoryId))
        {
            var refreshed = BrowseCategories.FirstOrDefault(c => c.Id == savedBrowseCategoryId);
            SelectedCategory = refreshed ?? BrowseCategories.FirstOrDefault();
        }
        else if (BrowseCategories.Count > 0)
        {
            SelectedCategory = BrowseCategories[0];
        }
    }

    private void ResortBrowseCategories(IEnumerable<CategoryInfo>? source = null)
    {
        var items = (source ?? BrowseCategories.ToList()).ToList();
        var currentId = SelectedCategory?.Id;

        IEnumerable<CategoryInfo> ordered = SelectedCategorySortMode switch
        {
            "count_desc" => items.OrderByDescending(c => c.Count).ThenBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase),
            "name_asc" => items.OrderBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase),
            _ => items.OrderBy(c =>
            {
                var idx = -1;
                for (int i = 0; i < CategoryClassifier.OrderedCategoryIds.Count; i++)
                {
                    if (CategoryClassifier.OrderedCategoryIds[i].Equals(c.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
                return idx < 0 ? int.MaxValue : idx;
            })
        };

        var orderedList = ordered.ToList();
        BrowseCategories.Clear();
        foreach (var c in orderedList)
            BrowseCategories.Add(c);

        if (!string.IsNullOrWhiteSpace(currentId))
        {
            var match = BrowseCategories.FirstOrDefault(c => c.Id == currentId);
            if (match != null && !ReferenceEquals(match, SelectedCategory))
                SelectedCategory = match;
        }
    }

    public void ExecuteCatalogQuery(bool announce)
    {
        var statusFilter = SelectedCatalogStatusFilter ?? "all";
        var queryLimit = statusFilter == "all" ? _catalogCurrentLimit : Math.Max(TotalCatalogCount, 20000);

        var result = CatalogDb.QueryPackages(
            CatalogSearchText,
            SelectedCatalogCategoryId,
            SelectedSortMode,
            queryLimit,
            0);

        var filtered = new List<AppPackage>(Math.Min(result.Items.Count, _catalogCurrentLimit));
        int totalMatches;

        if (statusFilter == "all")
        {
            foreach (var item in result.Items)
            {
                ApplyInstalledStatusToPackage(item);
                filtered.Add(item);
            }
            totalMatches = result.TotalMatches;
        }
        else
        {
            var allStatusMatched = new List<AppPackage>();
            foreach (var item in result.Items)
            {
                ApplyInstalledStatusToPackage(item);
                if (statusFilter == "installed" && item.IsInstalled)
                    allStatusMatched.Add(item);
                else if (statusFilter == "updates" && item.HasUpdate)
                    allStatusMatched.Add(item);
            }
            totalMatches = allStatusMatched.Count;
            filtered.AddRange(allStatusMatched.Take(_catalogCurrentLimit));
        }

        _catalogTotalMatches = totalMatches;
        CatalogApps.Clear();
        foreach (var item in filtered)
            CatalogApps.Add(item);

        CanLoadMoreCatalog = CatalogApps.Count < _catalogTotalMatches;
        CatalogShowingText = Loc.Format("Catalog.ShowingCount", CatalogApps.Count, _catalogTotalMatches, result.TotalCatalogCount);

        if (announce)
        {
            var msg = Loc.Format("Msg.SearchResultAnnounce", _catalogTotalMatches);
            StatusBarText = msg;
            Announcer.Announce(msg);
        }
    }

    public void LoadMoreCatalogResults()
    {
        _catalogCurrentLimit += 300;
        ExecuteCatalogQuery(announce: true);
    }

    public async Task LiveWinGetSearchAsync()
    {
        if (string.IsNullOrWhiteSpace(CatalogSearchText))
        {
            StatusBarText = Loc["Catalog.LiveSearchEmpty"];
            Announcer.Announce(StatusBarText, true);
            return;
        }

        if (!IsWinGetAvailable)
        {
            StatusBarText = Loc["Catalog.LiveSearchNoWinGet"];
            Announcer.Announce(StatusBarText, true);
            return;
        }

        IsLoading = true;
        StatusBarText = Loc.Format("Catalog.LiveSearchRunning", CatalogSearchText);
        Announcer.Announce(StatusBarText);

        try
        {
            var live = await WinGet.LiveSearchAsync(CatalogSearchText);
            CatalogApps.Clear();
            foreach (var p in live)
            {
                ApplyInstalledStatusToPackage(p);
                CatalogApps.Add(p);
            }
            _catalogTotalMatches = live.Count;
            CanLoadMoreCatalog = false;
            CatalogShowingText = Loc.Format("Catalog.LiveSearchResult", live.Count, CatalogSearchText);
            StatusBarText = CatalogShowingText;
            Announcer.Announce(CatalogShowingText);
        }
        catch (Exception ex)
        {
            Logger.Error("Greška u WinGet pretrazi uživo.", ex);
            StatusBarText = Loc.Format("Catalog.LiveSearchError", ex.Message);
            Announcer.Announce(StatusBarText, true);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void LoadSelectedCategoryApps(bool announce)
    {
        if (SelectedCategory == null) return;

        var limit = CategoryInstalledOnly ? Math.Max(SelectedCategory.Count, 5000) : 500;
        var res = CatalogDb.QueryPackages(
            CategoryFilterText,
            SelectedCategory.Id,
            SelectedCategoryAppsSortMode,
            limit,
            0);

        CategoryApps.Clear();
        int matchCount = 0;
        foreach (var item in res.Items)
        {
            ApplyInstalledStatusToPackage(item);
            if (CategoryInstalledOnly && !item.IsInstalled)
                continue;
            matchCount++;
            if (CategoryApps.Count < 500)
                CategoryApps.Add(item);
        }

        var displayCount = CategoryInstalledOnly ? matchCount : res.TotalMatches;
        CategoryAppsHeader = Loc.Format("Categories.AppsInCategory", SelectedCategory.DisplayName, displayCount);
        if (announce)
            Announcer.Announce(CategoryAppsHeader);
    }

    public async Task RefreshInstalledAndUpdatesAsync(bool announce = true)
    {
        if (!await _refreshLock.WaitAsync(0))
        {
            // Never silently drop a post-install/post-upgrade refresh while another scan is running!
            Interlocked.Exchange(ref _pendingRefreshAfterCurrent, 1);
            var busyMsg = Loc["Updates.AlreadyRefreshing"];
            StatusBarText = busyMsg;
            if (announce) Announcer.Announce(busyMsg, assertive: true);
            return;
        }

        try
        {
            bool runAgain;
            do
            {
                Interlocked.Exchange(ref _pendingRefreshAfterCurrent, 0);
                IsLoading = true;
                StatusBarText = Loc["Updates.RefreshingAnnounce"];
                if (announce) Announcer.Announce(StatusBarText);

                try
                {
                    var wgStatus = await WinGet.CheckAvailabilityAsync();
                    IsWinGetAvailable = wgStatus.IsAvailable;
                    WinGetStatusText = wgStatus.IsAvailable
                        ? Loc.Format("Home.WinGetReady", wgStatus.Version)
                        : Loc["Home.WinGetMissing"];

                    // Fresh re-scan of Windows Registry, official catalog index, and live WinGet without restarting
                    var regTask = Task.Run(() => RegistryApps.GetInstalledApps());
                    var pcMapTask = Task.Run(() => CatalogDb.LoadProductCodeMap());
                    var catalogIndexTask = Task.Run(() => CatalogDb.LoadCatalogVersionIndex());
                    var wgListTask = IsWinGetAvailable ? WinGet.ListInstalledAsync() : Task.FromResult(new List<InstalledApp>());
                    var wgUpgradesTask = IsWinGetAvailable ? WinGet.ListUpgradesAsync() : Task.FromResult(new List<UpdatableApp>());

                    await Task.WhenAll(regTask, pcMapTask, catalogIndexTask, wgListTask, wgUpgradesTask);

                    var merged = Aggregator.MergeAndDeduplicate(wgListTask.Result, regTask.Result, pcMapTask.Result);
                    var (catalogById, catalogByNormName) = catalogIndexTask.Result;
                    var upgrades = UpdateDetector.DetectAllUpdates(merged, wgUpgradesTask.Result, catalogById, catalogByNormName);

                    ApplyDetectedStateOnUi(merged, upgrades, announce);
                }
                catch (Exception ex)
                {
                    Logger.Error("Greška pri osvežavanju instaliranih programa.", ex);
                    StatusBarText = Loc.Format("Msg.ErrorPrefix", ex.Message);
                    if (announce) Announcer.Announce(StatusBarText, true);
                }

                runAgain = Interlocked.Exchange(ref _pendingRefreshAfterCurrent, 0) != 0;
                announce = false;
            }
            while (runAgain);
        }
        finally
        {
            IsLoading = false;
            _refreshLock.Release();
        }
    }

    private void ApplyDetectedStateOnUi(List<InstalledApp> merged, List<UpdatableApp> upgrades, bool announce)
    {
        RunOnUi(() =>
        {
            UpdateInstalledCollections(merged);

            var previousSelectedId = SelectedUpdatableApp?.Id;
            UpdatableApps.Clear();
            _updatableIds.Clear();
            foreach (var u in upgrades)
            {
                UpdatableApps.Add(u);
                if (!string.IsNullOrWhiteSpace(u.Id))
                    _updatableIds.Add(u.Id);
            }
            UpdatesCount = UpdatableApps.Count;

            if (!string.IsNullOrWhiteSpace(previousSelectedId))
                SelectedUpdatableApp = UpdatableApps.FirstOrDefault(u => u.Id.Equals(previousSelectedId, StringComparison.OrdinalIgnoreCase));
            if (SelectedUpdatableApp == null && UpdatableApps.Count > 0)
                SelectedUpdatableApp = UpdatableApps[0];

            var refreshedAt = DateTime.Now.ToString("HH:mm:ss");
            UpdatesSummaryText = UpdatesCount > 0
                ? Loc.Format("Updates.SummaryFound", UpdatesCount, InstalledCount, refreshedAt)
                : Loc.Format("Updates.SummaryUpToDate", InstalledCount, refreshedAt);

            RefreshPackageStatusBadges();
            StatusBarText = UpdatesSummaryText;
            if (announce) Announcer.Announce(StatusBarText);
        });
    }

    private void UpdateInstalledCollections(List<InstalledApp> merged)
    {
        _allInstalledApps = merged;
        InstalledCount = merged.Count;

        _installedByWingetId = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        _installedByNormName = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);

        foreach (var app in merged)
        {
            if (!string.IsNullOrWhiteSpace(app.WingetId) && !_installedByWingetId.ContainsKey(app.WingetId))
                _installedByWingetId[app.WingetId] = app;
            var norm = InstalledAppsAggregator.NormalizeName(app.Name);
            if (!string.IsNullOrWhiteSpace(norm) && !_installedByNormName.ContainsKey(norm))
                _installedByNormName[norm] = app;
        }

        ApplyInstalledFilter();
    }

    private void ApplyInstalledFilter()
    {
        var filter = (InstalledFilterText ?? string.Empty).Trim();
        InstalledApps.Clear();
        foreach (var app in _allInstalledApps)
        {
            if (string.IsNullOrWhiteSpace(filter)
                || app.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || app.Publisher.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || app.WingetId.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || app.Version.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                InstalledApps.Add(app);
            }
        }

        InstalledCountDisplay = string.IsNullOrWhiteSpace(filter)
            ? Loc.Format("Installed.Count", _allInstalledApps.Count)
            : Loc.Format("Installed.ShowingFiltered", InstalledApps.Count, _allInstalledApps.Count);
    }

    private void RefreshPackageStatusBadges()
    {
        foreach (var p in FeaturedApps) ApplyInstalledStatusToPackage(p);
        foreach (var p in CatalogApps) ApplyInstalledStatusToPackage(p);
        foreach (var p in CategoryApps) ApplyInstalledStatusToPackage(p);
    }

    private void ApplyInstalledStatusToPackage(AppPackage pkg)
    {
        InstalledApp? match = null;
        if (!string.IsNullOrWhiteSpace(pkg.Id))
            _installedByWingetId.TryGetValue(pkg.Id, out match);

        if (match == null)
        {
            var norm = InstalledAppsAggregator.NormalizeName(pkg.Name);
            if (!string.IsNullOrWhiteSpace(norm))
                _installedByNormName.TryGetValue(norm, out match);
        }

        if (match != null)
        {
            pkg.IsInstalled = true;
            pkg.InstalledVersion = match.Version;
            pkg.HasUpdate = _updatableIds.Contains(pkg.Id) || match.HasUpdate;
        }
        else
        {
            pkg.IsInstalled = false;
            pkg.InstalledVersion = string.Empty;
            pkg.HasUpdate = false;
        }
    }

    // ==================== USER ACTIONS ====================

    public void RunQuickSearchFromHome()
    {
        CatalogSearchText = HomeQuickSearchText;
        SelectedCatalogCategoryId = "all";
        ActivePage = AppPage.Catalog;
        ExecuteCatalogQuery(announce: true);
    }

    public void EnqueueInstall(AppPackage pkg, bool interactive = false, string? versionOverride = null)
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Install,
            TargetId = pkg.Id,
            TargetName = pkg.Name,
            TargetVersion = versionOverride,
            UseInteractiveInstaller = interactive
        });
    }

    public void EnqueueUpgrade(UpdatableApp app)
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Upgrade,
            TargetId = app.Id,
            TargetName = app.Name,
            IsTrackedByWinGet = app.IsTrackedByWinGet
        });
    }

    public void EnqueueUpgrade(string id, string name, bool isTrackedByWinGet = true)
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Upgrade,
            TargetId = id,
            TargetName = name,
            IsTrackedByWinGet = isTrackedByWinGet
        });
    }

    public void EnqueueUpgradeAll()
    {
        foreach (var u in UpdatableApps.ToList())
        {
            Queue.Enqueue(new TaskQueueItem
            {
                Kind = OperationKind.Upgrade,
                TargetId = u.Id,
                TargetName = u.Name,
                IsTrackedByWinGet = u.IsTrackedByWinGet
            });
        }
    }

    public void EnqueueUninstall(InstalledApp app)
    {
        var fallbackCmd = !string.IsNullOrWhiteSpace(app.QuietUninstallString) && SettingsService.Current.SilentInstall
            ? app.QuietUninstallString
            : (!string.IsNullOrWhiteSpace(app.UninstallString) ? app.UninstallString : app.QuietUninstallString);

        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Uninstall,
            TargetId = app.WingetId,
            TargetName = app.Name,
            FallbackUninstallCommand = fallbackCmd
        });
    }

    public void EnqueueUninstallByPackage(AppPackage pkg)
    {
        if (_installedByWingetId.TryGetValue(pkg.Id, out var inst))
        {
            EnqueueUninstall(inst);
            return;
        }
        var norm = InstalledAppsAggregator.NormalizeName(pkg.Name);
        if (_installedByNormName.TryGetValue(norm, out var instByName))
        {
            EnqueueUninstall(instByName);
            return;
        }

        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Uninstall,
            TargetId = pkg.Id,
            TargetName = pkg.Name
        });
    }

    public void EnqueueCatalogRefresh()
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.CatalogRefresh,
            TargetId = "winget-source2",
            TargetName = Loc["Catalog.WinGetCatalogTarget"]
        });
    }

    public void EnqueueWinGetInstall()
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.WinGetInstall,
            TargetId = "Microsoft.DesktopAppInstaller",
            TargetName = "Microsoft WinGet (App Installer)"
        });
    }

    public string ExportInstalledAppsToJson(string filePath)
    {
        var export = new
        {
            ExportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Application = $"Dare Software Center {AppUpdateService.AppVersion}",
            TotalCount = _allInstalledApps.Count,
            Packages = _allInstalledApps.Select(a => new
            {
                a.Name,
                a.Version,
                a.Publisher,
                a.WingetId,
                Source = a.DetectionSourceLabel
            })
        };

        var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json);
        Logger.Info($"Izvezena lista instaliranih programa ({_allInstalledApps.Count}) u {filePath}");
        return filePath;
    }

    public void DetectAndSelectSystemLanguage()
    {
        var detected = LocalizationService.DetectSystemLanguageCode();
        SelectedLanguageCode = detected;
        var displayName = Loc.GetLanguageDisplayName(detected);
        var msg = Loc.Format("Settings.LanguageDetected", displayName);
        StatusBarText = msg;
        Announcer.Announce(msg);
    }

    public void SaveSettings()
    {
        var s = SettingsService.Current;
        var normalizedLang = LocalizationService.NormalizeLanguageCode(SelectedLanguageCode);
        SelectedLanguageCode = normalizedLang;
        var langChanged = !string.Equals(s.Language, normalizedLang, StringComparison.OrdinalIgnoreCase)
                          || !string.Equals(Loc.CurrentLanguage, normalizedLang, StringComparison.OrdinalIgnoreCase);

        s.Language = normalizedLang;
        s.FontScale = SelectedFontScale;
        s.SilentInstall = SilentInstall;
        s.InstallScope = SelectedInstallScope;
        s.AnnounceProgressUpdates = AnnounceProgress;
        s.AutoCheckUpdatesOnStartup = AutoCheckUpdates;
        s.AutoCheckAppUpdatesOnStartup = AutoCheckAppUpdates;
        s.UseSystemLanguageForInstalledApps = UseSystemLanguageForApps;
        ApplyVersion43SettingsToModel(s);

        SettingsService.Save();
        Announcer.Enabled = AnnounceProgress;
        FontScaleChanged?.Invoke(SelectedFontScale);

        if (langChanged)
        {
            Loc.LoadLanguage(normalizedLang);
            LoadCatalogData();

            foreach (var p in FeaturedApps) p.RefreshLocalizedProperties();
            foreach (var p in CatalogApps) p.RefreshLocalizedProperties();
            foreach (var p in CategoryApps) p.RefreshLocalizedProperties();
            foreach (var a in _allInstalledApps) a.RefreshLocalizedProperties();
            foreach (var u in UpdatableApps) u.RefreshLocalizedProperties();
            foreach (var t in Tasks) t.RefreshLocalizedProperties();

            ApplyInstalledFilter();
            OnPropertyChanged(nameof(RunModeDisplay));
            OnPropertyChanged(nameof(HomeCatalogCardAccessibleName));
            OnPropertyChanged(nameof(HomeInstalledCardAccessibleName));
            OnPropertyChanged(nameof(HomeUpdatesCardAccessibleName));
            WinGetStatusText = IsWinGetAvailable
                ? Loc.Format("Home.WinGetReady", WinGet.CurrentStatus.Version)
                : Loc["Home.WinGetMissing"];
            var nowStr = DateTime.Now.ToString("HH:mm:ss");
            UpdatesSummaryText = UpdatesCount > 0
                ? Loc.Format("Updates.SummaryFound", UpdatesCount, InstalledCount, nowStr)
                : Loc.Format("Updates.SummaryUpToDate", InstalledCount, nowStr);

            LanguageApplied?.Invoke();
            RefreshVersion43Localization();
        }

        StatusBarText = langChanged
            ? Loc.Format("Settings.LanguageSaved", Loc.GetLanguageDisplayName(normalizedLang))
            : Loc["Settings.SavedMessage"];
        Announcer.Announce(StatusBarText);
        Logger.Info($"Podešavanja sačuvana (jezik: {normalizedLang}).");
    }

    public void OpenLogsFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Paths.LogsDirectory}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("Nije moguće otvoriti fasciklu dnevnika.", ex);
        }
    }

    public string GetPageDisplayName(AppPage page) => page switch
    {
        AppPage.Home => Loc["Nav.HomeShort"],
        AppPage.Catalog => Loc["Nav.CatalogShort"],
        AppPage.Categories => Loc["Nav.CategoriesShort"],
        AppPage.Installed => Loc["Nav.InstalledShort"],
        AppPage.Updates => Loc["Nav.UpdatesShort"],
        AppPage.Tasks => Loc["Nav.TasksShort"],
        AppPage.Settings => Loc["Nav.SettingsShort"],
        _ => string.Empty
    };

    private void LoadSettingsIntoProperties()
    {
        var s = SettingsService.Current;
        _selectedLanguageCode = s.Language;
        _selectedFontScale = s.FontScale;
        _silentInstall = s.SilentInstall;
        _selectedInstallScope = s.InstallScope;
        _announceProgress = s.AnnounceProgressUpdates;
        _autoCheckUpdates = s.AutoCheckUpdatesOnStartup;
        _autoCheckAppUpdates = s.AutoCheckAppUpdatesOnStartup;
        _useSystemLanguageForApps = s.UseSystemLanguageForInstalledApps;
        LoadVersion43SettingsFromModel(s);
    }

    private static void RunOnUi(Action action)
    {
        var disp = Application.Current?.Dispatcher;
        if (disp == null || disp.CheckAccess())
            action();
        else
            disp.Invoke(action);
    }
}

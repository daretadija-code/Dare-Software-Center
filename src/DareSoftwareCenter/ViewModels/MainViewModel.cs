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

public sealed class MainViewModel : ViewModelBase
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
    public GitHubDownloadStatsService DownloadStats { get; }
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
    private int _catalogTotalMatches;
    private int _catalogCurrentLimit = 300;
    private string _catalogShowingText = string.Empty;
    private bool _canLoadMoreCatalog;
    private AppPackage? _selectedCatalogApp;

    // Categories
    private CategoryInfo? _selectedCategory;
    private string _categoryFilterText = string.Empty;
    private string _categoryAppsHeader = string.Empty;
    private AppPackage? _selectedCategoryApp;

    // Installed
    private string _installedFilterText = string.Empty;
    private InstalledApp? _selectedInstalledApp;
    private List<InstalledApp> _allInstalledApps = new();

    // Updates
    private UpdatableApp? _selectedUpdatableApp;
    private string _updatesSummaryText = string.Empty;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    // Tasks / Log
    private string _logOutputText = string.Empty;

    // Settings
    private string _selectedLanguageCode = "sr-Latn";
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
        Announcer = new ScreenReaderAnnouncer { Enabled = SettingsService.Current.AnnounceProgressUpdates };

        LoadSettingsIntoProperties();
        Loc.LoadLanguage(SettingsService.Current.Language);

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
                StatusBarText = $"Katalog osvežen ({TotalCatalogCount:N0} programa).";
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
        Announcer.Announce($"{Loc["App.Title"]}. {TotalCatalogCount:N0} {Loc["Common.ProgramsCountSuffix"]} u katalogu. {InstalledCount} instalirano.");

        _ = CheckForAppUpdateInBackgroundAsync();
    }

    private async Task CheckForAppUpdateInBackgroundAsync()
    {
        try
        {
            if (SettingsService.Current.AutoCheckAppUpdatesOnStartup)
            {
                var res = await AppUpdater.CheckForUpdateAsync();
                if (res.Success && res.IsUpdateAvailable && res.LatestRelease is not null)
                {
                    RunOnUi(() =>
                    {
                        var msg = Loc.Format("AppUpdate.Available", res.LatestRelease.Version, res.CurrentVersion);
                        StatusBarText = msg;
                        Announcer.Announce(msg);
                        AppUpdateDiscovered?.Invoke(res);
                    });
                }
            }
        }
        catch
        {
            // Startup self-update check is always best-effort and never blocks app usage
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

        var cats = CatalogDb.GetCategories();
        Categories.Clear();
        BrowseCategories.Clear();
        foreach (var c in cats)
        {
            Categories.Add(c);
            if (c.Id != "all")
                BrowseCategories.Add(c);
        }

        var featured = CatalogDb.GetFeaturedPackages(45);
        FeaturedApps.Clear();
        foreach (var f in featured)
        {
            ApplyInstalledStatusToPackage(f);
            FeaturedApps.Add(f);
        }

        ExecuteCatalogQuery(announce: false);

        if (SelectedCategory == null && BrowseCategories.Count > 0)
            SelectedCategory = BrowseCategories[0];
        else if (SelectedCategory != null)
        {
            var refreshed = BrowseCategories.FirstOrDefault(c => c.Id == SelectedCategory.Id);
            if (refreshed != null)
                SelectedCategory = refreshed;
        }
    }

    public void ExecuteCatalogQuery(bool announce)
    {
        var result = CatalogDb.QueryPackages(
            CatalogSearchText,
            SelectedCatalogCategoryId,
            SelectedSortMode,
            _catalogCurrentLimit,
            0);

        _catalogTotalMatches = result.TotalMatches;
        CatalogApps.Clear();
        foreach (var item in result.Items)
        {
            ApplyInstalledStatusToPackage(item);
            CatalogApps.Add(item);
        }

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
            StatusBarText = "Unesite pojam za pretragu pre pokretanja WinGet pretrage uživo.";
            Announcer.Announce(StatusBarText, true);
            return;
        }

        if (!IsWinGetAvailable)
        {
            StatusBarText = "WinGet nije instaliran. Koristi se lokalni katalog od preko 17.000 programa.";
            Announcer.Announce(StatusBarText, true);
            return;
        }

        IsLoading = true;
        StatusBarText = $"Pretraga uživo preko WinGet-a za '{CatalogSearchText}'...";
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
            CatalogShowingText = $"WinGet uživo: pronađeno {live.Count:N0} programa za '{CatalogSearchText}'.";
            StatusBarText = CatalogShowingText;
            Announcer.Announce(CatalogShowingText);
        }
        catch (Exception ex)
        {
            Logger.Error("Greška u WinGet pretrazi uživo.", ex);
            StatusBarText = $"Greška u pretrazi uživo: {ex.Message}";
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

        var res = CatalogDb.QueryPackages(
            CategoryFilterText,
            SelectedCategory.Id,
            "relevance",
            500,
            0);

        CategoryApps.Clear();
        foreach (var item in res.Items)
        {
            ApplyInstalledStatusToPackage(item);
            CategoryApps.Add(item);
        }

        CategoryAppsHeader = Loc.Format("Categories.AppsInCategory", SelectedCategory.DisplayName, res.TotalMatches);
        if (announce)
            Announcer.Announce(CategoryAppsHeader);
    }

    public async Task RefreshInstalledAndUpdatesAsync(bool announce = true)
    {
        if (!await _refreshLock.WaitAsync(0))
        {
            var busyMsg = Loc["Updates.AlreadyRefreshing"];
            StatusBarText = busyMsg;
            if (announce) Announcer.Announce(busyMsg, assertive: true);
            return;
        }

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
            StatusBarText = $"Greška: {ex.Message}";
            if (announce) Announcer.Announce(StatusBarText, true);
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

    public void EnqueueInstall(AppPackage pkg, bool interactive = false)
    {
        Queue.Enqueue(new TaskQueueItem
        {
            Kind = OperationKind.Install,
            TargetId = pkg.Id,
            TargetName = pkg.Name,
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
            TargetName = "Microsoft WinGet Katalog"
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

    public void SaveSettings()
    {
        var s = SettingsService.Current;
        var langChanged = !string.Equals(s.Language, SelectedLanguageCode, StringComparison.OrdinalIgnoreCase);

        s.Language = SelectedLanguageCode;
        s.FontScale = SelectedFontScale;
        s.SilentInstall = SilentInstall;
        s.InstallScope = SelectedInstallScope;
        s.AnnounceProgressUpdates = AnnounceProgress;
        s.AutoCheckUpdatesOnStartup = AutoCheckUpdates;
        s.AutoCheckAppUpdatesOnStartup = AutoCheckAppUpdates;
        s.UseSystemLanguageForInstalledApps = UseSystemLanguageForApps;

        SettingsService.Save();
        Announcer.Enabled = AnnounceProgress;
        FontScaleChanged?.Invoke(SelectedFontScale);

        if (langChanged)
        {
            Loc.LoadLanguage(SelectedLanguageCode);
            LoadCatalogData();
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
        }

        StatusBarText = Loc["Settings.SavedMessage"];
        Announcer.Announce(StatusBarText);
        Logger.Info("Podešavanja sačuvana.");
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

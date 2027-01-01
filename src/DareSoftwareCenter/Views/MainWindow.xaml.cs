using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.ViewModels;
using Microsoft.Win32;

namespace DareSoftwareCenter.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _searchDebounceTimer;

    public MainWindow(string? updatedFromVersion = null, string? updatedToVersion = null)
    {
        InitializeComponent();
        _vm = new MainViewModel
        {
            UpdatedFromVersion = updatedFromVersion,
            UpdatedToVersion = updatedToVersion
        };
        DataContext = _vm;

        _vm.Announcer.Attach(PoliteLiveRegion, AssertiveLiveRegion);
        _vm.PageNavigated += OnPageNavigated;
        _vm.FontScaleChanged += ApplyFontScale;
        _vm.PropertyChanged += ViewModel_PropertyChanged;
        _vm.AppUpdateDiscovered += OnAppUpdateDiscovered;
        _vm.PromptUpdateAvailableRequested += ShowUpdatePromptDialog;
        _vm.OpenUpdateDialogWithAutoStartRequested += OpenUpdateWindowWithAutoStart;
        _vm.PostUpdateDialogRequested += ShowPostUpdateResultDialog;
        _vm.ExitApplicationRequested += (_, _) => Application.Current.Shutdown();
        _vm.LanguageApplied += OnLanguageApplied;

        SettingsTabsControl.AttachViewModel(_vm);
        SettingsTabsControl.OpenAppUpdateDialogRequested += (_, _) => OpenAppUpdateDialogBtn_Click(this, new RoutedEventArgs());
        SettingsTabsControl.OpenWinGetDialogRequested += (_, _) => OpenWinGetDialogBtn_Click(this, new RoutedEventArgs());
        SettingsTabsControl.RefreshCatalogRequested += (_, _) => RefreshCatalogBtn_Click(this, new RoutedEventArgs());
        SettingsTabsControl.ExportInstalledJsonRequested += (_, _) => ExportInstalledBtn_Click(this, new RoutedEventArgs());

        _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _searchDebounceTimer.Tick += (_, _) =>
        {
            _searchDebounceTimer.Stop();
            _vm.ExecuteCatalogQuery(announce: false);
        };

        ApplyFontScale(_vm.SelectedFontScale);
        UpdateNavButtonHighlights(_vm.ActivePage);
        LoadingBar.Visibility = Visibility.Collapsed;

        Loaded += async (_, _) =>
        {
            await _vm.InitializeAsync();
            HomeSearchBox.Focus();
        };
    }

    private void OnLanguageApplied()
    {
        UpdateNavButtonHighlights(_vm.ActivePage);
        RefreshComboBoxDisplays();
    }

    private void RefreshComboBoxDisplays()
    {
        // Force WPF ComboBox selection box to refresh displayed ComboBoxItem localized Content
        void RefreshCombo(ComboBox cb)
        {
            var idx = cb.SelectedIndex;
            if (idx >= 0)
            {
                cb.SelectedIndex = -1;
                cb.SelectedIndex = idx;
            }
        }

        SettingsTabsControl.RefreshComboDisplays();
        RefreshCombo(CatalogSortCombo);
        RefreshCombo(CatalogStatusCombo);
        RefreshCombo(CategorySortCombo);
        RefreshCombo(CategoryAppsSortCombo);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsLoading))
        {
            Dispatcher.Invoke(() =>
                LoadingBar.Visibility = _vm.IsLoading ? Visibility.Visible : Visibility.Collapsed);
        }
    }

    private void ApplyFontScale(double scale)
    {
        FontSize = Math.Clamp(14.0 * scale, 12.0, 22.0);
    }

    private void OnPageNavigated(AppPage page)
    {
        UpdateNavButtonHighlights(page);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            switch (page)
            {
                case AppPage.Home:
                    HomeSearchBox.Focus();
                    break;
                case AppPage.Catalog:
                    CatalogSearchBox.Focus();
                    break;
                case AppPage.Categories:
                    if (CategoriesListView.Items.Count > 0 && CategoriesListView.SelectedIndex < 0)
                        CategoriesListView.SelectedIndex = 0;
                    CategoriesListView.Focus();
                    break;
                case AppPage.Installed:
                    InstalledFilterBox.Focus();
                    break;
                case AppPage.Updates:
                    if (UpdatesListView.Items.Count > 0 && UpdatesListView.SelectedIndex < 0)
                        UpdatesListView.SelectedIndex = 0;
                    if (UpdatesListView.Items.Count > 0)
                        UpdatesListView.Focus();
                    else
                        RefreshUpdatesListBtn.Focus();
                    break;
                case AppPage.Tasks:
                    if (TasksListView.Items.Count > 0 && TasksListView.SelectedIndex < 0)
                        TasksListView.SelectedIndex = 0;
                    TasksListView.Focus();
                    break;
                case AppPage.Settings:
                    SettingsTabsControl.FocusActiveTabHeader();
                    break;
            }
        }));
    }

    private void UpdateNavButtonHighlights(AppPage page)
    {
        var activeStatus = _vm.Loc["Nav.ActivePageStatus"];
        void SetState(Button btn, bool active)
        {
            btn.Tag = active ? "Active" : null;
            AutomationProperties.SetItemStatus(btn, active ? activeStatus : string.Empty);
        }

        SetState(NavHomeBtn, page == AppPage.Home);
        SetState(NavCatalogBtn, page == AppPage.Catalog);
        SetState(NavCategoriesBtn, page == AppPage.Categories);
        SetState(NavInstalledBtn, page == AppPage.Installed);
        SetState(NavUpdatesBtn, page == AppPage.Updates);
        SetState(NavTasksBtn, page == AppPage.Tasks);
        SetState(NavSettingsBtn, page == AppPage.Settings);
    }

    // ==================== GLOBAL KEYBOARD ACCESSIBILITY ====================

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;

        // Alt+1 .. Alt+7 main page navigation
        if (mods == ModifierKeys.Alt)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            switch (key)
            {
                case Key.D1: case Key.NumPad1: _vm.ActivePage = AppPage.Home; e.Handled = true; return;
                case Key.D2: case Key.NumPad2: _vm.ActivePage = AppPage.Catalog; e.Handled = true; return;
                case Key.D3: case Key.NumPad3: _vm.ActivePage = AppPage.Categories; e.Handled = true; return;
                case Key.D4: case Key.NumPad4: _vm.ActivePage = AppPage.Installed; e.Handled = true; return;
                case Key.D5: case Key.NumPad5: _vm.ActivePage = AppPage.Updates; e.Handled = true; return;
                case Key.D6: case Key.NumPad6: _vm.ActivePage = AppPage.Tasks; e.Handled = true; return;
                case Key.D7: case Key.NumPad7: _vm.ActivePage = AppPage.Settings; e.Handled = true; return;
            }
        }

        if (mods == ModifierKeys.Control && e.Key == Key.F)
        {
            FocusActiveSearchBox();
            e.Handled = true;
            return;
        }

        if (mods == ModifierKeys.Control && e.Key == Key.S && _vm.ActivePage == AppPage.Settings)
        {
            _vm.SaveSettings();
            e.Handled = true;
            return;
        }

        if (mods == ModifierKeys.Control && e.Key == Key.C && Keyboard.FocusedElement is not TextBox)
        {
            if (TryCopyActiveSelectionId())
            {
                e.Handled = true;
                return;
            }
        }

        if ((mods == ModifierKeys.None && e.Key == Key.F5) || (mods == ModifierKeys.Control && e.Key == Key.R))
        {
            e.Handled = true;
            _ = RefreshActivePageAsync();
            return;
        }

        if (mods == ModifierKeys.None && e.Key == Key.F1)
        {
            e.Handled = true;
            ShowShortcutsHelp();
            return;
        }

        if (mods == ModifierKeys.Control && e.Key == Key.I)
        {
            var pkg = GetCurrentSelectedPackage();
            if (pkg != null)
            {
                e.Handled = true;
                ConfirmAndInstall(pkg, interactive: false);
            }
            return;
        }

        if (mods == ModifierKeys.Control && e.Key == Key.U)
        {
            if (_vm.ActivePage == AppPage.Updates && _vm.SelectedUpdatableApp != null)
            {
                e.Handled = true;
                ConfirmAndUpdateSelected();
            }
            return;
        }

        if (mods == ModifierKeys.None && e.Key == Key.Escape)
        {
            if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly && !string.IsNullOrEmpty(tb.Text))
            {
                tb.Clear();
                e.Handled = true;
            }
        }
    }

    private bool TryCopyActiveSelectionId()
    {
        if (_vm.ActivePage is AppPage.Home or AppPage.Catalog or AppPage.Categories)
        {
            var pkg = GetCurrentSelectedPackage();
            if (pkg != null && !string.IsNullOrWhiteSpace(pkg.Id))
            {
                CopyIdAndAnnounce(pkg.Id);
                return true;
            }
        }
        else if (_vm.ActivePage == AppPage.Installed && _vm.SelectedInstalledApp != null)
        {
            CopyIdAndAnnounce(_vm.SelectedInstalledApp.DisplayId);
            return true;
        }
        else if (_vm.ActivePage == AppPage.Updates && _vm.SelectedUpdatableApp != null)
        {
            CopyIdAndAnnounce(_vm.SelectedUpdatableApp.Id);
            return true;
        }
        return false;
    }

    private void CopyIdAndAnnounce(string id)
    {
        Clipboard.SetText(id);
        var msg = _vm.Loc.Format("Msg.CopiedId", id);
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg);
    }

    private void FocusActiveSearchBox()
    {
        switch (_vm.ActivePage)
        {
            case AppPage.Home:
                HomeSearchBox.Focus();
                HomeSearchBox.SelectAll();
                break;
            case AppPage.Catalog:
                CatalogSearchBox.Focus();
                CatalogSearchBox.SelectAll();
                break;
            case AppPage.Categories:
                CategoryFilterBox.Focus();
                CategoryFilterBox.SelectAll();
                break;
            case AppPage.Installed:
                InstalledFilterBox.Focus();
                InstalledFilterBox.SelectAll();
                break;
            default:
                _vm.ActivePage = AppPage.Catalog;
                break;
        }
    }

    private async Task RefreshActivePageAsync()
    {
        if (_vm.ActivePage is AppPage.Installed or AppPage.Updates)
            await _vm.RefreshInstalledAndUpdatesAsync(announce: true);
        else if (_vm.ActivePage == AppPage.Catalog)
            _vm.ExecuteCatalogQuery(announce: true);
        else if (_vm.ActivePage == AppPage.Categories)
            _vm.LoadSelectedCategoryApps(announce: true);
        else
            await _vm.RefreshInstalledAndUpdatesAsync(announce: true);
    }

    // ==================== NAVIGATION CLICKS ====================

    private void NavHomeBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Home;
    private void NavCatalogBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Catalog;
    private void NavCategoriesBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Categories;
    private void NavInstalledBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Installed;
    private void NavUpdatesBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Updates;
    private void NavTasksBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Tasks;
    private void NavSettingsBtn_Click(object sender, RoutedEventArgs e) => _vm.ActivePage = AppPage.Settings;
    private void HelpBtn_Click(object sender, RoutedEventArgs e) => ShowShortcutsHelp();

    // ==================== HOME ACTIONS ====================

    private void HomeSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _vm.RunQuickSearchFromHome();
        }
    }

    private void HomeSearchBtn_Click(object sender, RoutedEventArgs e) => _vm.RunQuickSearchFromHome();

    private async void HomeCheckUpdatesBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.ActivePage = AppPage.Updates;
        await _vm.RefreshInstalledAndUpdatesAsync(announce: true);
    }

    private void RefreshCatalogBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.EnqueueCatalogRefresh();
        _vm.ActivePage = AppPage.Tasks;
    }

    private void OpenWinGetDialogBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new WinGetSetupDialog(_vm) { Owner = this };
        dlg.ShowDialog();
    }

    private void OpenAppUpdateDialogBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new AppUpdateDialog(_vm) { Owner = this };
        dlg.ShowDialog();
        if (dlg.ExitApplicationForUpdate)
            Application.Current.Shutdown();
    }

    private void OpenDownloadStatsDialogBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new DownloadStatsDialog(_vm) { Owner = this };
        dlg.ShowDialog();
    }

    private void ManualDownloadAppBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.AppUpdater.OpenManualDownloadPage();
        var msg = _vm.Loc["AppUpdate.ManualDownloadOpened"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg);
    }

    private bool ShowUpdatePromptDialog(Services.AppUpdateReleaseInfo release)
    {
        var activeOwner = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible) ?? this;
        var dialog = new UpdatePromptWindow(release, _vm.AppUpdater.CurrentVersion, _vm.SelectedFontScale)
        {
            Owner = activeOwner
        };
        dialog.ShowDialog();

        if (!dialog.UserConfirmedUpdate)
            Activate();

        return dialog.UserConfirmedUpdate;
    }

    private bool OpenUpdateWindowWithAutoStart(Services.AppUpdateReleaseInfo release, bool autoStartDownload)
    {
        var activeOwner = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible) ?? this;
        var dialog = new AppUpdateDialog(_vm, knownRelease: release, autoStartDownload: autoStartDownload)
        {
            Owner = activeOwner
        };
        dialog.ShowDialog();
        return dialog.ExitApplicationForUpdate;
    }

    private void ShowPostUpdateResultDialog(string primaryMessage, string? detailMessage, bool isError)
    {
        var dialog = new UpdateResultWindow(_vm.Announcer, primaryMessage, detailMessage, isError, _vm.SelectedFontScale)
        {
            Owner = IsVisible ? this : null
        };
        dialog.ShowDialog();
        Activate();
    }

    private void OnAppUpdateDiscovered(Services.AppUpdateCheckResult result)
    {
        if (result.LatestRelease is null) return;
        if (ShowUpdatePromptDialog(result.LatestRelease))
        {
            if (OpenUpdateWindowWithAutoStart(result.LatestRelease, autoStartDownload: true))
                Application.Current.Shutdown();
        }
    }

    // ==================== CATALOG & CATEGORIES ACTIONS ====================

    private void CatalogSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    private void CatalogSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _searchDebounceTimer.Stop();
            _vm.ExecuteCatalogQuery(announce: true);
        }
    }

    private void CatalogSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        _searchDebounceTimer.Stop();
        _vm.ExecuteCatalogQuery(announce: true);
    }

    private void CatalogClearBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.CatalogSearchText = string.Empty;
        _vm.SelectedCatalogCategoryId = "all";
        _vm.SelectedCatalogStatusFilter = "all";
        _vm.ExecuteCatalogQuery(announce: true);
        CatalogSearchBox.Focus();
    }

    private async void CatalogLiveSearchBtn_Click(object sender, RoutedEventArgs e)
        => await _vm.LiveWinGetSearchAsync();

    private void CatalogLoadMoreBtn_Click(object sender, RoutedEventArgs e)
        => _vm.LoadMoreCatalogResults();

    private void CategoriesListView_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CategoryAppsListView.Items.Count > 0)
        {
            e.Handled = true;
            if (CategoryAppsListView.SelectedIndex < 0)
                CategoryAppsListView.SelectedIndex = 0;
            CategoryAppsListView.Focus();
        }
    }

    private void CategoryClearFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.CategoryFilterText = string.Empty;
        _vm.CategoryInstalledOnly = false;
        CategoryFilterBox.Focus();
    }

    // ==================== PACKAGE LIST SHARED ACTIONS ====================

    private AppPackage? GetCurrentSelectedPackage() => _vm.ActivePage switch
    {
        AppPage.Home => _vm.SelectedFeaturedApp,
        AppPage.Catalog => _vm.SelectedCatalogApp,
        AppPage.Categories => _vm.SelectedCategoryApp,
        _ => null
    };

    private void PackageList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg != null)
            OpenDetailsDialog(pkg);
    }

    private void PackageList_KeyDown(object sender, KeyEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) return;

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OpenDetailsDialog(pkg);
        }
        else if (e.Key == Key.Delete && pkg.IsInstalled)
        {
            e.Handled = true;
            ConfirmAndUninstallPackage(pkg);
        }
    }

    private void InstallSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) { AnnounceNoSelection(); return; }
        ConfirmAndInstall(pkg, interactive: false);
    }

    private void InstallInteractiveSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) { AnnounceNoSelection(); return; }
        ConfirmAndInstall(pkg, interactive: true);
    }

    private void DetailsSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) { AnnounceNoSelection(); return; }
        OpenDetailsDialog(pkg);
    }

    private void UninstallSelectedPackageBtn_Click(object sender, RoutedEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) { AnnounceNoSelection(); return; }
        ConfirmAndUninstallPackage(pkg);
    }

    private void CopySelectedIdBtn_Click(object sender, RoutedEventArgs e)
    {
        var pkg = GetCurrentSelectedPackage();
        if (pkg == null) { AnnounceNoSelection(); return; }
        CopyIdAndAnnounce(pkg.Id);
    }

    private void ContextInstall_Click(object sender, RoutedEventArgs e) => InstallSelectedBtn_Click(sender, e);
    private void ContextInstallInteractive_Click(object sender, RoutedEventArgs e) => InstallInteractiveSelectedBtn_Click(sender, e);
    private void ContextDetails_Click(object sender, RoutedEventArgs e) => DetailsSelectedBtn_Click(sender, e);
    private void ContextUninstallPackage_Click(object sender, RoutedEventArgs e) => UninstallSelectedPackageBtn_Click(sender, e);
    private void ContextCopyPackageId_Click(object sender, RoutedEventArgs e) => CopySelectedIdBtn_Click(sender, e);

    private void ConfirmAndInstall(AppPackage pkg, bool interactive)
    {
        if (Services.ProgramAccessibilityService.RequiresAccessibilityInstallWarning(pkg.Id))
        {
            var warnRes = MessageBox.Show(
                this,
                _vm.Loc["Msg.Audacity4InstallWarning"],
                _vm.Loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (warnRes != MessageBoxResult.Yes)
                return;

            _vm.EnqueueInstall(pkg, interactive);
            _vm.ActivePage = AppPage.Tasks;
            return;
        }

        var res = MessageBox.Show(
            this,
            _vm.Loc.Format("Msg.ConfirmInstall", pkg.Name, pkg.Id),
            _vm.Loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueInstall(pkg, interactive);
            _vm.ActivePage = AppPage.Tasks;
        }
    }

    private void ConfirmAndUninstallPackage(AppPackage pkg)
    {
        var res = MessageBox.Show(
            this,
            _vm.Loc.Format("Msg.ConfirmUninstall", pkg.Name),
            _vm.Loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueUninstallByPackage(pkg);
            _vm.ActivePage = AppPage.Tasks;
        }
    }

    private void OpenDetailsDialog(AppPackage pkg)
    {
        var dlg = new PackageDetailsDialog(_vm, pkg) { Owner = this };
        dlg.ShowDialog();
    }

    // ==================== INSTALLED PAGE ACTIONS ====================

    private void InstalledClearFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.InstalledFilterText = string.Empty;
        InstalledFilterBox.Focus();
    }

    private async void RefreshInstalledBtn_Click(object sender, RoutedEventArgs e)
        => await _vm.RefreshInstalledAndUpdatesAsync(announce: true);

    private void InstalledList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && _vm.SelectedInstalledApp != null)
        {
            e.Handled = true;
            UninstallInstalledBtn_Click(sender, e);
        }
    }

    private void UninstallInstalledBtn_Click(object sender, RoutedEventArgs e)
    {
        var app = _vm.SelectedInstalledApp;
        if (app == null) { AnnounceNoSelection(); return; }

        var res = MessageBox.Show(
            this,
            _vm.Loc.Format("Msg.ConfirmUninstall", app.Name),
            _vm.Loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueUninstall(app);
            _vm.ActivePage = AppPage.Tasks;
        }
    }

    private void CopyInstalledIdBtn_Click(object sender, RoutedEventArgs e)
    {
        var app = _vm.SelectedInstalledApp;
        if (app == null) { AnnounceNoSelection(); return; }
        CopyIdAndAnnounce(app.DisplayId);
    }

    private void ExportInstalledBtn_Click(object sender, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = _vm.Loc["Installed.BtnExport"],
            Filter = _vm.Loc["Installed.ExportFilter"],
            FileName = $"DareSoftwareCenter_Installed_{DateTime.Now:yyyyMMdd}.json"
        };

        if (sfd.ShowDialog(this) == true)
        {
            var path = _vm.ExportInstalledAppsToJson(sfd.FileName);
            var msg = _vm.Loc.Format("Msg.ExportSuccess", _vm.InstalledCount, path);
            _vm.StatusBarText = msg;
            _vm.Announcer.Announce(msg);
            MessageBox.Show(this, msg, _vm.Loc["App.Title"], MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ==================== UPDATES PAGE ACTIONS ====================

    private async void RefreshUpdatesListBtn_Click(object sender, RoutedEventArgs e)
    {
        await _vm.RefreshInstalledAndUpdatesAsync(announce: true);
        if (_vm.UpdatableApps.Count > 0 && UpdatesListView.SelectedIndex < 0)
            UpdatesListView.SelectedIndex = 0;
    }

    private void UpdatesList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedUpdatableApp != null)
        {
            e.Handled = true;
            ConfirmAndUpdateSelected();
        }
    }

    private void UpdateSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        ConfirmAndUpdateSelected();
    }

    private void CopyUpdatableIdBtn_Click(object sender, RoutedEventArgs e)
    {
        var app = _vm.SelectedUpdatableApp;
        if (app == null) { AnnounceNoSelection(); return; }
        CopyIdAndAnnounce(app.Id);
    }

    private void ConfirmAndUpdateSelected()
    {
        var app = _vm.SelectedUpdatableApp;
        if (app == null) { AnnounceNoSelection(); return; }

        if (app.HasAccessibilityWarning)
        {
            var warnRes = MessageBox.Show(
                this,
                _vm.Loc.Format("Msg.Audacity4UpgradeWarning", app.CurrentVersion, app.AvailableVersion),
                _vm.Loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (warnRes != MessageBoxResult.Yes)
                return;

            _vm.EnqueueUpgrade(app);
            _vm.ActivePage = AppPage.Tasks;
            return;
        }

        var res = MessageBox.Show(
            this,
            _vm.Loc.Format("Msg.ConfirmUpdateSingle", app.Name, app.CurrentVersion, app.AvailableVersion, app.SourceDisplay, app.Id),
            _vm.Loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueUpgrade(app);
            _vm.ActivePage = AppPage.Tasks;
        }
    }

    private void UpdateAllBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.UpdatableApps.Count == 0)
        {
            var msg = _vm.Loc["Updates.NoneAvailable"];
            _vm.StatusBarText = msg;
            _vm.Announcer.Announce(msg);
            return;
        }

        var warnedApps = _vm.UpdatableApps.Where(u => u.HasAccessibilityWarning).ToList();
        if (warnedApps.Count > 0)
        {
            var warnChoice = MessageBox.Show(
                this,
                _vm.Loc["Msg.Audacity4UpdateAllWarning"],
                _vm.Loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (warnChoice == MessageBoxResult.Cancel)
                return;

            bool includeWarned = warnChoice == MessageBoxResult.Yes;
            var toQueue = _vm.UpdatableApps.Where(u => includeWarned || !u.HasAccessibilityWarning).ToList();
            foreach (var u in toQueue)
                _vm.EnqueueUpgrade(u);

            if (toQueue.Count > 0)
                _vm.ActivePage = AppPage.Tasks;
            return;
        }

        var res = MessageBox.Show(
            this,
            _vm.Loc.Format("Msg.ConfirmUpdateAll", _vm.UpdatableApps.Count),
            _vm.Loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueUpgradeAll();
            _vm.ActivePage = AppPage.Tasks;
        }
    }

    // ==================== TASKS & SETTINGS ACTIONS ====================

    private void CancelCurrentTaskBtn_Click(object sender, RoutedEventArgs e) => _vm.Queue.CancelCurrentTask();
    private void ClearFinishedTasksBtn_Click(object sender, RoutedEventArgs e) => _vm.Queue.ClearFinishedTasks();
    private void OpenLogsBtn_Click(object sender, RoutedEventArgs e) => _vm.OpenLogsFolder();
    private void SaveSettingsBtn_Click(object sender, RoutedEventArgs e) => _vm.SaveSettings();
    private void DetectSystemLanguageBtn_Click(object sender, RoutedEventArgs e) => _vm.DetectAndSelectSystemLanguage();

    private void AnnounceNoSelection()
    {
        var msg = _vm.Loc["Msg.NoSelection"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg, true);
    }

    private void ShowShortcutsHelp()
    {
        MessageBox.Show(
            this,
            _vm.Loc["Msg.ShortcutsBody"],
            _vm.Loc["Msg.ShortcutsTitle"],
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}

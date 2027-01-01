using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DareSoftwareCenter.Services;
using DareSoftwareCenter.ViewModels;
using Microsoft.Win32;

namespace DareSoftwareCenter.Views;

public partial class SettingsTabsView : UserControl
{
    private MainViewModel? _vm;

    public event EventHandler? OpenAppUpdateDialogRequested;
    public event EventHandler? OpenWinGetDialogRequested;
    public event EventHandler? RefreshCatalogRequested;
    public event EventHandler? ExportInstalledJsonRequested;

    public SettingsTabsView()
    {
        InitializeComponent();
    }

    public void AttachViewModel(MainViewModel vm)
    {
        if (_vm is not null)
        {
            _vm.SettingsTabsVisibilityChanged -= OnTabsVisibilityChanged;
            _vm.LanguageApplied -= OnLanguageApplied;
        }

        _vm = vm;
        DataContext = vm;
        _vm.SettingsTabsVisibilityChanged += OnTabsVisibilityChanged;
        _vm.LanguageApplied += OnLanguageApplied;

        ApplyTabVisibilityAndPositions();
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (_vm is null && DataContext is MainViewModel vm)
            AttachViewModel(vm);

        ApplyTabVisibilityAndPositions();
        RestoreRememberedTab();
    }

    public void FocusActiveTabHeader()
    {
        if (SettingsTabControl.SelectedItem is TabItem selected && selected.Visibility == Visibility.Visible)
        {
            selected.BringIntoView();
            selected.Focus();
            Keyboard.Focus(selected);
        }
        else
        {
            SelectFirstVisibleTab();
        }
    }

    public bool SelectTabByKey(string tabKey)
    {
        if (_vm is null) return false;
        var tabDef = _vm.SettingsTabsManager.GetTabByKey(tabKey);
        if (tabDef is not null && !tabDef.IsEnabled)
        {
            _vm.ToggleSettingsTabVisibility(tabKey, true);
        }

        for (int i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is TabItem ti &&
                string.Equals(ti.Tag?.ToString(), tabKey, StringComparison.OrdinalIgnoreCase) &&
                ti.Visibility == Visibility.Visible)
            {
                SelectAndFocusTabIndex(i);
                return true;
            }
        }
        return false;
    }

    public void RefreshComboDisplays()
    {
        void RefreshCombo(ComboBox cb)
        {
            var idx = cb.SelectedIndex;
            if (idx >= 0)
            {
                cb.SelectedIndex = -1;
                cb.SelectedIndex = idx;
            }
        }
        RefreshCombo(FontScaleCombo);
        RefreshCombo(ScopeCombo);
    }

    private void OnLanguageApplied()
    {
        RefreshComboDisplays();
        ApplyTabVisibilityAndPositions();
    }

    private void OnTabsVisibilityChanged()
    {
        ApplyTabVisibilityAndPositions();
    }

    private void ApplyTabVisibilityAndPositions()
    {
        if (_vm is null) return;
        _vm.SettingsTabsManager.RecalculateVisiblePositions();

        var totalVisible = _vm.SettingsTabsManager.EnabledTabCount;
        var byKey = _vm.SettingsTabsManager.Tabs.ToDictionary(t => t.Key, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is not TabItem ti) continue;
            var key = ti.Tag?.ToString() ?? string.Empty;
            if (byKey.TryGetValue(key, out var def))
            {
                ti.Visibility = def.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
                if (def.IsEnabled)
                {
                    AutomationProperties.SetPositionInSet(ti, def.VisiblePosition);
                    AutomationProperties.SetSizeOfSet(ti, totalVisible);
                }
            }
        }

        if (SettingsTabControl.SelectedItem is not TabItem cur || cur.Visibility != Visibility.Visible)
        {
            SelectFirstVisibleTab();
        }
        else
        {
            SyncTabStops(SettingsTabControl.SelectedIndex);
        }
    }

    private void RestoreRememberedTab()
    {
        if (_vm is null) return;
        var idx = _vm.RememberLastSettingsTab
            ? Math.Clamp(_vm.LastSettingsTabIndex, 0, Math.Max(0, SettingsTabControl.Items.Count - 1))
            : 0;

        if (SettingsTabControl.Items[idx] is TabItem ti && ti.Visibility == Visibility.Visible)
        {
            SettingsTabControl.SelectedIndex = idx;
            SyncTabStops(idx);
        }
        else
        {
            SelectFirstVisibleTab();
        }
    }

    private void SelectFirstVisibleTab()
    {
        for (int i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is TabItem ti && ti.Visibility == Visibility.Visible)
            {
                SettingsTabControl.SelectedIndex = i;
                SyncTabStops(i);
                return;
            }
        }
    }

    private void SyncTabStops(int selectedIndex)
    {
        for (int i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is TabItem ti)
                ti.IsTabStop = i == selectedIndex && ti.Visibility == Visibility.Visible;
        }
    }

    private List<int> GetVisibleTabIndices()
    {
        var list = new List<int>(30);
        for (int i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is TabItem ti && ti.Visibility == Visibility.Visible)
                list.Add(i);
        }
        return list;
    }

    private void SelectAndFocusTabIndex(int index)
    {
        if (index < 0 || index >= SettingsTabControl.Items.Count) return;
        if (SettingsTabControl.Items[index] is not TabItem ti || ti.Visibility != Visibility.Visible) return;

        SettingsTabControl.SelectedIndex = index;
        SyncTabStops(index);
        ti.BringIntoView();
        ti.Focus();
        Keyboard.Focus(ti);
    }

    private void NavigateVisibleTabByDelta(int delta, bool wrap = false)
    {
        var visible = GetVisibleTabIndices();
        if (visible.Count == 0) return;

        var pos = visible.IndexOf(SettingsTabControl.SelectedIndex);
        if (pos < 0) pos = 0;

        int nextPos = wrap
            ? (pos + delta + visible.Count) % visible.Count
            : Math.Clamp(pos + delta, 0, visible.Count - 1);

        SelectAndFocusTabIndex(visible[nextPos]);
    }

    private void SettingsTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, SettingsTabControl))
            return;

        SyncTabStops(SettingsTabControl.SelectedIndex);
        if (_vm is null) return;

        if (SettingsTabControl.SelectedIndex >= 0)
            _vm.SaveRememberedSettingsTabIndex(SettingsTabControl.SelectedIndex);

        if (SettingsTabControl.SelectedItem is TabItem selectedTab)
        {
            selectedTab.BringIntoView();
            var key = selectedTab.Tag?.ToString() ?? string.Empty;
            if (key == SettingsTabManager.KeyDownloadStats && _vm.AutoLoadDownloadStats)
            {
                _ = _vm.EnsureDownloadStatsLoadedForTabAsync(forceRefresh: false);
            }
            else if (key == SettingsTabManager.KeyUpdateStats)
            {
                _vm.RefreshUpdateStats(announce: false);
            }
            else if (key == "storage_cache")
            {
                _vm.RefreshStorageSummary();
            }
            else if (key == "diagnostics" && string.IsNullOrWhiteSpace(_vm.DiagnosticsSelfCheckText))
            {
                _vm.RunDiagnosticsSelfCheck();
            }
        }
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            var delta = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            NavigateVisibleTabByDelta(delta, wrap: true);
            e.Handled = true;
        }
    }

    private void SettingsTabControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsFocusOnTabHeader(e.OriginalSource))
            return;

        if (Keyboard.Modifiers != ModifierKeys.None)
            return;

        var rtlFactor = FlowDirection == FlowDirection.RightToLeft ? -1 : 1;
        switch (e.Key)
        {
            case Key.Right:
                NavigateVisibleTabByDelta(+1 * rtlFactor);
                e.Handled = true;
                break;
            case Key.Left:
                NavigateVisibleTabByDelta(-1 * rtlFactor);
                e.Handled = true;
                break;
            case Key.Home:
                var visibleHome = GetVisibleTabIndices();
                if (visibleHome.Count > 0) SelectAndFocusTabIndex(visibleHome[0]);
                e.Handled = true;
                break;
            case Key.End:
                var visibleEnd = GetVisibleTabIndices();
                if (visibleEnd.Count > 0) SelectAndFocusTabIndex(visibleEnd[^1]);
                e.Handled = true;
                break;
            case Key.Up:
            case Key.Down:
                e.Handled = true;
                break;
        }
    }

    private bool IsFocusOnTabHeader(object? originalSource)
    {
        if (ReferenceEquals(originalSource, SettingsTabControl))
            return true;

        if (originalSource is TabItem directTab &&
            ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(directTab), SettingsTabControl))
            return true;

        if (Keyboard.FocusedElement is TabItem focusedTab &&
            ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(focusedTab), SettingsTabControl))
            return true;

        if (originalSource is DependencyObject dep)
        {
            var cur = dep;
            while (cur is not null)
            {
                if (cur is TabItem parentTab)
                    return ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(parentTab), SettingsTabControl);
                if (cur is ContentPresenter cp && cp.Name == "PART_SelectedContentHost")
                    return false;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }
        return false;
    }

    // ==================== BUTTON HANDLERS ====================

    private void SaveSettingsBtn_Click(object sender, RoutedEventArgs e) => _vm?.SaveSettings();
    private void DetectSystemLanguageBtn_Click(object sender, RoutedEventArgs e) => _vm?.DetectAndSelectSystemLanguage();
    private void RefreshCatalogBtn_Click(object sender, RoutedEventArgs e) => RefreshCatalogRequested?.Invoke(this, EventArgs.Empty);
    private void OpenWinGetDialogBtn_Click(object sender, RoutedEventArgs e) => OpenWinGetDialogRequested?.Invoke(this, EventArgs.Empty);
    private void OpenAppUpdateDialogBtn_Click(object sender, RoutedEventArgs e) => OpenAppUpdateDialogRequested?.Invoke(this, EventArgs.Empty);
    private void OpenLogsBtn_Click(object sender, RoutedEventArgs e) => _vm?.OpenLogsFolder();
    private void ClearFinishedTasksBtn_Click(object sender, RoutedEventArgs e) => _vm?.Queue.ClearFinishedTasks();
    private void ExportInstalledJsonBtn_Click(object sender, RoutedEventArgs e) => ExportInstalledJsonRequested?.Invoke(this, EventArgs.Empty);

    private void ManualDownloadBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.AppUpdater.OpenManualDownloadPage();
        var msg = _vm.Loc["AppUpdate.ManualDownloadOpened"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg);
    }

    private async void CheckAppUpdatesNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            await _vm.CheckAppUpdatesFromSettingsTabAsync();
    }

    private async void RefreshSoftwareUpdatesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            await _vm.RefreshInstalledAndUpdatesAsync(announce: true);
    }

    private void JumpToWhatsNewTabBtn_Click(object sender, RoutedEventArgs e) => SelectTabByKey(SettingsTabManager.KeyWhatsNew);
    private void JumpToUpdateStatsTabBtn_Click(object sender, RoutedEventArgs e) => SelectTabByKey(SettingsTabManager.KeyUpdateStats);
    private void JumpToUpdatesTabBtn_Click(object sender, RoutedEventArgs e) => SelectTabByKey(SettingsTabManager.KeyUpdates);

    private void WhatsNewCopyCurrentBtn_Click(object sender, RoutedEventArgs e) => _vm?.CopyWhatsNewRelease();
    private void WhatsNewCopyAllBtn_Click(object sender, RoutedEventArgs e) => _vm?.CopyAllWhatsNewHistory();
    private void WhatsNewToggleAllBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            _vm.ShowAllVersionHistory = !_vm.ShowAllVersionHistory;
    }

    private void WhatsNewCopyItemBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is VersionReleaseDisplayItem item)
            _vm?.CopyWhatsNewRelease(item);
    }

    private void WhatsNewCopySectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is VersionReleaseSectionItem section)
            _vm?.CopyWhatsNewSection(section);
    }

    private async void RefreshDownloadStatsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            await _vm.EnsureDownloadStatsLoadedForTabAsync(forceRefresh: true);
    }

    private void CopyDownloadStatsBtn_Click(object sender, RoutedEventArgs e) => _vm?.BuildAndCopyDownloadStatsReport();
    private void RefreshUpdateStatsBtn_Click(object sender, RoutedEventArgs e) => _vm?.RefreshUpdateStats(announce: true);
    private void CopyUpdateStatsBtn_Click(object sender, RoutedEventArgs e) => _vm?.BuildAndCopyUpdateStatsReport();

    private void TabVisibilityCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not CheckBox cb) return;
        var key = cb.Tag?.ToString() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(key))
            _vm.ToggleSettingsTabVisibility(key, cb.IsChecked == true);
    }

    private void EnableAllTabsBtn_Click(object sender, RoutedEventArgs e) => _vm?.EnableAll30SettingsTabs();
    private void RefreshStorageBtn_Click(object sender, RoutedEventArgs e) => _vm?.RefreshStorageSummary();
    private void CleanUpdateArtifactsBtn_Click(object sender, RoutedEventArgs e) => _vm?.CleanOldUpdateArtifactsNow();
    private void RunSelfCheckBtn_Click(object sender, RoutedEventArgs e) => _vm?.RunDiagnosticsSelfCheck();

    private void CopyDiagnosticsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (string.IsNullOrWhiteSpace(_vm.DiagnosticsSelfCheckText))
            _vm.RunDiagnosticsSelfCheck();
        try { Clipboard.SetText(_vm.DiagnosticsSelfCheckText); } catch { }
        var msg = _vm.Loc["Diag.Copied"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg);
    }

    private void CopyHelpGuideBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var text = $"Dare Software Center {AppUpdateService.AppVersion}\n{_vm.Loc["Msg.ShortcutsTitle"]}\n\n{_vm.Loc["Msg.ShortcutsBody"]}";
        try { Clipboard.SetText(text); } catch { }
        var msg = _vm.Loc["WhatsNew.MsgCopied"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg);
    }

    private void TestScreenReaderBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var msg = _vm.Loc["SetOpt.TestScreenReaderMsg"];
        _vm.StatusBarText = msg;
        _vm.Announcer.Announce(msg, assertive: true);
    }

    private void ExportSettingsBackupBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var sfd = new SaveFileDialog
        {
            Title = _vm.Loc["ImportExport.BtnExportSettings"],
            Filter = "JSON (*.json)|*.json",
            FileName = $"DareSoftwareCenter_Settings_{DateTime.Now:yyyyMMdd}.json"
        };
        if (sfd.ShowDialog() == true)
            _vm.ExportSettingsBackupToJson(sfd.FileName);
    }

    private void ImportSettingsBackupBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var ofd = new OpenFileDialog
        {
            Title = _vm.Loc["ImportExport.BtnImportSettings"],
            Filter = "JSON (*.json)|*.json"
        };
        if (ofd.ShowDialog() == true)
        {
            var ok = _vm.ImportSettingsBackupFromJson(ofd.FileName);
            var msg = ok ? _vm.Loc["ImportExport.ImportSuccess"] : _vm.Loc["ImportExport.ImportFailed"];
            _vm.StatusBarText = msg;
            _vm.Announcer.Announce(msg, assertive: !ok);
        }
    }
}

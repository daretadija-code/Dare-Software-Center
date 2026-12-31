using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;
using DareSoftwareCenter.ViewModels;

namespace DareSoftwareCenter.Views;

/// <summary>
/// Accessible automatic update dialog following Dare World Radio's UpdateWindow 1:1:
/// - Supports both manual GitHub Releases check (from Home/Settings) and auto-start download (from UpdatePromptWindow).
/// - Uses modal UIA live regions for NVDA/JAWS progress milestones (0/25/50/75%) and verification/ready announcements.
/// - Two-step accessible completion: Download (0–95%) + SHA-256 verification (96–100%) -> Ready ("OK" / "U redu") -> Launch silent/portable updater with automatic rollback.
/// </summary>
public partial class AppUpdateDialog : Window
{
    private readonly MainViewModel _vm;
    private readonly bool _autoStartDownload;
    private AppUpdateReleaseInfo? _availableRelease;
    private CancellationTokenSource? _cts;
    private string? _verifiedDownloadedFilePath;
    private bool _isReadyToApply;
    private bool _isBusy;

    public bool ExitApplicationForUpdate { get; private set; }
    public bool IsReadyToApply => _isReadyToApply;

    public AppUpdateDialog(
        MainViewModel vm,
        AppUpdateCheckResult? initialResult = null,
        AppUpdateReleaseInfo? knownRelease = null,
        bool autoStartDownload = false)
    {
        InitializeComponent();
        _vm = vm;
        _autoStartDownload = autoStartDownload;
        var loc = LocalizationService.Instance;

        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * _vm.SelectedFontScale, 12.0, 22.0);

        Title = loc["Update_WindowTitle"];
        HeaderTitleText.Text = loc["Update_WindowTitle"];
        ReleaseNotesLabel.Content = loc["Update_ReleaseNotesLabel"];
        AutoInstallNoteText.Text = loc["Update_AutoSeamlessNote"];

        ManualDownloadBtn.Content = loc["Update_Btn_ManualDownload"];
        CheckNowBtn.Content = loc["AppUpdate.BtnCheckNow"];
        LaterBtn.Content = loc["Update_Btn_Later"];
        UpdateNowBtn.Content = loc["Update_Btn_UpdateNow"];

        AutomationProperties.SetName(this, loc["Update_WindowTitle"]);
        AutomationProperties.SetName(ReleaseNotesBox, loc["Update_ReleaseNotesLabel"]);
        AutomationProperties.SetHelpText(ReleaseNotesBox, loc["A11y.ReleaseNotesHelp"]);
        AutomationProperties.SetName(DownloadProgressBar, loc["Update_ProgressLabel"]);
        AutomationProperties.SetName(ManualDownloadBtn, loc["Update_Btn_ManualDownload"]);
        AutomationProperties.SetName(CheckNowBtn, loc["AppUpdate.BtnCheckNow"]);
        AutomationProperties.SetName(LaterBtn, loc["Update_Btn_Later"]);
        AutomationProperties.SetName(UpdateNowBtn, loc["Update_Btn_UpdateNow"]);

        var modeLabel = _vm.Paths.IsPortable ? loc["Update_Mode_Portable"] : loc["Update_Mode_Installer"];
        VersionSummaryText.Text = loc.Format("AppUpdate.CurrentSummary", _vm.AppUpdater.CurrentVersion, modeLabel);
        StatusMessageText.Text = loc["Update_Status_Ready"];

        if (knownRelease is not null)
        {
            ApplyAvailableRelease(knownRelease);
            CheckNowBtn.Visibility = Visibility.Collapsed;
        }
        else if (initialResult is not null)
        {
            ApplyCheckResult(initialResult);
        }
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _vm.Announcer.PushModalLiveRegions(UpdateLivePoliteText, UpdateLiveAssertiveText);

        if (_availableRelease is not null)
        {
            UpdateNowBtn.Focus();
            _vm.Announcer.Announce(LocalizationService.Instance.Format("Update_A11y_Available", _availableRelease.Version));
            if (_autoStartDownload)
            {
                await Dispatcher.InvokeAsync(() => { });
                await StartDownloadAndVerifyAsync();
            }
        }
        else if (CheckNowBtn.Visibility == Visibility.Visible && string.IsNullOrWhiteSpace(ReleaseNotesBox.Text))
        {
            ReleaseNotesBox.Focus();
            await RunCheckAsync();
        }
        else
        {
            ReleaseNotesBox.Focus();
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _vm.Announcer.PopModalLiveRegions(UpdateLivePoliteText, UpdateLiveAssertiveText);
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_isBusy)
        {
            try { _cts?.Cancel(); } catch { }
        }
    }

    private async Task RunCheckAsync()
    {
        if (_isBusy) return;
        var loc = LocalizationService.Instance;

        _isBusy = true;
        _isReadyToApply = false;
        _verifiedDownloadedFilePath = null;
        CheckNowBtn.IsEnabled = false;
        UpdateNowBtn.IsEnabled = false;
        DownloadProgressBar.Visibility = Visibility.Collapsed;
        ProgressPercentText.Visibility = Visibility.Collapsed;

        StatusMessageText.Text = loc["Update_Status_Checking"];
        ReleaseNotesBox.Text = loc["Update_Status_Checking"];
        _vm.Announcer.Announce(loc["Update_Status_Checking"]);

        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        try
        {
            var result = await _vm.AppUpdater.CheckForUpdateAsync(_cts.Token);
            ApplyCheckResult(result);
        }
        catch (OperationCanceledException)
        {
            StatusMessageText.Text = loc["Update_Err_Cancelled"];
        }
        finally
        {
            _isBusy = false;
            CheckNowBtn.IsEnabled = true;
        }
    }

    private void ApplyCheckResult(AppUpdateCheckResult result)
    {
        var loc = LocalizationService.Instance;
        if (!result.Success)
        {
            var errMsg = !string.IsNullOrWhiteSpace(result.ErrorKey)
                ? loc[result.ErrorKey]
                : (result.ErrorMessage ?? loc["Update_Err_CheckFailed"]);

            HeaderTitleText.Text = loc["Update_WindowTitle"];
            UpdateKindText.Visibility = Visibility.Collapsed;
            PackageInfoText.Visibility = Visibility.Collapsed;
            StatusMessageText.Text = errMsg;
            _vm.Announcer.AnnounceError(errMsg);

            var sb = new StringBuilder();
            sb.AppendLine(errMsg);
            if (!string.IsNullOrWhiteSpace(result.ErrorDetail))
                sb.AppendLine($"({result.ErrorDetail})");
            sb.AppendLine();
            sb.AppendLine($"GitHub: {AppUpdateService.OfficialLatestReleasePageUrl}");
            ReleaseNotesBox.Text = sb.ToString();

            _availableRelease = null;
            UpdateNowBtn.IsEnabled = false;
            return;
        }

        var rel = result.LatestRelease;
        if (result.IsUpdateAvailable && rel is not null)
        {
            ApplyAvailableRelease(rel);
            _vm.Announcer.Announce(loc.Format("Update_A11y_Available", rel.Version));
            if (UpdateNowBtn.IsEnabled)
                UpdateNowBtn.Focus();
        }
        else
        {
            _availableRelease = null;
            HeaderTitleText.Text = loc["Update_WindowTitle"];
            UpdateKindText.Visibility = Visibility.Collapsed;
            PackageInfoText.Visibility = Visibility.Collapsed;

            var upToDate = loc.Format("Update_Msg_UpToDate", result.CurrentVersion);
            StatusMessageText.Text = upToDate;
            _vm.Announcer.Announce(upToDate);

            var sb = new StringBuilder();
            sb.AppendLine(upToDate);
            if (rel is not null)
            {
                sb.AppendLine(loc.Format("AppUpdate.LatestOnGitHub", rel.Version));
                if (rel.PublishedAtUtc.HasValue)
                    sb.AppendLine(loc.Format("AppUpdate.PublishDateLabel", rel.PublishedAtUtc.Value.ToLocalTime().ToString("dd.MM.yyyy.")));
            }
            sb.AppendLine(loc.Format("AppUpdate.OfficialRepoLabel", AppUpdateService.OfficialRepoUrl));
            ReleaseNotesBox.Text = sb.ToString();
            UpdateNowBtn.IsEnabled = false;
            LaterBtn.Content = loc["Common.Close"];
            AutomationProperties.SetName(LaterBtn, loc["Common.Close"]);
        }
    }

    private void ApplyAvailableRelease(AppUpdateReleaseInfo release)
    {
        var loc = LocalizationService.Instance;
        _availableRelease = release;

        HeaderTitleText.Text = loc.Format("Update_NewVersionTitle", release.Version);
        UpdateKindText.Text = release.UpdateKind == UpdateKind.MajorUpdate
            ? loc["Update_Kind_Major"]
            : loc["Update_Kind_Small"];
        UpdateKindText.Visibility = Visibility.Visible;

        VersionSummaryText.Text = loc.Format("Update_VersionCompare", _vm.AppUpdater.CurrentVersion, release.Version);

        var modeLabel = release.DeliveryMode switch
        {
            UpdateDeliveryMode.PortableZip => loc["Update_Mode_Portable"],
            UpdateDeliveryMode.SmallPatchZip => loc["Update_Mode_SmallPatch"],
            _ => loc["Update_Mode_Installer"]
        };
        var sizeMb = release.PackageSizeBytes > 0 ? $" ({release.PackageSizeBytes / (1024.0 * 1024.0):0.0} MB)" : string.Empty;
        PackageInfoText.Text = loc.Format("Update_PackageSummary", modeLabel, release.PackageFileName + sizeMb);
        PackageInfoText.Visibility = Visibility.Visible;

        ReleaseNotesBox.Text = string.IsNullOrWhiteSpace(release.ReleaseNotes)
            ? loc["Update_NoReleaseNotes"]
            : release.ReleaseNotes.Trim();

        StatusMessageText.Text = loc["Update_Status_Ready"];
        UpdateNowBtn.Content = loc["Update_Btn_UpdateNow"];
        AutomationProperties.SetName(UpdateNowBtn, loc["Update_Btn_UpdateNow"]);
        UpdateNowBtn.IsEnabled = !string.IsNullOrWhiteSpace(release.PackageDownloadUrl);

        LaterBtn.Content = loc["Update_Btn_Later"];
        AutomationProperties.SetName(LaterBtn, loc["Update_Btn_Later"]);
    }

    private async void UpdateNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _availableRelease is null) return;

        if (_isReadyToApply && !string.IsNullOrWhiteSpace(_verifiedDownloadedFilePath))
        {
            await ApplyVerifiedUpdateAndCloseAsync();
            return;
        }

        await StartDownloadAndVerifyAsync();
    }

    private async Task StartDownloadAndVerifyAsync()
    {
        if (_isBusy || _availableRelease is null) return;
        var loc = LocalizationService.Instance;

        _isBusy = true;
        _isReadyToApply = false;
        _verifiedDownloadedFilePath = null;
        UpdateNowBtn.IsEnabled = false;
        CheckNowBtn.IsEnabled = false;
        ManualDownloadBtn.IsEnabled = false;
        DownloadProgressBar.Visibility = Visibility.Visible;
        ProgressPercentText.Visibility = Visibility.Visible;
        UpdateProgressDisplay(0, loc["Update_Status_Downloading"]);
        _vm.Announcer.Announce(loc.Format("Update_Status_DownloadingPct", 0));

        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        try
        {
            var lastAnnouncedMilestone = 0;

            // Stage 1: Download (0% -> 95%) + SHA-256 & package integrity verification (96% -> 100%)
            var downloadProgress = new Progress<double>(rawPct =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    var mappedPct = rawPct >= 99.5
                        ? 96.0
                        : Math.Clamp(rawPct * 0.95, 0, 95.0);

                    var status = rawPct >= 99.5
                        ? loc["Update_Status_VerifyingSha256"]
                        : loc.Format("Update_Status_DownloadingPct", $"{mappedPct:0}");

                    UpdateProgressDisplay(mappedPct, status);

                    var milestone = (int)(mappedPct / 25.0) * 25;
                    if (milestone >= 25 && milestone <= 75 && milestone > lastAnnouncedMilestone)
                    {
                        lastAnnouncedMilestone = milestone;
                        _vm.Announcer.Announce(loc.Format("Update_Status_DownloadingPct", milestone));
                    }
                });
            });

            var downloadResult = await _vm.AppUpdater.DownloadAndVerifyPackageAsync(_availableRelease, downloadProgress, _cts.Token);
            if (!downloadResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(downloadResult.ErrorKey)
                    ? loc[downloadResult.ErrorKey]
                    : (downloadResult.ErrorMessage ?? loc["Update_Err_DownloadFailed"]);
                StatusMessageText.Text = errMsg;
                _vm.Announcer.AnnounceError(errMsg);
                EnableRetryState();
                return;
            }

            // Download & SHA-256 verification reached 100%: present Ready state and wait for user to press OK ("U redu")
            _verifiedDownloadedFilePath = downloadResult.DownloadedFilePath;
            _isReadyToApply = true;

            var readyMessage = loc["Update_Status_ReadyToApply"];
            UpdateProgressDisplay(100, readyMessage);

            UpdateNowBtn.Content = loc["Btn_Ok"];
            AutomationProperties.SetName(UpdateNowBtn, loc["Btn_Ok"]);
            UpdateNowBtn.IsEnabled = true;
            UpdateNowBtn.IsDefault = true;
            Activate();
            UpdateNowBtn.Focus();
            Keyboard.Focus(UpdateNowBtn);

            _vm.Announcer.Announce(readyMessage, assertive: true);
        }
        catch (Exception ex)
        {
            _vm.Logger.Error("Error during update download.", ex);
            StatusMessageText.Text = loc["Update_Err_DownloadFailed"];
            _vm.Announcer.AnnounceError(StatusMessageText.Text);
            EnableRetryState();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ApplyVerifiedUpdateAndCloseAsync()
    {
        if (_isBusy || _availableRelease is null || string.IsNullOrWhiteSpace(_verifiedDownloadedFilePath)) return;
        var loc = LocalizationService.Instance;

        _isBusy = true;
        UpdateNowBtn.IsEnabled = false;
        LaterBtn.IsEnabled = false;
        CheckNowBtn.IsEnabled = false;
        ManualDownloadBtn.IsEnabled = false;

        try
        {
            var installProgress = new Progress<UpdateProgressReport>(report =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    UpdateProgressDisplay(Math.Clamp(report.Percent, 0, 100), loc[report.StageKey]);
                });
            });

            StatusMessageText.Text = loc["Update_Status_VerifiedInstalling"];
            _vm.Announcer.Announce(loc["Update_Status_VerifiedInstalling"]);

            var release = _availableRelease;
            var filePath = _verifiedDownloadedFilePath;
            var lang = _vm.SelectedLanguageCode;

            var installResult = await Task.Run(() => _vm.AppUpdater.LaunchVerifiedUpdate(
                filePath,
                release.Version,
                release.DeliveryMode,
                lang,
                installProgress));

            if (!installResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(installResult.ErrorKey)
                    ? loc[installResult.ErrorKey]
                    : (installResult.ErrorMessage ?? loc["Update_Err_InstallFailed"]);
                StatusMessageText.Text = errMsg;
                _vm.Announcer.AnnounceError(errMsg);
                LaterBtn.IsEnabled = true;
                EnableRetryState();
                return;
            }

            UpdateProgressDisplay(100, loc["Update_Status_RestartingForUpdate"]);
            _vm.Announcer.Announce(loc["Update_Status_RestartingForUpdate"]);

            ExitApplicationForUpdate = installResult.ShouldExitApplication;
            try { DialogResult = true; }
            catch (InvalidOperationException) { }
            Close();
        }
        catch (Exception ex)
        {
            _vm.Logger.Error("Error launching external updater.", ex);
            StatusMessageText.Text = loc["Update_Err_InstallFailed"];
            _vm.Announcer.AnnounceError(StatusMessageText.Text);
            LaterBtn.IsEnabled = true;
            EnableRetryState();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void UpdateProgressDisplay(double percent, string statusText)
    {
        var loc = LocalizationService.Instance;
        var clamped = Math.Clamp(percent, 0, 100);
        DownloadProgressBar.Value = clamped;
        ProgressPercentText.Text = $"{clamped:0}%";
        StatusMessageText.Text = statusText;
        AutomationProperties.SetName(DownloadProgressBar, $"{loc["Update_ProgressLabel"]}: {clamped:0}%");
    }

    private void EnableRetryState()
    {
        var loc = LocalizationService.Instance;
        _isReadyToApply = false;
        _verifiedDownloadedFilePath = null;
        UpdateNowBtn.Content = loc["Update_Btn_Retry"];
        AutomationProperties.SetName(UpdateNowBtn, loc["Update_Btn_Retry"]);
        UpdateNowBtn.IsEnabled = _availableRelease is not null;
        CheckNowBtn.IsEnabled = true;
        ManualDownloadBtn.IsEnabled = true;
    }

    private async void CheckNowBtn_Click(object sender, RoutedEventArgs e) => await RunCheckAsync();

    private void ManualDownloadBtn_Click(object sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        var url = !string.IsNullOrWhiteSpace(_availableRelease?.HtmlUrl)
            ? _availableRelease.HtmlUrl
            : AppUpdateService.OfficialLatestReleasePageUrl;
        _vm.AppUpdater.OpenManualDownloadPage(url);
        _vm.Announcer.Announce(loc["AppUpdate.ManualDownloadOpened"]);
    }

    private void LaterBtn_Click(object sender, RoutedEventArgs e)
    {
        try { _cts?.Cancel(); } catch { }
        try { DialogResult = false; }
        catch (InvalidOperationException) { }
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_isBusy)
        {
            e.Handled = true;
            LaterBtn_Click(sender, e);
        }
        else if (e.Key == Key.F5 && !_isBusy && CheckNowBtn.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            _ = RunCheckAsync();
        }
    }
}

using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;
using DareSoftwareCenter.ViewModels;

namespace DareSoftwareCenter.Views;

public partial class AppUpdateDialog : Window
{
    private readonly MainViewModel _vm;
    private AppUpdateReleaseInfo? _availableRelease;
    private CancellationTokenSource _cts = new();
    private bool _isDownloading;

    public AppUpdateDialog(MainViewModel vm, AppUpdateCheckResult? initialResult = null)
    {
        InitializeComponent();
        _vm = vm;
        var loc = LocalizationService.Instance;

        Title = loc["AppUpdate.Title"];
        HeadingText.Text = loc["AppUpdate.Title"];
        InstallUpdateBtn.Content = loc["AppUpdate.BtnDownloadInstall"];
        CheckNowBtn.Content = loc["AppUpdate.BtnCheckNow"];
        ManualDownloadBtn.Content = loc["AppUpdate.BtnManualDownload"];
        CloseBtn.Content = loc["Common.Close"];

        var modeLabel = _vm.Paths.IsPortable ? loc["Settings.ModePortable"] : loc["Settings.ModeInstalled"];
        VersionSummaryText.Text = loc.Format("AppUpdate.CurrentSummary", _vm.AppUpdater.CurrentVersion, modeLabel);

        Loaded += async (_, _) =>
        {
            ReleaseNotesBox.Focus();
            if (initialResult is not null)
                ApplyCheckResult(initialResult);
            else
                await RunCheckAsync();
        };

        Closed += (_, _) => _cts.Cancel();
    }

    private async Task RunCheckAsync()
    {
        var loc = LocalizationService.Instance;
        CheckNowBtn.IsEnabled = false;
        InstallUpdateBtn.IsEnabled = false;
        Announce(loc["AppUpdate.Checking"]);
        ReleaseNotesBox.Text = loc["AppUpdate.Checking"];

        var result = await _vm.AppUpdater.CheckForUpdateAsync(_cts.Token);
        ApplyCheckResult(result);
        CheckNowBtn.IsEnabled = true;
    }

    private void ApplyCheckResult(AppUpdateCheckResult result)
    {
        var loc = LocalizationService.Instance;
        var sb = new StringBuilder();

        if (!result.Success)
        {
            var err = loc.Format("AppUpdate.CheckFailed", result.ErrorMessage ?? loc["Common.Unknown"]);
            Announce(err);
            sb.AppendLine(err);
            sb.AppendLine();
            sb.AppendLine($"GitHub: {AppUpdateService.OfficialLatestReleasePageUrl}");
            ReleaseNotesBox.Text = sb.ToString();
            _availableRelease = null;
            InstallUpdateBtn.IsEnabled = false;
            return;
        }

        var rel = result.LatestRelease;
        if (result.IsUpdateAvailable && rel is not null)
        {
            _availableRelease = rel;
            var msg = loc.Format("AppUpdate.Available", rel.Version, result.CurrentVersion);
            Announce(msg);

            sb.AppendLine(msg);
            sb.AppendLine($"Izdanje: {rel.ReleaseName}");
            if (rel.PublishedAtUtc.HasValue)
                sb.AppendLine($"Objavljeno: {rel.PublishedAtUtc.Value.ToLocalTime():dd.MM.yyyy. HH:mm}");
            sb.AppendLine($"Paket: {(rel.IsPortablePackage ? "Portable ZIP" : "Setup EXE")} ({rel.PackageFileName})");
            if (rel.PackageSizeBytes > 0)
                sb.AppendLine($"Veličina: {rel.PackageSizeBytes / (1024.0 * 1024.0):F2} MB");
            if (!string.IsNullOrWhiteSpace(rel.ExpectedSha256))
                sb.AppendLine($"SHA-256 provera: aktivna ({rel.ExpectedSha256[..16]}...)");
            sb.AppendLine();
            sb.AppendLine("=== Šta je novo ===");
            sb.AppendLine(string.IsNullOrWhiteSpace(rel.ReleaseNotes) ? "-" : rel.ReleaseNotes.Trim());

            ReleaseNotesBox.Text = sb.ToString();
            InstallUpdateBtn.IsEnabled = !string.IsNullOrWhiteSpace(rel.PackageDownloadUrl);
            if (InstallUpdateBtn.IsEnabled)
                InstallUpdateBtn.Focus();
        }
        else
        {
            _availableRelease = null;
            var msg = loc.Format("AppUpdate.UpToDate", result.CurrentVersion);
            Announce(msg);

            sb.AppendLine(msg);
            if (rel is not null)
            {
                sb.AppendLine($"Najnovija objavljena verzija na GitHub-u: {rel.Version}");
                if (rel.PublishedAtUtc.HasValue)
                    sb.AppendLine($"Datum objave: {rel.PublishedAtUtc.Value.ToLocalTime():dd.MM.yyyy.}");
            }
            sb.AppendLine($"Zvanični repozitorijum: {AppUpdateService.OfficialRepoUrl}");
            ReleaseNotesBox.Text = sb.ToString();
            InstallUpdateBtn.IsEnabled = false;
        }
    }

    private async void InstallUpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_availableRelease is null || _isDownloading) return;

        var loc = LocalizationService.Instance;
        _isDownloading = true;
        InstallUpdateBtn.IsEnabled = false;
        CheckNowBtn.IsEnabled = false;
        DownloadProgressBar.Visibility = Visibility.Visible;
        DownloadProgressBar.Value = 0;

        int lastAnnouncedBucket = -1;
        var progress = new Progress<double>(pct =>
        {
            DownloadProgressBar.Value = pct;
            var bucket = (int)(pct / 20) * 20;
            if (bucket > lastAnnouncedBucket && bucket > 0 && bucket < 100)
            {
                lastAnnouncedBucket = bucket;
                Announce(loc.Format("AppUpdate.DownloadingProgress", bucket));
            }
        });

        Announce(loc.Format("AppUpdate.DownloadingStart", _availableRelease.Version));
        var dl = await _vm.AppUpdater.DownloadUpdateAsync(_availableRelease, progress, _cts.Token);

        if (!dl.Success)
        {
            _isDownloading = false;
            DownloadProgressBar.Visibility = Visibility.Collapsed;
            InstallUpdateBtn.IsEnabled = true;
            CheckNowBtn.IsEnabled = true;
            var err = loc.Format("AppUpdate.DownloadFailed", dl.ErrorMessage ?? loc["Common.Unknown"]);
            Announce(err);
            MessageBox.Show(this, err, loc["App.Title"], MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        Announce(loc["AppUpdate.LaunchingInstaller"]);
        var install = _vm.AppUpdater.LaunchUpdateInstall(_availableRelease, dl.DownloadedFilePath, _vm.SelectedLanguageCode);
        if (!install.Success)
        {
            _isDownloading = false;
            InstallUpdateBtn.IsEnabled = true;
            CheckNowBtn.IsEnabled = true;
            MessageBox.Show(this, install.ErrorMessage ?? "Greška pri pokretanju ažuriranja.", loc["App.Title"], MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (install.ShouldExitApplication)
        {
            Application.Current.Shutdown();
        }
    }

    private async void CheckNowBtn_Click(object sender, RoutedEventArgs e) => await RunCheckAsync();

    private void ManualDownloadBtn_Click(object sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        _vm.AppUpdater.OpenManualDownloadPage(_availableRelease?.HtmlUrl);
        Announce(loc["AppUpdate.ManualDownloadOpened"]);
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_isDownloading)
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == Key.F5 && !_isDownloading)
        {
            e.Handled = true;
            _ = RunCheckAsync();
        }
    }

    private void Announce(string text)
    {
        LiveStatusText.Text = text;
        var peer = UIElementAutomationPeer.FromElement(LiveStatusText) ?? UIElementAutomationPeer.CreatePeerForElement(LiveStatusText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}

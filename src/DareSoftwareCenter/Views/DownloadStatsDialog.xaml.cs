using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;
using DareSoftwareCenter.ViewModels;

namespace DareSoftwareCenter.Views;

public partial class DownloadStatsDialog : Window
{
    private readonly MainViewModel _vm;
    private readonly CancellationTokenSource _cts = new();
    private DownloadStatisticsSnapshot? _snapshot;

    public DownloadStatsDialog(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        var loc = LocalizationService.Instance;

        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * _vm.SelectedFontScale, 12.0, 22.0);

        Title = loc["Stats.Title"];
        HeadingText.Text = loc["Stats.Title"];
        LblTotal.Text = loc["Stats.TotalDownloads"];
        LblSetup.Text = loc["Stats.SetupDownloads"];
        LblPortable.Text = loc["Stats.PortableDownloads"];
        LblLatest.Text = loc["Stats.LatestVersion"];
        HistoryHeadingText.Text = loc["Stats.HistoryHeading"];

        ColVersion.Header = loc["Stats.ColVersion"];
        ColDate.Header = loc["Stats.ColDate"];
        ColSetup.Header = loc["Stats.SetupDownloads"];
        ColPortable.Header = loc["Stats.PortableDownloads"];
        ColTotal.Header = loc["Stats.ColTotal"];

        RefreshBtn.Content = loc["Stats.BtnRefresh"];
        CopyReportBtn.Content = loc["Stats.BtnCopyReport"];
        OpenGitHubBtn.Content = loc["AppUpdate.BtnOpenGitHub"];
        CloseBtn.Content = loc["Common.Close"];

        AutomationProperties.SetName(this, loc["A11y.StatsDialog"]);
        AutomationProperties.SetName(ReleasesListView, loc["A11y.StatsList"]);
        AutomationProperties.SetHelpText(ReleasesListView, loc["A11y.StatsListHelp"]);
        AutomationProperties.SetName(RefreshBtn, loc["Stats.BtnRefresh"]);
        AutomationProperties.SetName(CopyReportBtn, loc["Stats.BtnCopyReport"]);
        AutomationProperties.SetName(OpenGitHubBtn, loc["AppUpdate.BtnOpenGitHub"]);
        AutomationProperties.SetName(CloseBtn, loc["Common.Close"]);

        Loaded += async (_, _) =>
        {
            await LoadStatsAsync(forceRefresh: false);
            ReleasesListView.Focus();
        };

        Closed += (_, _) => _cts.Cancel();
    }

    private async Task LoadStatsAsync(bool forceRefresh)
    {
        var loc = LocalizationService.Instance;
        RefreshBtn.IsEnabled = false;
        Announce(loc["Stats.Loading"]);

        var result = await _vm.DownloadStats.LoadStatisticsAsync(forceRefresh, _cts.Token);
        _snapshot = result.Snapshot;

        if (_snapshot is null)
        {
            ValTotal.Text = "—";
            ValSetup.Text = "—";
            ValPortable.Text = "—";
            ValLatest.Text = "—";
            ReleasesListView.ItemsSource = null;
            Announce(loc.Format("Stats.LoadFailed", result.WarningMessage ?? loc["Common.Unknown"]));
            RefreshBtn.IsEnabled = true;
            return;
        }

        ValTotal.Text = _snapshot.TotalDownloads.ToString("N0");
        ValSetup.Text = _snapshot.SetupExeDownloads.ToString("N0");
        ValPortable.Text = _snapshot.PortableZipDownloads.ToString("N0");
        ValLatest.Text = $"v{_snapshot.LatestVersion} ({_snapshot.LatestVersionDownloads:N0})";
        ReleasesListView.ItemsSource = _snapshot.Releases;

        AutomationProperties.SetName(TotalCard, $"{loc["Stats.TotalDownloads"]}: {ValTotal.Text}");
        AutomationProperties.SetName(SetupCard, $"{loc["Stats.SetupDownloads"]}: {ValSetup.Text}");
        AutomationProperties.SetName(PortableCard, $"{loc["Stats.PortableDownloads"]}: {ValPortable.Text}");
        AutomationProperties.SetName(LatestCard, $"{loc["Stats.LatestVersion"]}: {ValLatest.Text}");

        var fetchedLocal = _snapshot.FetchedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");
        var sourceNote = result.GitHubUnavailableFallback
            ? loc.Format("Stats.OfflineCacheStatus", fetchedLocal)
            : (result.FromCache
                ? loc.Format("Stats.CachedStatus", fetchedLocal)
                : loc.Format("Stats.LiveStatus", fetchedLocal));

        var summary = loc.Format("Stats.SummaryAnnounce",
            _snapshot.TotalDownloads,
            _snapshot.SetupExeDownloads,
            _snapshot.PortableZipDownloads,
            sourceNote);

        Announce(summary);
        _vm.UpdateTotalDownloadsDisplay(_snapshot.TotalDownloads);
        RefreshBtn.IsEnabled = true;
    }

    private async void RefreshBtn_Click(object sender, RoutedEventArgs e)
        => await LoadStatsAsync(forceRefresh: true);

    private void CopyReportBtn_Click(object sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        if (_snapshot is null) return;

        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center — {loc["Stats.Title"]}");
        sb.AppendLine($"GitHub: {AppUpdateService.OfficialRepoUrl}");
        sb.AppendLine(loc.Format("Stats.ReportRefreshed", _snapshot.FetchedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")));
        sb.AppendLine();
        sb.AppendLine($"{loc["Stats.TotalDownloads"]}: {_snapshot.TotalDownloads:N0}");
        sb.AppendLine($"  {loc["Stats.SetupDownloads"]}: {_snapshot.SetupExeDownloads:N0}");
        sb.AppendLine($"  {loc["Stats.PortableDownloads"]}: {_snapshot.PortableZipDownloads:N0}");
        sb.AppendLine(loc.Format("Stats.ReportLatestFormat", _snapshot.LatestVersion, _snapshot.LatestVersionDownloads));
        sb.AppendLine();
        sb.AppendLine(loc["Stats.AccuracyDisclaimer"]);
        sb.AppendLine();
        sb.AppendLine(loc["Stats.ReportByVersion"]);
        foreach (var r in _snapshot.Releases)
        {
            sb.AppendLine($"  - {r.AccessibleSummary}");
        }

        Clipboard.SetText(sb.ToString());
        Announce(loc["Stats.CopiedReport"]);
    }

    private void OpenGitHubBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(AppUpdateService.OfficialReleasesPageUrl) { UseShellExecute = true });
        }
        catch { }
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == Key.F5)
        {
            e.Handled = true;
            _ = LoadStatsAsync(forceRefresh: true);
        }
    }

    private void Announce(string text)
    {
        ScreenReaderAnnouncer.AnnounceOnElement(LiveStatusText, text);
    }
}

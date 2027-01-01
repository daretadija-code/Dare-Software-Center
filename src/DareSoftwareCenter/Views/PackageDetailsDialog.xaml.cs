using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.ViewModels;

namespace DareSoftwareCenter.Views;

public partial class PackageDetailsDialog : Window
{
    private readonly MainViewModel _vm;
    private readonly AppPackage _package;
    private PackageDetails _details;
    private readonly CancellationTokenSource _cts = new();

    public PackageDetailsDialog(MainViewModel vm, AppPackage package)
    {
        InitializeComponent();
        _vm = vm;
        _package = package;
        var loc = LocalizationService.Instance;

        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * _vm.SelectedFontScale, 12.0, 22.0);

        Title = loc.Format("Details.WindowTitle", package.Name);
        TitleText.Text = package.Name;
        var pubText = string.IsNullOrWhiteSpace(package.Publisher) || package.Publisher.Equals("Nepoznato", StringComparison.OrdinalIgnoreCase)
            ? loc["Common.Unknown"]
            : package.Publisher;
        SubtitleText.Text = $"{pubText}  •  ID: {package.Id}  •  {package.StatusText}";

        InstallBtn.Content = loc["Action.Install"];
        InstallInteractiveBtn.Content = loc["Action.InstallInteractive"];
        UninstallBtn.Content = loc["Action.Uninstall"];
        WebsiteBtn.Content = loc["Action.OpenWebsite"];
        CopyIdBtn.Content = loc["Action.CopyId"];
        CloseBtn.Content = loc["Common.Close"];

        AutomationProperties.SetName(this, loc["A11y.DetailsDialog"]);
        AutomationProperties.SetName(DetailsReadBox, loc["A11y.DetailsBox"]);
        AutomationProperties.SetHelpText(DetailsReadBox, loc["A11y.DetailsBoxHelp"]);
        AutomationProperties.SetName(InstallBtn, loc["Action.Install"]);
        AutomationProperties.SetName(InstallInteractiveBtn, loc["Action.InstallInteractive"]);
        AutomationProperties.SetName(UninstallBtn, loc["Action.Uninstall"]);
        AutomationProperties.SetName(WebsiteBtn, loc["Action.OpenWebsite"]);
        AutomationProperties.SetName(CopyIdBtn, loc["Action.CopyId"]);
        AutomationProperties.SetName(CloseBtn, loc["Common.Close"]);

        UninstallBtn.Visibility = package.IsInstalled ? Visibility.Visible : Visibility.Collapsed;

        // Audacity dual-version choice buttons (both 4.0 and 3.7.9 available!)
        if (Services.ProgramAccessibilityService.IsAudacityLatest(package.Id))
        {
            InstallBtn.Content = loc["Audacity.BtnInstall40"];
            AutomationProperties.SetName(InstallBtn, loc["Audacity.BtnInstall40"]);
            InstallAudacityAltBtn.Content = loc["Audacity.BtnInstall379"];
            AutomationProperties.SetName(InstallAudacityAltBtn, loc["Audacity.BtnInstall379"]);
            InstallAudacityAltBtn.Visibility = Visibility.Visible;
        }
        else if (Services.ProgramAccessibilityService.IsAudacityPrevious379(package.Id))
        {
            InstallBtn.Content = loc["Audacity.BtnInstall379"];
            AutomationProperties.SetName(InstallBtn, loc["Audacity.BtnInstall379"]);
            InstallAudacityAltBtn.Content = loc["Audacity.BtnInstall40"];
            AutomationProperties.SetName(InstallAudacityAltBtn, loc["Audacity.BtnInstall40"]);
            InstallAudacityAltBtn.Visibility = Visibility.Visible;
        }

        _details = new PackageDetails
        {
            Id = package.Id,
            Name = package.Name,
            Version = package.LatestVersion,
            Publisher = pubText,
            Description = package.DisplaySummary,
            Tags = package.Tags,
            SourceNote = loc["Details.LocalCatalogSource"]
        };

        RenderDetails(_details);
        WebsiteBtn.IsEnabled = false;

        Loaded += async (_, _) =>
        {
            DetailsReadBox.Focus();
            await LoadLiveDetailsAsync();
        };
        Closed += (_, _) => _cts.Cancel();
    }

    private async Task LoadLiveDetailsAsync()
    {
        var loc = LocalizationService.Instance;
        LiveStatusText.Text = loc["Details.LoadingLive"];
        RaiseLiveAnnouncement();

        PackageDetails? live = null;
        try
        {
            if (_vm.IsWinGetAvailable)
                live = await _vm.WinGet.ShowPackageDetailsAsync(_package.Id, _cts.Token);

            if (live == null)
                live = await _vm.FallbackService.FetchOfficialManifestDetailsAsync(_package.Id, _package.LatestVersion, _cts.Token);
        }
        catch
        {
            // Keep local catalog details
        }

        if (_cts.IsCancellationRequested) return;

        if (live != null)
        {
            if (string.IsNullOrWhiteSpace(live.Name)) live.Name = _package.Name;
            if (string.IsNullOrWhiteSpace(live.Version)) live.Version = _package.LatestVersion;
            if (string.IsNullOrWhiteSpace(live.Publisher)) live.Publisher = _package.Publisher;
            if (string.IsNullOrWhiteSpace(live.Tags)) live.Tags = _package.Tags;
            if (string.IsNullOrWhiteSpace(live.Description)) live.Description = _package.DisplaySummary;

            _details = live;
            RenderDetails(_details);
            WebsiteBtn.IsEnabled = !string.IsNullOrWhiteSpace(_details.Homepage);
            LiveStatusText.Text = loc.Format("Details.LoadedFromOfficial", _details.SourceNote);
        }
        else
        {
            LiveStatusText.Text = loc["Details.ShowingBundledCatalog"];
        }

        RaiseLiveAnnouncement();
    }

    private void RenderDetails(PackageDetails d)
    {
        var loc = LocalizationService.Instance;
        var sb = new StringBuilder();
        sb.AppendLine($"{loc["Col.Name"]}: {d.Name}");
        sb.AppendLine($"{loc["Details.Id"]} {d.Id}");
        sb.AppendLine($"{loc["Details.Version"]} {d.Version}");
        if (_package.IsInstalled)
            sb.AppendLine($"{loc["Details.InstalledVersion"]} {_package.InstalledVersion}");
        sb.AppendLine($"{loc["Details.Publisher"]} {d.Publisher}");
        sb.AppendLine($"{loc["Details.Category"]} {_package.CategoryName}");
        sb.AppendLine($"{loc["Col.Status"]}: {_package.StatusText}");
        if (!string.IsNullOrWhiteSpace(d.License))
            sb.AppendLine($"{loc["Details.License"]} {d.License}");
        if (!string.IsNullOrWhiteSpace(d.Homepage))
            sb.AppendLine($"{loc["Details.Homepage"]} {d.Homepage}");
        if (!string.IsNullOrWhiteSpace(d.InstallerType))
            sb.AppendLine($"{loc["Details.InstallerType"]} {d.InstallerType}");
        if (!string.IsNullOrWhiteSpace(d.InstallerUrl))
            sb.AppendLine($"{loc["Details.InstallerUrl"]} {d.InstallerUrl}");
        if (!string.IsNullOrWhiteSpace(d.Tags))
            sb.AppendLine($"{loc["Details.Tags"]} {d.Tags}");
        sb.AppendLine($"{loc["Details.Source"]} {d.SourceNote}");
        if (Services.MicrosoftOfficeInstallerService.TryGetEdition(_package.Id, out var officeSpec))
        {
            sb.AppendLine();
            sb.AppendLine($"Microsoft Office: {officeSpec.DisplayName} ({officeSpec.VersionLabel})");
            sb.AppendLine($"Aplikacije / Apps: {officeSpec.IncludedAppsSummary}");
            var isSr = loc.CurrentLanguage is "sr-Latn" or "sr-Cyrl" or "hr" or "bs" or "sl" or "mk";
            sb.AppendLine($"{loc["Details.License"]} {(isSr ? officeSpec.LicenseNoticeSr : officeSpec.LicenseNoticeEn)}");
            sb.AppendLine($"{loc["Details.InstallerUrl"]} {Services.MicrosoftOfficeInstallerService.OfficialOdtSetupUrl}");
            sb.AppendLine($"{loc["Details.Homepage"]} {officeSpec.OfficialUrl}");
        }

        sb.AppendLine();
        sb.AppendLine(Services.ProgramAccessibilityService.GetInfo(_package.Id).FormatAccessibleDetailsBlock());
        sb.AppendLine();
        sb.AppendLine(loc["Details.Description"]);
        sb.AppendLine(string.IsNullOrWhiteSpace(d.Description) ? _package.DisplaySummary : d.Description);

        DetailsReadBox.Text = sb.ToString();
    }

    private void InstallBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Services.ProgramAccessibilityService.RequiresAccessibilityInstallWarning(_package.Id))
        {
            var loc = LocalizationService.Instance;
            var warnRes = MessageBox.Show(
                this,
                loc["Msg.Audacity4InstallWarning"],
                loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
            if (warnRes != MessageBoxResult.Yes)
                return;
        }

        _vm.EnqueueInstall(_package, interactive: false);
        _vm.ActivePage = AppPage.Tasks;
        Close();
    }

    private void InstallAudacityAltBtn_Click(object sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        if (Services.ProgramAccessibilityService.IsAudacityLatest(_package.Id))
        {
            _vm.EnqueueInstallAudacity379(interactive: false);
            _vm.ActivePage = AppPage.Tasks;
            Close();
        }
        else if (Services.ProgramAccessibilityService.IsAudacityPrevious379(_package.Id))
        {
            var warnRes = MessageBox.Show(
                this,
                loc["Msg.Audacity4InstallWarning"],
                loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
            if (warnRes != MessageBoxResult.Yes)
                return;

            _vm.EnqueueInstallAudacityLatest(interactive: false);
            _vm.ActivePage = AppPage.Tasks;
            Close();
        }
    }

    private void InstallInteractiveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Services.ProgramAccessibilityService.RequiresAccessibilityInstallWarning(_package.Id))
        {
            var loc = LocalizationService.Instance;
            var warnRes = MessageBox.Show(
                this,
                loc["Msg.Audacity4InstallWarning"],
                loc["Msg.A11yWarningTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
            if (warnRes != MessageBoxResult.Yes)
                return;
        }

        _vm.EnqueueInstall(_package, interactive: true);
        _vm.ActivePage = AppPage.Tasks;
        Close();
    }

    private void UninstallBtn_Click(object sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        var res = MessageBox.Show(this, loc.Format("Msg.ConfirmUninstall", _package.Name), loc["Msg.ConfirmTitle"],
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res == MessageBoxResult.Yes)
        {
            _vm.EnqueueUninstallByPackage(_package);
            _vm.ActivePage = AppPage.Tasks;
            Close();
        }
    }

    private void WebsiteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_details.Homepage)) return;
        try
        {
            Process.Start(new ProcessStartInfo(_details.Homepage) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CopyIdBtn_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(_package.Id);
        LiveStatusText.Text = LocalizationService.Instance.Format("Msg.CopiedId", _package.Id);
        RaiseLiveAnnouncement();
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void RaiseLiveAnnouncement()
    {
        Services.ScreenReaderAnnouncer.AnnounceOnElement(LiveStatusText, LiveStatusText.Text);
    }
}

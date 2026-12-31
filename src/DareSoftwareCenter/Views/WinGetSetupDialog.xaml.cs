using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.ViewModels;

namespace DareSoftwareCenter.Views;

public partial class WinGetSetupDialog : Window
{
    private readonly MainViewModel _vm;

    public WinGetSetupDialog(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        var loc = LocalizationService.Instance;

        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * _vm.SelectedFontScale, 12.0, 22.0);

        Title = loc["WinGetDialog.Title"];
        HeadingText.Text = loc["WinGetDialog.Title"];
        DescriptionText.Text = loc["WinGetDialog.Description"];
        InstallBtn.Content = loc["WinGetDialog.BtnInstall"];
        StoreBtn.Content = loc["WinGetDialog.BtnOpenStore"];
        RecheckBtn.Content = loc["WinGetDialog.BtnRecheck"];
        CloseBtn.Content = loc["Common.Close"];

        AutomationProperties.SetName(this, loc["A11y.WinGetDialog"]);
        AutomationProperties.SetName(StatusBox, loc["A11y.WinGetStatusBox"]);
        AutomationProperties.SetName(InstallBtn, loc["WinGetDialog.BtnInstall"]);
        AutomationProperties.SetName(StoreBtn, loc["WinGetDialog.BtnOpenStore"]);
        AutomationProperties.SetName(RecheckBtn, loc["WinGetDialog.BtnRecheck"]);
        AutomationProperties.SetName(CloseBtn, loc["Common.Close"]);

        Loaded += async (_, _) =>
        {
            await RefreshStatusAsync();
            StatusBox.Focus();
        };
    }

    private async Task RefreshStatusAsync()
    {
        var loc = LocalizationService.Instance;
        var status = await _vm.WinGet.CheckAvailabilityAsync();
        var sb = new StringBuilder();
        sb.AppendLine($"{loc["WinGetDialog.AvailabilityLabel"]} {(status.IsAvailable ? loc["WinGetDialog.AvailableYes"] : loc["WinGetDialog.AvailableNo"])}");
        if (!string.IsNullOrWhiteSpace(status.Version))
            sb.AppendLine($"{loc["WinGetDialog.VersionLabel"]} {status.Version}");
        if (!string.IsNullOrWhiteSpace(status.ExecutablePath))
            sb.AppendLine($"{loc["WinGetDialog.PathLabel"]} {status.ExecutablePath}");
        sb.AppendLine($"{loc["WinGetDialog.DiagnosticsLabel"]} {status.DiagnosticMessage}");
        sb.AppendLine();
        sb.AppendLine(status.IsAvailable
            ? loc["WinGetDialog.ActiveNotice"]
            : loc["WinGetDialog.FallbackNotice"]);

        StatusBox.Text = sb.ToString();
        Services.ScreenReaderAnnouncer.AnnounceOnElement(StatusBox, status.DiagnosticMessage);
    }

    private void InstallBtn_Click(object sender, RoutedEventArgs e)
    {
        _vm.EnqueueWinGetInstall();
        _vm.ActivePage = AppPage.Tasks;
        Close();
    }

    private void StoreBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-windows-store://pdp/?productid=9NBLGGH4NNS1") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void RecheckBtn_Click(object sender, RoutedEventArgs e)
    {
        await RefreshStatusAsync();
        await _vm.RefreshInstalledAndUpdatesAsync(announce: false);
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
}

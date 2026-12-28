using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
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

        Title = loc["WinGetDialog.Title"];
        HeadingText.Text = loc["WinGetDialog.Title"];
        DescriptionText.Text = loc["WinGetDialog.Description"];
        InstallBtn.Content = loc["WinGetDialog.BtnInstall"];
        StoreBtn.Content = loc["WinGetDialog.BtnOpenStore"];
        RecheckBtn.Content = loc["WinGetDialog.BtnRecheck"];
        CloseBtn.Content = loc["Common.Close"];

        Loaded += async (_, _) =>
        {
            await RefreshStatusAsync();
            StatusBox.Focus();
        };
    }

    private async Task RefreshStatusAsync()
    {
        var status = await _vm.WinGet.CheckAvailabilityAsync();
        var sb = new StringBuilder();
        sb.AppendLine($"Dostupnost WinGet-a: {(status.IsAvailable ? "DA (aktivan)" : "NE (nije instaliran)")}");
        if (!string.IsNullOrWhiteSpace(status.Version))
            sb.AppendLine($"Verzija: {status.Version}");
        if (!string.IsNullOrWhiteSpace(status.ExecutablePath))
            sb.AppendLine($"Putanja: {status.ExecutablePath}");
        sb.AppendLine($"Dijagnostika: {status.DiagnosticMessage}");
        sb.AppendLine();
        sb.AppendLine(status.IsAvailable
            ? "Sve WinGet funkcije (instalacija, ažuriranje, deinstalacija i pretraga uživo) su aktivne."
            : "Aktivan je rezervni režim: kompletan katalog od preko 17.000 programa, Windows Registry lista instaliranih programa i direktno preuzimanje zvaničnih instalera rade normalno. Za najbrže instalacije i automatska ažuriranja kliknite na dugme za instalaciju WinGet-a.");

        StatusBox.Text = sb.ToString();

        try
        {
            var peer = UIElementAutomationPeer.FromElement(StatusBox) ?? UIElementAutomationPeer.CreatePeerForElement(StatusBox);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        catch { }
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

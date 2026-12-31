using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Threading;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;

namespace DareSoftwareCenter.Views;

/// <summary>
/// Accessible modal dialog shown upon startup when a newer version is available
/// (matching Dare World Radio's UpdatePromptWindow 1:1).
/// Exposes true UIA Dialog semantics (IsDialog=true) for NVDA, JAWS, and Windows Narrator,
/// automatically places keyboard focus on "Yes" ("Da") so Enter confirms immediately,
/// and supports Tab / Shift+Tab cycling, Enter confirmation, and Escape dismissal.
/// </summary>
public partial class UpdatePromptWindow : Window
{
    public bool UserConfirmedUpdate { get; private set; }

    public UpdatePromptWindow(
        AppUpdateReleaseInfo release,
        string currentVersion,
        double fontScale = 1.0)
    {
        InitializeComponent();
        var loc = LocalizationService.Instance;

        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * fontScale, 12.0, 22.0);

        var title = loc["Update_WindowTitle"];
        Title = title;
        AutomationProperties.SetName(this, title);

        var promptMessage = loc["Update_StartupPromptMessage"];
        PromptMessageText.Text = promptMessage;
        AutomationProperties.SetName(PromptMessageText, promptMessage);

        var versionDetail = loc.Format("Update_VersionCompare", currentVersion, release.Version);
        VersionDetailText.Text = versionDetail;
        AutomationProperties.SetName(VersionDetailText, versionDetail);

        var yesText = loc["Btn_Yes"];
        YesButton.Content = yesText;
        AutomationProperties.SetName(YesButton, yesText);

        var noText = loc["Btn_No"];
        NoButton.Content = noText;
        AutomationProperties.SetName(NoButton, noText);
    }

    protected override AutomationPeer OnCreateAutomationPeer()
        => new UpdatePromptWindowAutomationPeer(this);

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        FocusYesButton();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, FocusYesButton);
    }

    private void Window_ContentRendered(object? sender, EventArgs e)
    {
        if (!YesButton.IsKeyboardFocused && !NoButton.IsKeyboardFocused)
            FocusYesButton();
    }

    public void FocusYesButton()
    {
        Activate();
        FocusManager.SetFocusedElement(this, YesButton);
        YesButton.Focus();
        Keyboard.Focus(YesButton);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            DeclineAndClose();
        }
    }

    private void YesButton_Click(object sender, RoutedEventArgs e) => ConfirmAndClose();
    private void NoButton_Click(object sender, RoutedEventArgs e) => DeclineAndClose();

    private void ConfirmAndClose()
    {
        UserConfirmedUpdate = true;
        try { DialogResult = true; }
        catch (InvalidOperationException) { Close(); }
    }

    private void DeclineAndClose()
    {
        UserConfirmedUpdate = false;
        try { DialogResult = false; }
        catch (InvalidOperationException) { Close(); }
    }

    private sealed class UpdatePromptWindowAutomationPeer : WindowAutomationPeer
    {
        public UpdatePromptWindowAutomationPeer(Window owner) : base(owner) { }
        protected override bool IsDialogCore() => true;
    }
}

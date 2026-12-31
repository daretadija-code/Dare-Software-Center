using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;

namespace DareSoftwareCenter.Views;

/// <summary>
/// Accessible modal confirmation dialog displayed strictly after a newly updated version
/// has launched and been verified (or if an update failed / rolled back), matching
/// Dare World Radio's UpdateResultWindow 1:1.
/// </summary>
public partial class UpdateResultWindow : Window
{
    private readonly ScreenReaderAnnouncer _announcer;
    private readonly string _primaryMessage;
    private readonly string? _detailMessage;
    private readonly bool _isError;

    public bool IsErrorResult => _isError;
    public string DisplayedMessage => _primaryMessage;
    public string ConfirmButtonLabel => ConfirmButton.Content?.ToString() ?? string.Empty;

    public UpdateResultWindow(
        ScreenReaderAnnouncer announcer,
        string primaryMessage,
        string? detailMessage = null,
        bool isError = false,
        double fontScale = 1.0)
    {
        InitializeComponent();
        _announcer = announcer;
        _primaryMessage = primaryMessage;
        _detailMessage = detailMessage;
        _isError = isError;

        var loc = LocalizationService.Instance;
        FlowDirection = loc.CurrentFlowDirection;
        FontFamily = loc.CurrentFontFamily;
        Language = loc.CurrentXmlLanguage;
        FontSize = Math.Clamp(14.0 * fontScale, 12.0, 22.0);

        Title = isError ? loc["Update_ErrorDialogTitle"] : loc["Update_SuccessDialogTitle"];
        AutomationProperties.SetName(this, Title);

        ResultMessageText.Text = primaryMessage;
        AutomationProperties.SetName(ResultMessageText, primaryMessage);

        if (!string.IsNullOrWhiteSpace(detailMessage))
        {
            ResultDetailText.Text = detailMessage;
            ResultDetailText.Visibility = Visibility.Visible;
        }

        if (isError)
        {
            StatusGlyphText.Text = "!";
            if (TryFindResource("DangerBrush") is Brush dangerBrush)
                StatusBadgeBorder.Background = dangerBrush;
        }
        else
        {
            StatusGlyphText.Text = "✓";
            if (TryFindResource("SuccessBrush") is Brush successBrush)
                StatusBadgeBorder.Background = successBrush;
        }

        var okText = loc["Btn_Ok"];
        ConfirmButton.Content = okText;
        AutomationProperties.SetName(ConfirmButton, okText);
        AutomationProperties.SetHelpText(ConfirmButton, primaryMessage);
    }

    protected override AutomationPeer OnCreateAutomationPeer()
        => new UpdateResultWindowAutomationPeer(this);

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _announcer.PushModalLiveRegions(ResultLivePoliteText, ResultLiveAssertiveText);

        FocusConfirmButton();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, FocusConfirmButton);

        var announcement = string.IsNullOrWhiteSpace(_detailMessage)
            ? _primaryMessage
            : $"{_primaryMessage} {_detailMessage}";

        if (_isError)
            _announcer.AnnounceError(announcement);
        else
            _announcer.Announce(announcement, assertive: true);
    }

    private void FocusConfirmButton()
    {
        Activate();
        ConfirmButton.Focus();
        Keyboard.Focus(ConfirmButton);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _announcer.PopModalLiveRegions(ResultLivePoliteText, ResultLiveAssertiveText);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space or Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            ConfirmAndClose();
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e) => ConfirmAndClose();

    private void ConfirmAndClose()
    {
        try { DialogResult = true; }
        catch (InvalidOperationException) { Close(); }
    }

    private sealed class UpdateResultWindowAutomationPeer : WindowAutomationPeer
    {
        public UpdateResultWindowAutomationPeer(Window owner) : base(owner) { }
        protected override bool IsDialogCore() => true;
    }
}

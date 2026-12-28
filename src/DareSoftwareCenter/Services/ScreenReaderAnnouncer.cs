using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace DareSoftwareCenter.Services;

/// <summary>
/// Announces status updates, search counts, and task progress directly to NVDA
/// and other Windows UI Automation screen readers via UIA LiveRegionChanged events.
/// </summary>
public sealed class ScreenReaderAnnouncer
{
    private TextBlock? _politeRegion;
    private TextBlock? _assertiveRegion;
    private bool _enabled = true;

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public void Attach(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        _politeRegion = politeRegion;
        _assertiveRegion = assertiveRegion;
    }

    public void Announce(string message, bool assertive = false)
    {
        if (!_enabled || string.IsNullOrWhiteSpace(message))
            return;

        var target = assertive ? _assertiveRegion : _politeRegion;
        if (target == null)
            return;

        void Raise()
        {
            try
            {
                // Toggle zero-width space if identical consecutive message so NVDA always speaks it
                target.Text = string.Equals(target.Text, message, StringComparison.Ordinal)
                    ? message + "\u200B"
                    : message;

                var peer = UIElementAutomationPeer.FromElement(target)
                           ?? UIElementAutomationPeer.CreatePeerForElement(target);
                peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
            catch
            {
                // Ignore UIA failures in headless/test contexts
            }
        }

        if (target.Dispatcher.CheckAccess())
            Raise();
        else
            target.Dispatcher.BeginInvoke((Action)Raise);
    }
}

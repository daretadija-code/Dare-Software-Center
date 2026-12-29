using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace DareSoftwareCenter.Services;

/// <summary>
/// Announces status updates, search counts, refresh results, and task progress
/// directly to NVDA, JAWS, and Windows Narrator via BOTH UIA LiveRegionChanged
/// and UIA Notification events (the most reliable combination across NVDA & JAWS).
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

        AnnounceOnElement(target, message, assertive);
    }

    /// <summary>
    /// Helper usable from both MainWindow and secondary dialogs so NVDA and JAWS
    /// reliably receive every status update.
    /// </summary>
    public static void AnnounceOnElement(FrameworkElement target, string message, bool assertive = false)
    {
        if (target == null || string.IsNullOrWhiteSpace(message))
            return;

        void Raise()
        {
            try
            {
                if (target is TextBlock tb)
                {
                    // Toggle zero-width space on identical consecutive announcements so NVDA/JAWS always re-speak it
                    tb.Text = string.Equals(tb.Text, message, StringComparison.Ordinal)
                        ? message + "\u200B"
                        : message;
                }

                var peer = UIElementAutomationPeer.FromElement(target)
                           ?? UIElementAutomationPeer.CreatePeerForElement(target);
                if (peer == null) return;

                peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
                peer.RaiseNotificationEvent(
                    AutomationNotificationKind.Other,
                    assertive
                        ? AutomationNotificationProcessing.ImportantAll
                        : AutomationNotificationProcessing.ImportantMostRecent,
                    message,
                    "DareSoftwareCenterStatus");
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

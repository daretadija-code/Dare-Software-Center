using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace DareSoftwareCenter.Services;

/// <summary>
/// Announces status updates, search counts, refresh results, update progress, and errors
/// directly to NVDA, JAWS, and Windows Narrator via BOTH UIA LiveRegionChanged
/// and UIA Notification events (the most reliable combination across NVDA &amp; JAWS).
/// Supports modal dialog live regions (matching Dare World Radio) so NVDA and JAWS announce
/// messages immediately even while MainWindow is disabled behind a modal dialog.
/// </summary>
public sealed class ScreenReaderAnnouncer
{
    private readonly object _syncLock = new();
    private readonly Stack<(TextBlock Polite, TextBlock Assertive)> _modalRegions = new();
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
        lock (_syncLock)
        {
            _politeRegion = politeRegion;
            _assertiveRegion = assertiveRegion;
        }
    }

    /// <summary>
    /// Temporarily routes UIA announcements to a modal dialog's own live regions
    /// so NVDA and JAWS announce messages immediately while the owner window is disabled.
    /// </summary>
    public void PushModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        lock (_syncLock)
        {
            _modalRegions.Push((politeRegion, assertiveRegion));
        }
    }

    public void PopModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        lock (_syncLock)
        {
            if (_modalRegions.Count > 0 &&
                _modalRegions.Peek().Polite == politeRegion &&
                _modalRegions.Peek().Assertive == assertiveRegion)
            {
                _modalRegions.Pop();
            }
        }
    }

    public void Announce(string message, bool assertive = false)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        if (!_enabled && !assertive)
            return;

        TextBlock? target;
        lock (_syncLock)
        {
            if (_modalRegions.Count > 0)
            {
                var top = _modalRegions.Peek();
                target = assertive ? top.Assertive : top.Polite;
            }
            else
            {
                target = assertive ? _assertiveRegion : _politeRegion;
            }
        }

        if (target == null)
            return;

        AnnounceOnElement(target, message, assertive);
    }

    public void AnnounceError(string errorMessage)
    {
        Announce(errorMessage, assertive: true);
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

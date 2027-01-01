using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;
using DareSoftwareCenter.Views;

namespace DareSoftwareCenter;

public partial class App : Application
{
    static App()
    {
        // Stabilizes WPF ItemAutomationPeer lifecycle during NVDA / UIA tree traversal (same as Dare World Radio)
        AppContext.SetSwitch("Switch.System.Windows.Automation.Peers.ItemAutomationPeerKeepsItsItemAlive", true);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var applyCatalogPath = ExtractNamedArg(e.Args, "--apply-curated-catalog");
        if (!string.IsNullOrWhiteSpace(applyCatalogPath))
        {
            WinGetIndexImporter.EnsureCuratedAdditionsInDatabase(applyCatalogPath);
            Shutdown(0);
            return;
        }

        var updatedFromVersion = ExtractNamedArg(e.Args, "--updated-from");
        var updatedToVersion = ExtractNamedArg(e.Args, "--updated-to");
        var isPostUpdateRelaunch = !string.IsNullOrWhiteSpace(updatedFromVersion);

        try
        {
            ApplyHighContrastIfNeeded();
            SystemParameters.StaticPropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(SystemParameters.HighContrast))
                    Dispatcher.Invoke(ApplyHighContrastIfNeeded);
            };

            // Load user language early so any startup message is properly localized
            var paths = new AppPaths();
            var settings = new SettingsService(paths);
            LocalizationService.Instance.LoadLanguage(LocalizationService.NormalizeLanguageCode(settings.Current.Language));

            // Never allow launching while an automatic update installation is actively running (same guard as Dare World Radio)
            if (WaitIfUpdateInProgress(paths, maxWaitMs: 3000))
            {
                var loc = LocalizationService.Instance;
                MessageBox.Show(
                    loc["Update_Msg_InstallInProgress"],
                    loc["App.Title"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown(0);
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                var loc = LocalizationService.Instance;
                MessageBox.Show(
                    loc.Format("Msg.UnexpectedError", args.Exception.Message),
                    loc["App.Title"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            var mainWindow = new MainWindow(updatedFromVersion, updatedToVersion);
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            // During a post-update relaunch, exit immediately with non-zero code so the updater supervisor
            // detects the startup failure within its health-check window and rolls back automatically.
            if (isPostUpdateRelaunch)
            {
                Shutdown(-1);
                return;
            }

            var loc = LocalizationService.Instance;
            MessageBox.Show(
                loc.Format("Msg.UnexpectedError", ex.Message),
                loc["App.Title"],
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private static string? ExtractNamedArg(string[] args, string argName)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(argName, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                return args[i + 1].Trim().Trim('"');

            var prefix = argName + "=";
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return args[i][prefix.Length..].Trim().Trim('"');
        }
        return null;
    }

    private static bool WaitIfUpdateInProgress(AppPaths paths, int maxWaitMs)
    {
        if (!AppUpdateService.IsUpdateInProgress(paths))
            return false;

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            Thread.Sleep(250);
            if (!AppUpdateService.IsUpdateInProgress(paths))
                return false;
        }
        return AppUpdateService.IsUpdateInProgress(paths);
    }

    private void ApplyHighContrastIfNeeded()
    {
        if (SystemParameters.HighContrast)
        {
            Resources["AppBackgroundBrush"] = SystemColors.WindowBrush;
            Resources["SidebarBackgroundBrush"] = SystemColors.WindowBrush;
            Resources["SidebarForegroundBrush"] = SystemColors.WindowTextBrush;
            Resources["SidebarHoverBrush"] = SystemColors.HighlightBrush;
            Resources["SidebarActiveBrush"] = SystemColors.HighlightBrush;
            Resources["CardBackgroundBrush"] = SystemColors.WindowBrush;
            Resources["CardBorderBrush"] = SystemColors.WindowTextBrush;
            Resources["PrimaryTextBrush"] = SystemColors.WindowTextBrush;
            Resources["SecondaryTextBrush"] = SystemColors.WindowTextBrush;
            Resources["AccentBrush"] = SystemColors.HighlightBrush;
            Resources["AccentHoverBrush"] = SystemColors.HighlightBrush;
            Resources["StatusBarBackgroundBrush"] = SystemColors.ControlBrush;
            Resources["FocusOutlineBrush"] = SystemColors.HighlightBrush;
        }
        else
        {
            Resources["AppBackgroundBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F4F6FA"));
            Resources["SidebarBackgroundBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#102A4C"));
            Resources["SidebarForegroundBrush"] = Brushes.White;
            Resources["SidebarHoverBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4476"));
            Resources["SidebarActiveBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1F6FEB"));
            Resources["CardBackgroundBrush"] = Brushes.White;
            Resources["CardBorderBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D0D8E5"));
            Resources["PrimaryTextBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141C26"));
            Resources["SecondaryTextBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#425268"));
            Resources["AccentBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#155CC6"));
            Resources["AccentHoverBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0E4699"));
            Resources["StatusBarBackgroundBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E6ECF5"));
            Resources["FocusOutlineBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF8C00"));
        }
    }
}

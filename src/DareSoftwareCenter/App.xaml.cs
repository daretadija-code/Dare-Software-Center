using System.Windows;
using System.Windows.Media;

namespace DareSoftwareCenter;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ApplyHighContrastIfNeeded();
        SystemParameters.StaticPropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SystemParameters.HighContrast))
                Dispatcher.Invoke(ApplyHighContrastIfNeeded);
        };

        DispatcherUnhandledException += (_, args) =>
        {
            var loc = Localization.LocalizationService.Instance;
            MessageBox.Show(
                loc.Format("Msg.UnexpectedError", args.Exception.Message),
                loc["App.Title"],
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };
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

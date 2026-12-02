using GM4ManagerWPF.Services;
using GM4ManagerWPF.ViewModels;
using ModernWpf;
using System.Windows;

namespace GM4ManagerWPF
{
    public partial class MainWindow : Window
    {
        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            ApplyTheme(AppSettingsManager.Settings.Theme);
        }

        private void SetThemeDark(object sender, RoutedEventArgs e) => ApplyTheme("Dark");

        private void SetThemeLight(object sender, RoutedEventArgs e) => ApplyTheme("Light");

        private static void ApplyTheme(string theme)
        {
            ThemeManager.Current.ApplicationTheme = theme == "Dark" ? ApplicationTheme.Dark : ApplicationTheme.Light;
            AppSettingsManager.SetTheme(theme == "Dark" ? "Dark" : "Light");
        }

        private void SetLanguage(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string languageCode })
            {
                LanguageService.ChangeLanguage(languageCode);
            }
        }
    }
}

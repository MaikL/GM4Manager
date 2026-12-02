using GM4ManagerWPF.Interfaces;
using Strings = GM4ManagerWPF.Properties.Resources;
using GM4ManagerWPF.Services;
using GM4ManagerWPF.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Windows;

namespace GM4ManagerWPF
{
    public partial class App : Application
    {
        private ServiceProvider? _services;

        /// <summary>
        /// Deliberately not async: the culture is stored in the async context. Set inside an async method,
        /// it would be reverted for everything the dispatcher runs after the first await (e.g. the Explorer tab).
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Keep running while only the splash screen is open.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            try
            {
                AppSettingsManager.Load();
                AppSettingsManager.ApplyUserCulture();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to load settings:\n" + ex.Message, "GM4Manager", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            _ = StartAsync();
        }

        /// <summary>Shows the splash screen, loads the AD data and opens the main window. Never throws.</summary>
        private async Task StartAsync()
        {
            var sw = Stopwatch.StartNew();
            var splashScreen = new SplashScreenWindow();
            splashScreen.Show();

            MainWindow mainWindow;
            try
            {
                _services = ConfigureServices();

                // Load the AD data while the splash screen is visible.
                await _services.GetRequiredService<MainWindowViewModel>().InitializeAsync(splashScreen.UpdateStatus);

                mainWindow = _services.GetRequiredService<MainWindow>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Startup failed: {ex}");
                splashScreen.Close();
                MessageBox.Show(ex.Message, Strings.msgHeaderError, MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            MainWindow = mainWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            mainWindow.Loaded += (_, _) => splashScreen.BeginFadeOut(splashScreen.Close);

            Debug.WriteLine($"Startup took: {sw.ElapsedMilliseconds} ms");
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _services?.Dispose();
            base.OnExit(e);
        }

        private static ServiceProvider ConfigureServices()
        {
            var services = new ServiceCollection();

            services.AddSingleton<ICursorService, CursorService>();
            services.AddSingleton<IDialogService, DialogService>();
            services.AddSingleton<IActiveDirectoryService, ActiveDirectoryService>();

            services.AddSingleton<ManagerUCViewModel>();
            services.AddTransient<ExplorerUCViewModel>();
            services.AddSingleton<Func<ExplorerUCViewModel>>(sp => sp.GetRequiredService<ExplorerUCViewModel>);
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<MainWindow>();

            return services.BuildServiceProvider();
        }
    }
}

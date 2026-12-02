using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GM4ManagerWPF.Helpers;
using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Localization;
using GM4ManagerWPF.Properties;
using System.Diagnostics;
using System.Reflection;

namespace GM4ManagerWPF.ViewModels
{
    public partial class MainWindowViewModel : ObservableObject
    {
        private const int ExplorerTabIndex = 1;

        private readonly IActiveDirectoryService _adService;
        private readonly Func<ExplorerUCViewModel> _explorerFactory;
        private readonly UpdateHelper _updateHelper = new();

        public MainWindowViewModel(ManagerUCViewModel managerUC, Func<ExplorerUCViewModel> explorerFactory,
            IActiveDirectoryService adService)
        {
            ManagerUC = managerUC;
            _explorerFactory = explorerFactory;
            _adService = adService;
            Title = Resources.headerTitle.Replace("{version}", CurrentVersion);
        }

        public static ResourceService Res => ResourceService.Instance;

        /// <summary>Version from the assembly (set via &lt;Version&gt; in the .csproj).</summary>
        public string CurrentVersion { get; } =
            Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

        public string Title { get; }

        public ManagerUCViewModel ManagerUC { get; }

        /// <summary>Created on first use of the Explorer tab.</summary>
        [ObservableProperty]
        private ExplorerUCViewModel? explorerUC;

        [ObservableProperty]
        private string managerName = string.Empty;

        [ObservableProperty]
        private int selectedTabIndex;

        [ObservableProperty]
        private bool isUpdateAvailable;

        [ObservableProperty]
        private string? latestVersionText;

        /// <summary>
        /// Loads everything the Manager tab needs. Called while the splash screen is shown.
        /// </summary>
        public async Task InitializeAsync(Action<string>? reportStatus = null)
        {
            _ = CheckForUpdatesAsync();

            string commonName = await Task.Run(_adService.GetCurrentUserCommonName);
            ManagerName = "👤 " + Resources.headerManager.Replace("{manager}", commonName);

            await ManagerUC.InitializeAsync(reportStatus);
        }

        partial void OnSelectedTabIndexChanged(int value)
        {
            if (value == ExplorerTabIndex && ExplorerUC is null)
            {
                _ = LoadExplorerAsync();
            }
        }

        private async Task LoadExplorerAsync()
        {
            try
            {
                // Assigned before the await, so a second tab switch does not create another instance.
                ExplorerUC = _explorerFactory();
                await ExplorerUC.InitializeAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading explorer: {ex}");
            }
        }

        private async Task CheckForUpdatesAsync()
        {
            await _updateHelper.CheckForUpdateAsync(CurrentVersion);
            IsUpdateAvailable = !_updateHelper.IsCurrent;
            LatestVersionText = Resources.menuVersion.Replace("{LatestVersion}", _updateHelper.LatestVersion);
        }

        [RelayCommand]
        private void OpenHelp()
        {
            OpenUrl("https://github.com/MaikL/GM4Manager/blob/main/README.md");
        }

        [RelayCommand]
        private void OpenUpdatePage()
        {
            if (!_updateHelper.IsCurrent && !string.IsNullOrEmpty(_updateHelper.LatestVersionUrl))
            {
                OpenUrl(_updateHelper.LatestVersionUrl);
            }
        }

        private static void OpenUrl(string url)
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
    }
}

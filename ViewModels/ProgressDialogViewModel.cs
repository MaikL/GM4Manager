using CommunityToolkit.Mvvm.ComponentModel;
using GM4ManagerWPF.Localization;

namespace GM4ManagerWPF.ViewModels
{
    /// <summary>
    /// Progress of a long-running operation. May be updated from a background thread:
    /// WPF marshals PropertyChanged of simple properties to the UI thread.
    /// </summary>
    public partial class ProgressDialogViewModel : ObservableObject
    {
        public ProgressDialogViewModel(string message)
        {
            Message = message;
        }

        public static ResourceService Res => ResourceService.Instance;

        public string Message { get; }

        [ObservableProperty]
        private double progressPercentage;

        [ObservableProperty]
        private string currentPath = string.Empty;

        public void ReportProgress(int current, int total)
        {
            ProgressPercentage = total == 0 ? 100 : (double)current / total * 100;
        }
    }
}

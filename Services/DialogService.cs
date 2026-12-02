using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Properties;
using GM4ManagerWPF.ViewModels;
using GM4ManagerWPF.Views;
using Ookii.Dialogs.Wpf;
using System.Windows;

namespace GM4ManagerWPF.Services
{
    public sealed class DialogService(IActiveDirectoryService activeDirectoryService, ICursorService cursorService) : IDialogService
    {
        /// <summary>The main window once it is visible; during startup (splash screen) there is no owner.</summary>
        private static Window? Owner =>
            Application.Current?.MainWindow is { IsVisible: true } window ? window : null;

        public void ShowInfo(string message, string? title = null) =>
            Show(message, title ?? Resources.msgHeaderSuccess, MessageBoxImage.Information);

        public void ShowWarning(string message, string? title = null) =>
            Show(message, title ?? Resources.msgHeaderWarning, MessageBoxImage.Warning);

        public void ShowError(string message, string? title = null) =>
            Show(message, title ?? Resources.msgHeaderError, MessageBoxImage.Error);

        public UserSearchSelection? ShowUserSearch(bool enableAdminOption)
        {
            var viewModel = new AdUserSearchWindowViewModel(activeDirectoryService, this, cursorService, enableAdminOption);
            var window = new AdUserSearchWindow { DataContext = viewModel, Owner = Owner };

            return window.ShowDialog() == true && viewModel.SelectedResult is { } result
                ? new UserSearchSelection(result, viewModel.AsAdmin)
                : null;
        }

        public string? ShowFolderPicker(string description, string initialPath)
        {
            var dialog = new VistaFolderBrowserDialog
            {
                Description = description,
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
                SelectedPath = initialPath
            };
            return dialog.ShowDialog(Owner) == true ? dialog.SelectedPath : null;
        }

        public void ShowGroupMembers(ShowGroupMembersViewModel viewModel)
        {
            new ShowGroupMembers { DataContext = viewModel, Owner = Owner }.ShowDialog();
        }

        public IDisposable ShowProgress(ProgressDialogViewModel viewModel)
        {
            // An owned window is closed automatically together with its owner.
            var window = new ProgressDialogWindow { DataContext = viewModel, Owner = Owner };
            window.Show();
            return new WindowCloser(window);
        }

        private static void Show(string message, string title, MessageBoxImage icon)
        {
            if (Owner is { } owner)
            {
                MessageBox.Show(owner, message, title, MessageBoxButton.OK, icon);
            }
            else
            {
                MessageBox.Show(message, title, MessageBoxButton.OK, icon);
            }
        }

        private sealed class WindowCloser(Window window) : IDisposable
        {
            public void Dispose() => window.Close();
        }
    }
}

using GM4ManagerWPF.Models;
using GM4ManagerWPF.ViewModels;

namespace GM4ManagerWPF.Interfaces
{
    /// <summary>The account picked in the AD search dialog.</summary>
    public record UserSearchSelection(LdapSearchResult Result, bool AsAdmin);

    /// <summary>
    /// Keeps message boxes and windows out of the view models.
    /// </summary>
    public interface IDialogService
    {
        void ShowInfo(string message, string? title = null);
        void ShowWarning(string message, string? title = null);
        void ShowError(string message, string? title = null);

        /// <summary>Opens the AD search dialog. Returns null if the user cancelled.</summary>
        UserSearchSelection? ShowUserSearch(bool enableAdminOption);

        /// <summary>Opens a folder picker. Returns null if the user cancelled.</summary>
        string? ShowFolderPicker(string description, string initialPath);

        void ShowGroupMembers(ShowGroupMembersViewModel viewModel);

        /// <summary>Shows a non-modal progress window. Dispose the result to close it.</summary>
        IDisposable ShowProgress(ProgressDialogViewModel viewModel);
    }
}

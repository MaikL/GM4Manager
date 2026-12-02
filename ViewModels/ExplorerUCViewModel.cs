using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GM4ManagerWPF.Helpers;
using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Localization;
using GM4ManagerWPF.Models;
using GM4ManagerWPF.Properties;
using GM4ManagerWPF.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GM4ManagerWPF.ViewModels
{
    public partial class ExplorerUCViewModel : ObservableObject
    {
        private readonly ICursorService _cursorService;
        private readonly IDialogService _dialogService;
        private readonly IActiveDirectoryService _adService;

        public ExplorerUCViewModel(ICursorService cursorService, IDialogService dialogService, IActiveDirectoryService adService)
        {
            _cursorService = cursorService;
            _dialogService = dialogService;
            _adService = adService;
            selectedPath = AppSettingsManager.Settings.StartShare;
        }

        public static ResourceService Res => ResourceService.Instance;

        public ObservableCollection<DirectoryNodeViewModel> RootItems { get; } = [];

        public ObservableCollection<PermissionInfo> CurrentPermissions { get; } = [];

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisableInheritanceCommand))]
        [NotifyCanExecuteChangedFor(nameof(EnableInheritanceRecursivelyCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetReadAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetModifyAccessCommand))]
        private bool isInheritedFromParent;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(RemoveSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisableInheritanceCommand))]
        [NotifyCanExecuteChangedFor(nameof(EnableInheritanceRecursivelyCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetReadAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetModifyAccessCommand))]
        private bool canEditPermissions;

        /// <summary>Root folder of the tree (the selected network share).</summary>
        [ObservableProperty]
        private string selectedPath;

        /// <summary>Folder whose permissions are currently shown.</summary>
        [ObservableProperty]
        private string? selectedFolderPath;

        [ObservableProperty]
        private bool disableInheritanceForNewFolder;

        [ObservableProperty]
        private bool isLoadingPermissions;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateNewFolderCommand))]
        private string? newFolderName;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(RemoveSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisableInheritanceCommand))]
        [NotifyCanExecuteChangedFor(nameof(EnableInheritanceRecursivelyCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetReadAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetModifyAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(CreateNewFolderCommand))]
        private DirectoryNodeViewModel? selectedNode;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RemoveSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetReadAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(SetModifyAccessCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowGroupMembersCommand))]
        private PermissionInfo? selectedPermission;

        /// <summary>
        /// Loads the root folder of the tree.
        /// </summary>
        public async Task InitializeAsync()
        {
            string rootPath = SelectedPath;
            RootItems.Clear();

            // Directory.Exists on an unreachable network share can block for several seconds.
            bool exists = !string.IsNullOrWhiteSpace(rootPath) && await Task.Run(() => Directory.Exists(rootPath));
            if (!exists || rootPath != SelectedPath)
            {
                return;
            }

            var rootNode = new DirectoryNodeViewModel(rootPath, node => SelectedNode = node);
            RootItems.Add(rootNode);
            rootNode.IsExpanded = true;
        }

        partial void OnSelectedNodeChanged(DirectoryNodeViewModel? value)
        {
            if (value is null || !Directory.Exists(value.FullPath))
            {
                return;
            }

            Debug.WriteLine($"SelectedNode changed: {value.FullPath}");
            LoadPermissions(value.FullPath);
        }

        /// <summary>
        /// Loads the NTFS permissions of the folder and whether the current user may change them.
        /// </summary>
        private void LoadPermissions(string folderPath)
        {
            SelectedFolderPath = folderPath;
            IsLoadingPermissions = true;
            _cursorService.SetBusyCursor();

            try
            {
                DirectorySecurity acl = new DirectoryInfo(folderPath).GetAccessControl();
                IsInheritedFromParent = !acl.AreAccessRulesProtected;
                CanEditPermissions = NtfsPermissionHelper.CurrentUserCanChangePermissions(folderPath);

                string domainPrefix = _adService.NetbiosDomain + "\\";
                CurrentPermissions.Clear();

                foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(NTAccount)))
                {
                    string identity = rule.IdentityReference.Value;
                    if (!identity.StartsWith(domainPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    CurrentPermissions.Add(new PermissionInfo
                    {
                        IdentityReference = identity[domainPrefix.Length..],
                        CanModify = rule.FileSystemRights.HasFlag(FileSystemRights.Modify),
                        CanReadExecute = rule.FileSystemRights.HasFlag(FileSystemRights.ReadAndExecute),
                        Rights = rule.FileSystemRights,
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Failed to load permissions: " + ex);
                CurrentPermissions.Clear();
                CanEditPermissions = false;
                _dialogService.ShowError(Resources.msgFailedToLoadPermissions.Replace("{message}", ex.Message));
            }
            finally
            {
                IsLoadingPermissions = false;
                _cursorService.ResetCursor();
            }
        }

        private void ReloadPermissions()
        {
            if (!string.IsNullOrWhiteSpace(SelectedFolderPath))
            {
                LoadPermissions(SelectedFolderPath);
            }
        }

        /// <summary>
        /// Lets the user pick a different network share as root of the tree.
        /// </summary>
        [RelayCommand]
        private async Task OpenFolderDialog()
        {
            string? path = _dialogService.ShowFolderPicker(Resources.txtPleaseSelectNetworkDirectory, SelectedPath);
            if (path is null)
            {
                return;
            }

            SelectedPath = path;
            AppSettingsManager.Settings.StartShare = path;
            AppSettingsManager.Save();

            await InitializeAsync();
        }

        private bool CanDisableInheritance() => SelectedNode is not null && IsInheritedFromParent && CanEditPermissions;

        [RelayCommand(CanExecute = nameof(CanDisableInheritance))]
        private void DisableInheritance()
        {
            if (SelectedNode is not { } node)
            {
                return;
            }

            _cursorService.SetBusyCursor();
            try
            {
                NtfsPermissionHelper.DisableInheritance(node.FullPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error disabling inheritance on {node.FullPath}: {ex}");
                _dialogService.ShowError(ex.Message);
            }
            finally
            {
                _cursorService.ResetCursor();
            }

            LoadPermissions(node.FullPath);
        }

        private bool CanEnableInheritance() => SelectedNode is not null && !IsInheritedFromParent && CanEditPermissions;

        /// <summary>
        /// Turns inheritance back on for the folder and everything below it.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEnableInheritance))]
        private async Task EnableInheritanceRecursively()
        {
            if (SelectedNode is not { } node)
            {
                return;
            }

            var progress = new ProgressDialogViewModel(Resources.btnEnableInheritance);
            _cursorService.SetBusyCursor();

            try
            {
                using (_dialogService.ShowProgress(progress))
                {
                    await Task.Run(() => EnableInheritanceRecursive(node.FullPath, progress));
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error enabling inheritance: {ex}");
                _dialogService.ShowError(ex.Message);
            }
            finally
            {
                _cursorService.ResetCursor();
            }

            LoadPermissions(node.FullPath);
        }

        /// <summary>Runs on a background thread; only touches the progress view model.</summary>
        private static void EnableInheritanceRecursive(string path, ProgressDialogViewModel progress)
        {
            // Skip subfolders the user cannot read instead of failing the whole operation.
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            var allPaths = Directory.EnumerateFileSystemEntries(path, "*", options).Prepend(path).ToList();

            for (int i = 0; i < allPaths.Count; i++)
            {
                string item = allPaths[i];
                try
                {
                    NtfsPermissionHelper.EnableInheritance(item);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error enabling inheritance on {item}: {ex.Message}");
                }

                progress.CurrentPath = item;
                progress.ReportProgress(i + 1, allPaths.Count);
            }
        }

        private bool CanShowGroupMembers() => SelectedPermission is not null;

        [RelayCommand(CanExecute = nameof(CanShowGroupMembers))]
        private void ShowGroupMembers()
        {
            if (SelectedPermission is not { } permission)
            {
                return;
            }

            _cursorService.SetBusyCursor();
            ShowGroupMembersViewModel viewModel;
            try
            {
                viewModel = new ShowGroupMembersViewModel(
                    permission.IdentityReference,
                    _adService.GetGroupMembersByAccountName(permission.IdentityReference));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading members of {permission.IdentityReference}: {ex}");
                _dialogService.ShowError($"{Resources.txtErrorOnLoad}: {ex.Message}");
                return;
            }
            finally
            {
                _cursorService.ResetCursor();
            }

            _dialogService.ShowGroupMembers(viewModel);
        }

        private bool CanAddSelectedMember() => SelectedNode is not null && !IsInheritedFromParent && CanEditPermissions;

        /// <summary>
        /// Opens the AD search dialog and grants the selected account Modify on the folder.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanAddSelectedMember))]
        private void AddSelectedMember()
        {
            if (SelectedNode is not { } node)
            {
                return;
            }

            var selection = _dialogService.ShowUserSearch(enableAdminOption: false);
            if (selection is null)
            {
                return;
            }

            string samAccountName = selection.Result.SamAccountName;
            bool alreadyPresent = CurrentPermissions.Any(p =>
                p.IdentityReference.Equals(samAccountName, StringComparison.OrdinalIgnoreCase));
            if (alreadyPresent)
            {
                _dialogService.ShowWarning(Resources.msgErrorUserAlreadyInGroup);
                return;
            }

            try
            {
                NtfsPermissionHelper.AddPermission(node.FullPath, samAccountName,
                    FileSystemRights.Modify | FileSystemRights.ReadAndExecute, AccessControlType.Allow);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error adding {samAccountName} to {node.FullPath}: {ex}");
                _dialogService.ShowError(Resources.msgErrorAddingUser.Replace("{message}", ex.Message));
            }

            LoadPermissions(node.FullPath);
        }

        private bool CanRemoveMember() => SelectedNode is not null && SelectedPermission is not null && CanEditPermissions;

        [RelayCommand(CanExecute = nameof(CanRemoveMember))]
        private void RemoveSelectedMember()
        {
            if (SelectedPermission is not { } permission || string.IsNullOrWhiteSpace(SelectedFolderPath))
            {
                return;
            }

            try
            {
                NtfsPermissionHelper.RemovePermission(SelectedFolderPath, permission.IdentityReference);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error removing {permission.IdentityReference}: {ex}");
                _dialogService.ShowError(Resources.msgUserRemoveFailed.Replace("{message}", ex.Message));
            }

            ReloadPermissions();
        }

        private bool CanChangePermission(PermissionInfo? item) =>
            SelectedNode is not null && item is not null && !IsInheritedFromParent && CanEditPermissions;

        /// <summary>Replaces the explicit rules of the account with Read &amp; Execute.</summary>
        [RelayCommand(CanExecute = nameof(CanChangePermission))]
        private void SetReadAccess(PermissionInfo? item) => ReplacePermission(item, FileSystemRights.ReadAndExecute);

        /// <summary>Replaces the explicit rules of the account with Modify.</summary>
        [RelayCommand(CanExecute = nameof(CanChangePermission))]
        private void SetModifyAccess(PermissionInfo? item) => ReplacePermission(item, FileSystemRights.Modify);

        private void ReplacePermission(PermissionInfo? item, FileSystemRights rights)
        {
            if (item is null || string.IsNullOrWhiteSpace(SelectedFolderPath))
            {
                return;
            }

            _cursorService.SetBusyCursor();
            try
            {
                NtfsPermissionHelper.RemovePermission(SelectedFolderPath, item.IdentityReference);
                NtfsPermissionHelper.AddPermission(SelectedFolderPath, item.IdentityReference, rights, AccessControlType.Allow);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error setting {rights} for {item.IdentityReference}: {ex}");
                _dialogService.ShowError(Resources.msgErrorAddingUser.Replace("{message}", ex.Message));
            }
            finally
            {
                _cursorService.ResetCursor();
            }

            ReloadPermissions();
        }

        private bool CanCreateNewFolder() => SelectedNode is not null && !string.IsNullOrWhiteSpace(NewFolderName);

        /// <summary>
        /// Creates a subfolder in the selected folder, optionally without inheritance.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanCreateNewFolder))]
        private void CreateNewFolder()
        {
            if (SelectedNode is not { } parentNode || string.IsNullOrWhiteSpace(NewFolderName))
            {
                return;
            }

            string folderName = NewFolderName.Trim();
            // Reject "..", "\" and other characters that would create the folder somewhere else.
            if (folderName is "." or ".." || folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                _dialogService.ShowError(Resources.msgErrorAtCreatingNewFolder.Replace("{message}", folderName));
                return;
            }

            string newPath = Path.Combine(parentNode.FullPath, folderName);
            if (Directory.Exists(newPath))
            {
                _dialogService.ShowWarning(Resources.msgFolderAlreadyExists);
                return;
            }

            try
            {
                Directory.CreateDirectory(newPath);
                if (DisableInheritanceForNewFolder)
                {
                    NtfsPermissionHelper.DisableInheritance(newPath);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error creating {newPath}: {ex}");
                _dialogService.ShowError(Resources.msgErrorAtCreatingNewFolder.Replace("{message}", ex.Message));
                return;
            }

            _dialogService.ShowInfo(Resources.msgFolderCreatedSuccessfully.Replace("{folder}", newPath), "Info");
            parentNode.Refresh();
            NewFolderName = string.Empty;
        }
    }
}

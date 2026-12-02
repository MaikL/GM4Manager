using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Localization;
using GM4ManagerWPF.Models;
using GM4ManagerWPF.Properties;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace GM4ManagerWPF.ViewModels
{
    public partial class ManagerUCViewModel : ObservableObject
    {
        private readonly IActiveDirectoryService _adService;
        private readonly IDialogService _dialogService;
        private readonly ICursorService _cursorService;

        public ManagerUCViewModel(IActiveDirectoryService adService, IDialogService dialogService, ICursorService cursorService)
        {
            _adService = adService;
            _dialogService = dialogService;
            _cursorService = cursorService;
        }

        public static ResourceService Res => ResourceService.Instance;

        public ObservableCollection<AdGroup> Groups { get; } = [];

        public ObservableCollection<GroupMemberDisplay> GroupMembers { get; } = [];

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddSelectedMemberCommand))]
        [NotifyCanExecuteChangedFor(nameof(RemoveSelectedMemberCommand))]
        private AdGroup? selectedGroup;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RemoveSelectedMemberCommand))]
        private GroupMemberDisplay? selectedMember;

        /// <summary>
        /// Loads the managed groups. The LDAP queries run on a background thread.
        /// </summary>
        public async Task InitializeAsync(Action<string>? reportStatus = null)
        {
            reportStatus?.Invoke(Resources.txtLoading);

            IReadOnlyList<AdGroup> groups;
            try
            {
                groups = await Task.Run(_adService.LoadManagedGroups);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ManagerUC] Initialization error: {ex}");
                _dialogService.ShowError($"{Resources.txtErrorOnLoad}: {ex.Message}");
                groups = [];
            }

            Groups.Clear();
            foreach (var group in groups)
            {
                Groups.Add(group);
            }

            if (Groups.Count == 0)
            {
                Groups.Add(new AdGroup
                {
                    Cn = Resources.msgNoIndirectlyManagedGroupsFound,
                    DistinguishedName = string.Empty,
                    IsPlaceholder = true
                });
            }

            SelectedGroup = Groups.FirstOrDefault(g => !g.IsPlaceholder);
        }

        partial void OnSelectedGroupChanged(AdGroup? value)
        {
            LoadGroupMembers(value);
        }

        private void LoadGroupMembers(AdGroup? group)
        {
            GroupMembers.Clear();
            if (group is null || group.IsPlaceholder)
            {
                return;
            }

            _cursorService.SetBusyCursor();
            try
            {
                group.Members = _adService.GetGroupMembers(group.DistinguishedName);
                foreach (var member in group.Members)
                {
                    GroupMembers.Add(new GroupMemberDisplay(member));
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading members of {group.Cn}: {ex}");
                _dialogService.ShowError($"{Resources.txtErrorOnLoad}: {ex.Message}");
            }
            finally
            {
                _cursorService.ResetCursor();
            }
        }

        private bool CanAddMember() => SelectedGroup is { IsPlaceholder: false };

        /// <summary>
        /// Opens the AD search dialog and adds the selected account to the selected group.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanAddMember))]
        private void AddSelectedMember()
        {
            if (SelectedGroup is not { } group)
            {
                return;
            }

            var selection = _dialogService.ShowUserSearch(enableAdminOption: false);
            if (selection is null)
            {
                return;
            }

            var newMember = selection.Result;
            bool alreadyInGroup = group.Members.Any(m =>
                string.Equals(m.DistinguishedName, newMember.DistinguishedName, StringComparison.OrdinalIgnoreCase));
            if (alreadyInGroup)
            {
                _dialogService.ShowWarning(Resources.msgErrorUserAlreadyInGroup);
                return;
            }

            try
            {
                if (selection.AsAdmin)
                {
                    _adService.AddMemberToGroupWithManagePermission(group.DistinguishedName, newMember.DistinguishedName);
                }
                else
                {
                    _adService.AddMemberToGroup(group.DistinguishedName, newMember.DistinguishedName);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error adding {newMember.DistinguishedName} to {group.DistinguishedName}: {ex}");
                _dialogService.ShowError(
                    Resources.msgErrorAddingUser.Replace("{message}", ex.Message) +
                    Environment.NewLine + Environment.NewLine +
                    Resources.msgAskYourAdministrator);
                return;
            }

            group.Members.Add(newMember);
            GroupMembers.Add(new GroupMemberDisplay(newMember));

            if (selection.AsAdmin)
            {
                _dialogService.ShowInfo(Resources.msgUserAddedSucessfully.Replace("{username}", newMember.CommonName));
            }
        }

        private bool CanRemoveMember() => SelectedGroup is { IsPlaceholder: false } && SelectedMember is not null;

        [RelayCommand(CanExecute = nameof(CanRemoveMember))]
        private void RemoveSelectedMember()
        {
            if (SelectedGroup is not { } group || SelectedMember is not { } selected)
            {
                return;
            }

            var member = selected.Member;
            try
            {
                _adService.RemoveMemberFromGroup(group.DistinguishedName, member.DistinguishedName);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error removing {member.DistinguishedName} from {group.DistinguishedName}: {ex}");
                _dialogService.ShowError(Resources.msgUserRemoveFailed.Replace("{message}", ex.Message));
                return;
            }

            // Only update the lists once AD has accepted the change.
            group.Members.Remove(member);
            GroupMembers.Remove(selected);
            SelectedMember = null;

            _dialogService.ShowInfo(Resources.msgUserSucessfullyRemoved.Replace("{member}", member.CommonName));
        }
    }
}

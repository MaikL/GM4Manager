using GM4ManagerWPF.Localization;
using GM4ManagerWPF.Models;

namespace GM4ManagerWPF.ViewModels
{
    public class ShowGroupMembersViewModel(string groupName, IReadOnlyList<LdapSearchResult> members)
    {
        public static ResourceService Res => ResourceService.Instance;

        public string GroupName { get; } = groupName;

        public IReadOnlyList<LdapSearchResult> Members { get; } = members;
    }
}

using GM4ManagerWPF.Models;

namespace GM4ManagerWPF.Interfaces
{
    /// <summary>
    /// Access to Active Directory. All methods throw on failure; the caller decides how to inform the user.
    /// All methods are blocking and may be called from a background thread.
    /// </summary>
    public interface IActiveDirectoryService
    {
        /// <summary>NetBIOS name of the domain (e.g. "CONTOSO"), used to filter NTFS permissions.</summary>
        string NetbiosDomain { get; }

        /// <summary>The common name (cn) of the logged-on user, or an empty string if it cannot be determined.</summary>
        string GetCurrentUserCommonName();

        /// <summary>Groups whose managedBy points to a group the current user is a direct member of.</summary>
        IReadOnlyList<AdGroup> LoadManagedGroups();

        /// <summary>Direct members of the group with the given distinguished name.</summary>
        List<LdapSearchResult> GetGroupMembers(string groupDn);

        /// <summary>Direct members of the group with the given sAMAccountName; empty if there is no such group.</summary>
        List<LdapSearchResult> GetGroupMembersByAccountName(string samAccountName);

        /// <summary>Searches enabled users and groups by cn, displayName or sAMAccountName.</summary>
        List<LdapSearchResult> Search(string searchTerm);

        void AddMemberToGroup(string groupDn, string memberDn);

        /// <summary>Adds the member and grants it the right to change the group's member list.</summary>
        void AddMemberToGroupWithManagePermission(string groupDn, string memberDn);

        void RemoveMemberFromGroup(string groupDn, string memberDn);
    }
}

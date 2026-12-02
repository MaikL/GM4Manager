namespace GM4ManagerWPF.Models
{
    /// <summary>
    /// A group member as shown in the member list of the Manager tab.
    /// Keeps a reference to the underlying AD object, so no lookup by name is needed.
    /// </summary>
    public class GroupMemberDisplay(LdapSearchResult member)
    {
        public LdapSearchResult Member { get; } = member;

        public string Name => string.IsNullOrWhiteSpace(Member.Description)
            ? Member.CommonName
            : $"{Member.CommonName} ({Member.Description})";

        public string Icon => Member.ObjectClass switch
        {
            "user" => "👤",
            "group" => "👥",
            _ => "❓"
        };
    }
}

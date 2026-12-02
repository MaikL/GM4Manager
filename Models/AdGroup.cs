namespace GM4ManagerWPF.Models
{
    /// <summary>
    /// An Active Directory group that the current user manages.
    /// </summary>
    public class AdGroup
    {
        public required string Cn { get; init; }
        public required string DistinguishedName { get; init; }
        public string Description { get; init; } = string.Empty;
        public List<LdapSearchResult> Members { get; set; } = [];

        /// <summary>
        /// True for the "no groups found" entry shown when the user manages no group.
        /// </summary>
        public bool IsPlaceholder { get; init; }
    }
}

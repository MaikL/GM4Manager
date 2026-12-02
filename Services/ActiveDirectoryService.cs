using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Models;
using GM4ManagerWPF.Properties;
using System.Diagnostics;
using System.DirectoryServices;
using System.DirectoryServices.ActiveDirectory;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GM4ManagerWPF.Services
{
    /// <summary>
    /// LDAP access to Active Directory. Contains no UI code: every method throws on failure
    /// and the calling view model decides how to inform the user.
    /// </summary>
    public sealed class ActiveDirectoryService : IActiveDirectoryService
    {
        /// <summary>schemaIDGUID of the "member" attribute.</summary>
        private static readonly Guid MemberAttributeGuid = new("bf9679c0-0de6-11d0-a285-00aa003049e2");

        private static readonly string[] AccountProperties =
            ["distinguishedName", "cn", "description", "displayName", "sAMAccountName", "objectClass"];

        // PublicationOnly: a failed lookup (e.g. VPN not yet connected) is retried on the next access instead of being cached.
        private readonly Lazy<string> _computerDomain = new(ResolveComputerDomain, LazyThreadSafetyMode.PublicationOnly);
        private readonly Lazy<string> _netbiosDomain;

        public ActiveDirectoryService()
        {
            _netbiosDomain = new Lazy<string>(ResolveNetbiosDomain, LazyThreadSafetyMode.PublicationOnly);
        }

        private string DomainName => AppSettingsManager.Settings.OverwriteCurrentDomain
            ? AppSettingsManager.Settings.Domain
            : _computerDomain.Value;

        public string NetbiosDomain => _netbiosDomain.Value;

        public string GetCurrentUserCommonName()
        {
            try
            {
                using var root = CreateRootEntry();
                using var searcher = new DirectorySearcher(root,
                    $"(&(objectCategory=person)(sAMAccountName={EscapeLdapFilterValue(CurrentSamAccountName)}))",
                    ["cn"]);
                return GetString(searcher.FindOne(), "cn");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error retrieving CN of current user: {ex.Message}");
                return string.Empty;
            }
        }

        public IReadOnlyList<AdGroup> LoadManagedGroups()
        {
            using var root = CreateRootEntry();

            string userDn = FindDistinguishedName(root, CurrentSamAccountName)
                ?? throw new InvalidOperationException(Resources.msgUserCoulNotBeFound);

            // Step 1: groups the current user is a direct member of
            var memberOfDns = new List<string>();
            using (var searcher = new DirectorySearcher(root,
                       $"(&(objectCategory=group)(member={EscapeLdapFilterValue(userDn)}))",
                       ["distinguishedName"]) { PageSize = 1000 })
            using (var results = searcher.FindAll())
            {
                foreach (SearchResult result in results)
                {
                    string dn = GetString(result, "distinguishedName");
                    if (dn.Length > 0)
                    {
                        memberOfDns.Add(dn);
                    }
                }
            }

            if (memberOfDns.Count == 0)
            {
                return [];
            }

            // Step 2: groups whose managedBy is one of these groups
            string managedByFilter = string.Concat(memberOfDns.Select(dn => $"(managedBy={EscapeLdapFilterValue(dn)})"));
            var groups = new List<AdGroup>();
            using (var searcher = new DirectorySearcher(root,
                       $"(&(objectCategory=group)(|{managedByFilter}))",
                       ["distinguishedName", "cn", "description"]) { PageSize = 1000 })
            using (var results = searcher.FindAll())
            {
                foreach (SearchResult result in results)
                {
                    groups.Add(new AdGroup
                    {
                        Cn = GetString(result, "cn"),
                        DistinguishedName = GetString(result, "distinguishedName"),
                        Description = GetString(result, "description"),
                    });
                }
            }

            Debug.WriteLine($"Managed groups found: {groups.Count}");
            return groups.OrderBy(g => g.Cn, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public List<LdapSearchResult> GetGroupMembers(string groupDn)
        {
            // Searching by memberOf returns the member objects directly, identified by their DN.
            // Unlike reading the group's "member" attribute this has no 1500-value range limit.
            using var root = CreateRootEntry();
            return FindAccounts(root, $"(memberOf={EscapeLdapFilterValue(groupDn)})");
        }

        public List<LdapSearchResult> GetGroupMembersByAccountName(string samAccountName)
        {
            using var root = CreateRootEntry();
            using var searcher = new DirectorySearcher(root,
                $"(&(objectCategory=group)(sAMAccountName={EscapeLdapFilterValue(samAccountName)}))",
                ["distinguishedName"]);

            string groupDn = GetString(searcher.FindOne(), "distinguishedName");
            return groupDn.Length == 0
                ? []
                : FindAccounts(root, $"(memberOf={EscapeLdapFilterValue(groupDn)})");
        }

        public List<LdapSearchResult> Search(string searchTerm)
        {
            string term = EscapeLdapFilterValue(searchTerm);
            string filter =
                "(&" +
                    "(|(objectCategory=person)(objectCategory=group))" +
                    $"(|(cn=*{term}*)(displayName=*{term}*)(sAMAccountName=*{term}*))" +
                    "(!(userAccountControl:1.2.840.113556.1.4.803:=2))" + // exclude disabled accounts
                ")";

            using var root = CreateRootEntry();
            return FindAccounts(root, filter);
        }

        public void AddMemberToGroup(string groupDn, string memberDn)
        {
            using var group = CreateEntry(groupDn);
            group.Properties["member"].Add(memberDn);
            group.CommitChanges();
        }

        public void AddMemberToGroupWithManagePermission(string groupDn, string memberDn)
        {
            using var group = CreateEntry(groupDn);
            // Only read and write the DACL. Without this, writing the security descriptor
            // also tries to write owner/SACL, which non-admins are not allowed to do.
            group.Options!.SecurityMasks = SecurityMasks.Dacl;

            group.Properties["member"].Add(memberDn);
            group.CommitChanges();

            using var member = CreateEntry(memberDn);
            var sid = new SecurityIdentifier((byte[])member.Properties["objectSid"].Value!, 0);

            ActiveDirectorySecurity security = group.ObjectSecurity;
            bool alreadyGranted = security
                .GetAccessRules(true, true, typeof(SecurityIdentifier))
                .OfType<ActiveDirectoryAccessRule>()
                .Any(rule =>
                    rule.IdentityReference == sid &&
                    rule.AccessControlType == AccessControlType.Allow &&
                    rule.ActiveDirectoryRights.HasFlag(ActiveDirectoryRights.WriteProperty) &&
                    (rule.ObjectType == MemberAttributeGuid || rule.ObjectType == Guid.Empty));

            if (alreadyGranted)
            {
                return;
            }

            // Grant "write member" only - not write access to all attributes of the group.
            security.AddAccessRule(new ActiveDirectoryAccessRule(
                sid,
                ActiveDirectoryRights.WriteProperty,
                AccessControlType.Allow,
                MemberAttributeGuid,
                ActiveDirectorySecurityInheritance.None));

            group.ObjectSecurity = security;
            group.CommitChanges();
        }

        public void RemoveMemberFromGroup(string groupDn, string memberDn)
        {
            using var group = CreateEntry(groupDn);
            group.Properties["member"].Remove(memberDn);
            group.CommitChanges();
        }

        /// <summary>
        /// Escapes a value for use inside an LDAP search filter (RFC 4515).
        /// </summary>
        public static string EscapeLdapFilterValue(string value)
        {
            return value
                .Replace("\\", "\\5c")
                .Replace("*", "\\2a")
                .Replace("(", "\\28")
                .Replace(")", "\\29")
                .Replace("\0", "\\00");
        }

        private static string CurrentSamAccountName
        {
            get
            {
                using var identity = WindowsIdentity.GetCurrent();
                return identity.Name.Split('\\')[^1];
            }
        }

        private DirectoryEntry CreateRootEntry() => new($"LDAP://{DomainName}");

        // In an ADsPath a "/" inside the DN must be escaped, otherwise it is read as a path separator.
        private DirectoryEntry CreateEntry(string distinguishedName) =>
            new($"LDAP://{DomainName}/{distinguishedName.Replace("/", "\\/")}");

        private static string? FindDistinguishedName(DirectoryEntry root, string samAccountName)
        {
            using var searcher = new DirectorySearcher(root,
                $"(sAMAccountName={EscapeLdapFilterValue(samAccountName)})",
                ["distinguishedName"]);
            string dn = GetString(searcher.FindOne(), "distinguishedName");
            return dn.Length == 0 ? null : dn;
        }

        private static List<LdapSearchResult> FindAccounts(DirectoryEntry root, string filter)
        {
            var accounts = new List<LdapSearchResult>();
            using var searcher = new DirectorySearcher(root, filter, AccountProperties) { PageSize = 1000 };
            using var results = searcher.FindAll();

            foreach (SearchResult result in results)
            {
                accounts.Add(new LdapSearchResult
                {
                    DistinguishedName = GetString(result, "distinguishedName"),
                    CommonName = GetString(result, "cn"),
                    DisplayName = GetString(result, "displayName"),
                    SamAccountName = GetString(result, "sAMAccountName"),
                    Description = GetString(result, "description"),
                    ObjectClass = GetObjectType(result),
                });
            }

            return accounts
                .OrderBy(a => a.CommonName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string GetString(SearchResult? result, string propertyName)
        {
            if (result is null || !result.Properties.Contains(propertyName))
            {
                return string.Empty;
            }

            var values = result.Properties[propertyName];
            return values.Count > 0 ? values[0]?.ToString() ?? string.Empty : string.Empty;
        }

        /// <summary>
        /// objectClass holds the whole class hierarchy (top, person, user, ...).
        /// Computers are also "user", so the more specific classes are checked first.
        /// </summary>
        private static string GetObjectType(SearchResult result)
        {
            if (!result.Properties.Contains("objectClass"))
            {
                return string.Empty;
            }

            var classes = result.Properties["objectClass"]
                .Cast<object>()
                .Select(c => c.ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (string type in new[] { "group", "computer", "contact", "user" })
            {
                if (classes.Contains(type))
                {
                    return type;
                }
            }
            return string.Empty;
        }

        private static string ResolveComputerDomain()
        {
            try
            {
                using var domain = Domain.GetComputerDomain();
                return domain.Name;
            }
            catch (ActiveDirectoryObjectNotFoundException ex)
            {
                throw new InvalidOperationException(Resources.txtNoConnectionToDomain, ex);
            }
            catch (COMException ex)
            {
                throw new InvalidOperationException(Resources.msgNoPartOfADomain, ex);
            }
        }

        private string ResolveNetbiosDomain()
        {
            try
            {
                using var rootDse = new DirectoryEntry($"LDAP://{DomainName}/RootDSE");
                if (rootDse.Properties["configurationNamingContext"]?.Value is string configNamingContext &&
                    rootDse.Properties["defaultNamingContext"]?.Value is string defaultNamingContext)
                {
                    using var partitions = new DirectoryEntry($"LDAP://{DomainName}/CN=Partitions,{configNamingContext}");
                    using var searcher = new DirectorySearcher(partitions,
                        $"(nCName={EscapeLdapFilterValue(defaultNamingContext)})",
                        ["nETBIOSName"]);

                    string netbiosName = GetString(searcher.FindOne(), "nETBIOSName");
                    if (netbiosName.Length > 0)
                    {
                        return netbiosName;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error retrieving NetBIOS domain name: " + ex.Message);
            }

            // Fallback: the domain of the logged-on user
            return Environment.UserDomainName;
        }
    }
}

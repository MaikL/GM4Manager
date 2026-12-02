using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GM4ManagerWPF.Helpers
{
    public static class NtfsPermissionHelper
    {
        /// <summary>
        /// Adds an explicit rule for the identity that is inherited by subfolders and files.
        /// </summary>
        public static void AddPermission(string folderPath, string identity, FileSystemRights rights, AccessControlType controlType)
        {
            Debug.WriteLine($"Adding permission for {identity} with rights {rights} and control type {controlType} to {folderPath}");
            var dirInfo = new DirectoryInfo(folderPath);
            var dirSecurity = dirInfo.GetAccessControl();

            dirSecurity.AddAccessRule(new FileSystemAccessRule(
                new NTAccount(identity),
                rights,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                controlType));

            dirInfo.SetAccessControl(dirSecurity);
        }

        /// <summary>
        /// Removes all explicit rules of the identity from the folder. Inherited rules stay.
        /// </summary>
        public static void RemovePermission(string folderPath, string identity)
        {
            var dirInfo = new DirectoryInfo(folderPath);
            var dirSecurity = dirInfo.GetAccessControl();
            dirSecurity.PurgeAccessRules(new NTAccount(identity));
            dirInfo.SetAccessControl(dirSecurity);
        }

        /// <summary>
        /// Stops inheriting from the parent folder. The inherited rules are copied as explicit rules,
        /// so the effective permissions do not change.
        /// </summary>
        public static void DisableInheritance(string folderPath)
        {
            var dirInfo = new DirectoryInfo(folderPath);
            var security = dirInfo.GetAccessControl();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: true);
            dirInfo.SetAccessControl(security);
        }

        /// <summary>
        /// Turns inheritance from the parent back on. Existing explicit rules are kept.
        /// </summary>
        public static void EnableInheritance(string path)
        {
            if (Directory.Exists(path))
            {
                var dirInfo = new DirectoryInfo(path);
                var security = dirInfo.GetAccessControl();
                security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
                dirInfo.SetAccessControl(security);
            }
            else if (File.Exists(path))
            {
                var fileInfo = new FileInfo(path);
                var security = fileInfo.GetAccessControl();
                security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
                fileInfo.SetAccessControl(security);
            }
        }

        /// <summary>
        /// True if the current user may change the permissions of the folder:
        /// as owner or through an allow rule with ChangePermissions for the user or one of their groups.
        /// </summary>
        public static bool CurrentUserCanChangePermissions(string folderPath)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var userSids = new HashSet<SecurityIdentifier>(
                    identity.Groups?.OfType<SecurityIdentifier>() ?? []);
                if (identity.User is not null)
                {
                    userSids.Add(identity.User);
                }

                var acl = new DirectoryInfo(folderPath).GetAccessControl();

                // The owner of an object is always allowed to change its permissions.
                if (acl.GetOwner(typeof(SecurityIdentifier)) is SecurityIdentifier owner && userSids.Contains(owner))
                {
                    return true;
                }

                foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                {
                    if (rule.AccessControlType == AccessControlType.Allow &&
                        rule.FileSystemRights.HasFlag(FileSystemRights.ChangePermissions) &&
                        rule.IdentityReference is SecurityIdentifier sid &&
                        userSids.Contains(sid))
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error checking permission: {ex.Message}");
            }
            return false;
        }
    }
}

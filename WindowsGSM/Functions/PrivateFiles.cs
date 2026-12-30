using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace WindowsGSM.Functions
{
    // The Discord token and the Steam login. In a normal folder every user of the PC can read them,
    // here it's only administrators, Windows itself and whoever runs WindowsGSM.
    // This doesn't keep them from the game servers and their mods, those run under the same account.
    public static class PrivateFiles
    {
        // Returns what didn't work. Never throws, WindowsGSM runs without this too.
        public static List<string> Protect(string wgsmPath)
        {
            string steam = Path.Combine(wgsmPath, "bin", "steamcmd");
            var errors = new List<string>();
            foreach (string path in new[]
            {
                Path.Combine(wgsmPath, "configs", "discordbot"),
                Path.Combine(steam, "userData.txt"),
                Path.Combine(steam, "config") // SteamCMD's saved login
            })
            {
                try
                {
                    if (Directory.Exists(path)) { Protect(new DirectoryInfo(path)); }
                    else if (File.Exists(path)) { Protect(new FileInfo(path)); }
                }
                catch (Exception e)
                {
                    errors.Add($"{path}: {e.Message}");
                }
            }

            return errors;
        }

        private static void Protect(DirectoryInfo folder)
        {
            DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
            if (Limit(security, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)) { folder.SetAccessControl(security); }
        }

        private static void Protect(FileInfo file)
        {
            FileSecurity security = file.GetAccessControl(AccessControlSections.Access);
            if (Limit(security, InheritanceFlags.None)) { file.SetAccessControl(security); }
        }

        private static bool Limit(FileSystemSecurity security, InheritanceFlags inside)
        {
            // Done already. Single accounts that were let in by hand stay, before and after.
            if (security.AreAccessRulesProtected) { return false; }

            security.SetAccessRuleProtection(true, false);
            foreach (WellKnownSidType everybody in new[] { WellKnownSidType.WorldSid, WellKnownSidType.AuthenticatedUserSid, WellKnownSidType.BuiltinUsersSid })
            {
                security.PurgeAccessRules(new SecurityIdentifier(everybody, null));
            }

            using (WindowsIdentity me = WindowsIdentity.GetCurrent())
            {
                foreach (IdentityReference who in new IdentityReference[]
                {
                    new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                    new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                    me.User
                })
                {
                    security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, inside, PropagationFlags.None, AccessControlType.Allow));
                }
            }

            return true;
        }
    }
}

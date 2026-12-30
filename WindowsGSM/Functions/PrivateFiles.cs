using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace WindowsGSM.Functions
{
    // The Discord token, the Steam login, the settings of the servers and the backups, those have the settings in them too.
    // And who did what with the servers: the history and the logs of the Discord bot.
    // In a normal folder every user of the PC can read all that, here it's only administrators, Windows itself
    // and whoever runs WindowsGSM. In the rest of the WindowsGSM folder other users can read but not write,
    // only what's in the folders of the game servers stays as it is.
    // This doesn't keep anything from the game servers and their mods, those run under the same account.
    public static class PrivateFiles
    {
        private static readonly WellKnownSidType[] Everybody =
        {
            WellKnownSidType.WorldSid, WellKnownSidType.AuthenticatedUserSid, WellKnownSidType.BuiltinUsersSid, WellKnownSidType.InteractiveSid
        };

        // Returns what didn't work and what is still open. Never throws, WindowsGSM runs without this too.
        public static List<string> Protect(string wgsmPath)
        {
            var notices = new List<string>();
            string steam = Path.Combine(wgsmPath, "bin", "steamcmd");
            string logs = Path.Combine(wgsmPath, "logs");
            string[] botLogs = new string[0];
            Try(logs, () => botLogs = History.GetBotLogs(logs), notices);
            foreach (string path in new[]
            {
                Path.Combine(wgsmPath, "configs", "discordbot"),
                Path.Combine(steam, "userData.txt"),
                Path.Combine(steam, "config"), // SteamCMD's saved login
                Path.Combine(wgsmPath, "backups"),
                History.GetFolder(logs)
            }.Concat(botLogs))
            {
                Try(path, () => KeepOthersOut(path, notices), notices);
            }

            string servers = Path.Combine(wgsmPath, "servers");
            Try(servers, () =>
            {
                if (!Directory.Exists(servers)) { return; }
                foreach (string server in Directory.GetDirectories(servers).Where(folder => int.TryParse(Path.GetFileName(folder), out _))) { notices.AddRange(ProtectServer(server)); }
            }, notices);

            // WindowsGSM.exe right on a drive: the drive and folders like bin may belong to other programs too
            bool drive = true;
            Try(wgsmPath, () => drive = !Directory.Exists(wgsmPath) || IsDrive(wgsmPath), notices);
            if (drive) { return notices; }

            // The folder itself comes last, because it leaves alone what already has rules of its own
            Try(servers, () => KeepOthersFromWriting(servers, new string[0], notices), notices);
            string[] own = { "bin", "configs", "plugins" };
            Try(wgsmPath, () => KeepOthersFromWriting(wgsmPath, own, notices), notices);
            foreach (string path in own.Select(name => Path.Combine(wgsmPath, name)))
            {
                Try(path, () => KeepOthersFromWriting(path, null, notices), notices);
            }

            return notices;
        }

        // For a file or folder that WindowsGSM has just made
        public static List<string> KeepPrivate(string path)
        {
            var notices = new List<string>();
            Try(path, () => KeepOthersOut(path, notices), notices);
            return notices;
        }

        public static List<string> ProtectServer(string serverFolder)
        {
            var notices = new List<string>();
            Try(serverFolder, () =>
            {
                KeepOthersOut(Path.Combine(serverFolder, "configs"), notices);
                KeepOthersFromWriting(serverFolder, new string[0], notices);
            }, notices);
            return notices;
        }

        private static void Try(string path, Action action, List<string> notices)
        {
            try { action(); }
            catch (Exception e) { notices.Add($"Couldn't set the Windows rights here. Other users of this PC may be able to use it. {path}: {e.Message}"); }
        }

        // The folder a link points to. The rights of the link itself don't help anybody.
        private static T Target<T>(T path) where T : FileSystemInfo
        {
            return (path.Attributes & FileAttributes.ReparsePoint) == 0 ? path : path.ResolveLinkTarget(true) as T ?? path;
        }

        // Also a drive that shows up as a folder
        private static bool IsDrive(string path)
        {
            DirectoryInfo folder = Target(new DirectoryInfo(path));
            if (folder.Parent == null) { return true; }
            if ((folder.Attributes & FileAttributes.ReparsePoint) == 0) { return false; }

            var volume = new StringBuilder(64);
            return GetVolumeName(folder.FullName.TrimEnd('\\') + '\\', volume, volume.Capacity);
        }

        // Only works for a folder that is a drive
        [DllImport("kernel32.dll", EntryPoint = "GetVolumeNameForVolumeMountPointW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumeName(string path, StringBuilder volume, int length);

        // Settings, credentials and backups. Only once: single accounts that were let in by hand stay, before and after.
        private static void KeepOthersOut(string path, List<string> notices)
        {
            if (Directory.Exists(path))
            {
                NoDrive(path);
                DirectoryInfo folder = Target(new DirectoryInfo(path));
                DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
                if (security.AreAccessRulesProtected) { Tell(OthersCan(security, IsReadRule), "read", path, notices); return; }
                Limit(security, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit);
                folder.SetAccessControl(security);
            }
            else if (File.Exists(path))
            {
                FileInfo file = Target(new FileInfo(path));
                FileSecurity security = file.GetAccessControl(AccessControlSections.Access);
                if (security.AreAccessRulesProtected) { Tell(OthersCan(security, IsReadRule), "read", path, notices); return; }
                Limit(security, InheritanceFlags.None);
                file.SetAccessControl(security);
            }
        }

        // For this folder and what's in it. With a list, only the folders on it go along, the others in there keep their rights.
        private static void KeepOthersFromWriting(string path, string[] along, List<string> notices)
        {
            if (!Directory.Exists(path)) { return; }
            NoDrive(path);
            DirectoryInfo folder = Target(new DirectoryInfo(path));
            DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
            if (security.AreAccessRulesProtected) { Tell(OthersCan(security, IsWriteRule), "change", path, notices); return; }

            if (along != null)
            {
                foreach (DirectoryInfo inside in folder.GetDirectories().Where(d => !along.Contains(d.Name, StringComparer.OrdinalIgnoreCase))) { KeepRights(inside); }
            }

            security.SetSecurityDescriptorBinaryForm(Bytes(OwnRules(security, true)), AccessControlSections.Access);
            folder.SetAccessControl(security);
        }

        // A restore makes the folders of a server new. They get the rights the old ones had, before the first file is in them.
        // Folders without rules of their own don't need that, those come from the folder above.
        public static void TakeOver(string oldFolder, string newFolder)
        {
            try
            {
                DirectorySecurity old = new DirectoryInfo(oldFolder).GetAccessControl(AccessControlSections.Access);
                if (!old.AreAccessRulesProtected) { return; }
                var security = new DirectorySecurity();
                security.SetSecurityDescriptorBinaryForm(old.GetSecurityDescriptorBinaryForm(), AccessControlSections.Access);
                Directory.CreateDirectory(newFolder).SetAccessControl(security);
            }
            catch { } // ProtectServer runs after a restore too
        }

        private static void NoDrive(string path)
        {
            if (IsDrive(path)) { throw new IOException("This is a whole drive, WindowsGSM doesn't change the rights of those."); }
        }

        // Somebody separated this folder from the one above by hand. That stays, but it shouldn't go unnoticed.
        private static void Tell(bool open, string what, string path, List<string> notices)
        {
            if (open) { notices.Add($"Other users of this PC can {what} this. Its rights were set by hand, so WindowsGSM leaves them alone. {path}"); }
        }

        private const int Reading = (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize);
        private const int GenericReading = unchecked((int)0xA0000000), GenericAll = 0x10000000; // Drives use these in their rules

        private static bool IsWriteRule(GenericAce ace)
        {
            return ace is CommonAce rule && rule.AceQualifier == AceQualifier.AccessAllowed && (rule.AccessMask & ~(Reading | GenericReading)) != 0
                && Everybody.Any(who => rule.SecurityIdentifier.IsWellKnown(who));
        }

        private static bool IsReadRule(GenericAce ace)
        {
            return ace is CommonAce rule && rule.AceQualifier == AceQualifier.AccessAllowed && (rule.AccessMask & ((int)FileSystemRights.ReadData | GenericReading | GenericAll)) != 0
                && Everybody.Any(who => rule.SecurityIdentifier.IsWellKnown(who));
        }

        private static bool OthersCan(FileSystemSecurity security, Func<GenericAce, bool> rule)
        {
            return new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0).DiscretionaryAcl?.Cast<GenericAce>().Any(rule) == true;
        }

        // The same rules in the same order, but no longer the ones of the folder above.
        // With closed, others can only read, and the accounts that need it get in.
        private static RawSecurityDescriptor OwnRules(DirectorySecurity security, bool closed)
        {
            var raw = new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0);
            var rules = new List<GenericAce>();
            int forbidden = 0; // The rules that forbid something for this very folder are the first ones
            foreach (GenericAce ace in raw.DiscretionaryAcl)
            {
                if (forbidden == rules.Count && !ace.IsInherited && (ace as QualifiedAce)?.AceQualifier == AceQualifier.AccessDenied) { forbidden++; }
                ace.AceFlags &= ~AceFlags.Inherited;
                if (closed && IsWriteRule(ace))
                {
                    var rule = (CommonAce)ace;
                    rule.AccessMask = (rule.AccessMask & (GenericReading | GenericAll)) != 0 ? Reading : rule.AccessMask & Reading;
                    if ((rule.AccessMask & ~(int)FileSystemRights.Synchronize) == 0) { continue; }
                }

                rules.Add(ace);
            }

            if (closed)
            {
                foreach (SecurityIdentifier who in Allowed())
                {
                    var full = new CommonAce(AceFlags.ContainerInherit | AceFlags.ObjectInherit, AceQualifier.AccessAllowed, (int)FileSystemRights.FullControl, who, false, null);
                    if (!rules.Contains(full)) { rules.Insert(forbidden, full); }
                }
            }

            var acl = new RawAcl(raw.DiscretionaryAcl.Revision, rules.Count);
            foreach (GenericAce ace in rules) { acl.InsertAce(acl.Count, ace); }
            raw.DiscretionaryAcl = acl;
            raw.SetFlags((raw.ControlFlags | ControlFlags.DiscretionaryAclProtected) & ~ControlFlags.DiscretionaryAclAutoInherited);
            return raw;
        }

        private static byte[] Bytes(RawSecurityDescriptor raw)
        {
            var bytes = new byte[raw.BinaryLength];
            raw.GetBinaryForm(bytes, 0);
            return bytes;
        }

        // SetAccessControl would go through every single file for that, with a few hundred thousand of them in a game server.
        // Nothing changes for them, so only the folder itself is written.
        private static void KeepRights(DirectoryInfo folder)
        {
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) { return; }

            DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
            if (security.AreAccessRulesProtected) { return; }

            const uint dacl = 0x00000004, protectedDacl = 0x80000000;
            if (!SetFileSecurity(folder.FullName, dacl | protectedDacl, Bytes(OwnRules(security, false))))
            {
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        [DllImport("advapi32.dll", EntryPoint = "SetFileSecurityW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetFileSecurity(string path, uint parts, byte[] descriptor);

        private static void Limit(FileSystemSecurity security, InheritanceFlags inside)
        {
            security.SetAccessRuleProtection(true, false);
            foreach (WellKnownSidType everybody in Everybody)
            {
                security.PurgeAccessRules(new SecurityIdentifier(everybody, null));
            }

            foreach (SecurityIdentifier who in Allowed())
            {
                security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, inside, PropagationFlags.None, AccessControlType.Allow));
            }
        }

        private static SecurityIdentifier[] Allowed()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent())
            {
                return new[]
                {
                    new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                    new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                    me.User
                };
            }
        }
    }
}

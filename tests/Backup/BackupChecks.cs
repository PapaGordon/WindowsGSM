// Backup and restore with real files in a temp folder, including everything that can go wrong halfway.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using WindowsGSM.Functions;

static class BackupChecks
{
    static readonly string Root = Path.Combine(Path.GetTempPath(), "wgsm-backup-checks-" + Guid.NewGuid().ToString("N"));
    static readonly string Server = Path.Combine(Root, "servers", "1");
    static readonly string Files = Path.Combine(Server, "serverfiles");
    static readonly string Backups = Path.Combine(Root, "backups", "1");
    static readonly string Marker = Path.Combine(Root, "restore-1.txt");
    static int failed;

    static int Main(string[] args)
    {
        // The one that gets killed, see KilledHalfway
        if (args.Length == 3) return ServerBackup.Restore(args[0], args[1], args[2]).Success ? 0 : 1;

        try
        {
            Run("Folder: files, dates and empty folders come back", FolderRoundTrip);
            Run("Files added after the backup are gone after the restore", ExtraFilesGone);
            Run("Several folders and a single file", SeveralLocations);
            Run("Single file that is still there", SingleFileExists);
            Run("Folder with only one file stays a folder", OneFileFolder);
            Run("Failed backup keeps the older ones", FailedBackupKeepsOld);
            Run("Only the newest backups stay", KeepsMaximum);
            Run("Two backups within the same second", SameSecond);
            Run("The note about a restore is open somewhere", MarkerInUse);
            Run("A second restore that fails doesn't hide the interrupted one", SecondRestoreFails);
            Run("Other servers' backups stay", OtherServers);
            Run("Missing folder is reported and never emptied by a restore", MissingFolder);
            Run("Nothing found means no backup", NothingFound);
            Run("Backup folder inside the saved folder", BackupsInside);
            Run("Damaged archive changes nothing", DamagedArchive);
            Run("Error halfway puts everything back", ErrorHalfway);
            Run("Killed halfway: the next start knows and says where the old files are", KilledHalfway);
            Run("Archive with a path outside the folder is refused", OutsidePath);
            Run("Old archive with an empty entry leaves the folder alone", OldEmptyEntry);
            Run("Whole server folder", WholeServer);
            Run("Read-only files can be replaced", ReadOnly);
            Run("Open log file can be backed up", OpenFile);
            Run("Link to a parent folder does not loop", LinkLoop);
            Run("Server folder behind a link stays behind the link", LinkedFolder);
            Run("Link inside the server folder stays a link, the restore goes behind it", LinkInside);
            Run("Saves that a game keeps outside the server folder", SavesOutside);
            if (OperatingSystem.IsWindows()) Run("Restore keeps the rights of the folders", RightsStay);
            if (OperatingSystem.IsWindows()) Run("Folder in use: restore changes nothing", FolderInUse);
        }
        finally
        {
            try { Clean(); } catch { }
        }

        Console.WriteLine(failed == 0 ? "All checks passed" : failed + " checks failed");
        return failed == 0 ? 0 : 1;
    }

    static void Run(string name, Action check)
    {
        Clean();
        Directory.CreateDirectory(Files);
        try
        {
            check();
            Console.WriteLine("PASS " + name);
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine($"FAIL {name}: {e.Message}");
        }
    }

    static void FolderRoundTrip()
    {
        string world = Write("serverfiles/world/level.dat", "first");
        File.SetLastWriteTime(world, new DateTime(2026, 5, 4, 3, 2, 0));
        Write("serverfiles/Ümläut & (1).txt", "names");
        Directory.CreateDirectory(Path.Combine(Files, "empty", "deeper"));
        Backup(Files);
        File.WriteAllText(world, "second");
        Directory.Delete(Path.Combine(Files, "empty"), true);
        Restore();
        Equal("first", File.ReadAllText(world));
        Equal(new DateTime(2026, 5, 4, 3, 2, 0), File.GetLastWriteTime(world));
        Equal("names", File.ReadAllText(Path.Combine(Files, "Ümläut & (1).txt")));
        True(Directory.Exists(Path.Combine(Files, "empty", "deeper")), "empty folder is missing");
        NoLeftovers();
    }

    static void ExtraFilesGone()
    {
        Write("serverfiles/a.txt", "a");
        Backup(Files);
        string extra = Write("serverfiles/new/b.txt", "b");
        Restore();
        True(!File.Exists(extra), "the new file is still there");
        NoLeftovers();
    }

    static void SeveralLocations()
    {
        string a = Write("serverfiles/a.txt", "a"), saves = Write("saves/s.txt", "s"), ini = Write("other/settings.ini", "i");
        Backup(Files, Path.Combine(Server, "saves"), ini);
        File.WriteAllText(a, "x"); File.WriteAllText(saves, "x"); File.Delete(ini);
        string neighbor = Write("other/neighbor.txt", "n");
        Restore();
        Equal("a", File.ReadAllText(a)); Equal("s", File.ReadAllText(saves)); Equal("i", File.ReadAllText(ini));
        Equal("n", File.ReadAllText(neighbor));
        NoLeftovers();
    }

    static void SingleFileExists()
    {
        string ini = Write("other/settings.ini", "old"), neighbor = Write("other/neighbor.txt", "n");
        Backup(ini);
        File.WriteAllText(ini, "new"); File.WriteAllText(neighbor, "changed");
        Restore();
        True(File.Exists(ini), "the file is missing or a folder");
        Equal("old", File.ReadAllText(ini)); Equal("changed", File.ReadAllText(neighbor));
        NoLeftovers();
    }

    static void OneFileFolder()
    {
        string file = Write("saves/saves", "s");
        Backup(Path.Combine(Server, "saves"));
        File.WriteAllText(file, "x");
        Restore();
        Equal("s", File.ReadAllText(file));
    }

    static void FailedBackupKeepsOld()
    {
        Write("serverfiles/a.txt", "a");
        string first = Backup(Files);
        Directory.Delete(Files, true);
        var result = ServerBackup.Create("1", Server, Backups, new[] { Files }, 1);
        True(!result.Success, "the backup should have failed");
        True(File.Exists(first), "the old backup is gone");
        Equal(1, Directory.GetFileSystemEntries(Backups).Length);
    }

    static void KeepsMaximum()
    {
        Write("serverfiles/a.txt", "a");
        for (int i = 1; i <= 4; i++)
        {
            string old = Path.Combine(Backups, $"WGSM-Backup-Server-1-2026010{i}000000.zip");
            Directory.CreateDirectory(Backups);
            File.WriteAllText(old, "old");
            File.SetLastWriteTime(old, new DateTime(2026, 1, i));
        }

        Backup(Files);
        var names = ServerBackup.GetBackups(Backups, "1").Select(f => f.Name).ToList();
        Equal(3, names.Count);
        True(names[1].Contains("20260104") && names[2].Contains("20260103"), "wrong backups were kept: " + string.Join(", ", names));
    }

    static void SameSecond()
    {
        for (int i = 0; i < 4; i++) { True(ServerBackup.Create("1", Server, Backups, new[] { Files }, 9).Success, "backup " + i + " failed"); }
        True(Directory.GetFiles(Backups, "*.zip").Length == 4, "one is missing");
    }

    static void OtherServers()
    {
        Write("serverfiles/a.txt", "a");
        string other = Path.Combine(Backups, "WGSM-Backup-Server-11-20260101000000.zip"), own = Path.Combine(Backups, "my-world.zip");
        Directory.CreateDirectory(Backups);
        File.WriteAllText(other, "x"); File.WriteAllText(own, "x");
        True(ServerBackup.Create("1", Server, Backups, new[] { Files }, 1).Success, "backup failed");
        System.Threading.Thread.Sleep(1100);
        True(ServerBackup.Create("1", Server, Backups, new[] { Files }, 1).Success, "backup failed");
        True(File.Exists(other) && File.Exists(own), "a file of someone else was deleted");
        Equal(1, ServerBackup.GetBackups(Backups, "1").Count);
    }

    static void MissingFolder()
    {
        Write("serverfiles/a.txt", "a");
        string later = Path.Combine(Server, "saves");
        var result = ServerBackup.Create("1", Server, Backups, new[] { Files, later }, 3);
        True(result.Success && result.Notices.Count == 1, "the missing folder was not reported");
        string save = Write("saves/s.txt", "s");
        Restore();
        Equal("s", File.ReadAllText(save));
    }

    static void NothingFound()
    {
        var result = ServerBackup.Create("1", Server, Backups, new[] { Path.Combine(Root, "nope") }, 3);
        True(!result.Success, "an empty backup counted as a success");
        Equal(0, Directory.GetFileSystemEntries(Backups).Length);
    }

    static void BackupsInside()
    {
        string inside = Path.Combine(Files, "backups"), a = Write("serverfiles/a.txt", "a");
        for (int i = 0; i < 2; i++)
        {
            True(ServerBackup.Create("1", Server, inside, new[] { Files }, 3).Success, "backup failed");
            System.Threading.Thread.Sleep(1100);
        }

        FileInfo newest = ServerBackup.GetBackups(inside, "1")[0];
        using (var zip = ZipFile.OpenRead(newest.FullName)) True(!zip.Entries.Any(e => e.Name.EndsWith(".zip")), "backups contain backups");
        File.WriteAllText(a, "x");
        True(!ServerBackup.Restore(newest.FullName, Server, Marker).Success, "the restore would have deleted the backups");
        True(File.Exists(newest.FullName) && File.ReadAllText(a) == "x", "something was changed");
    }

    static void DamagedArchive()
    {
        string a = Write("serverfiles/a.txt", "a");
        string zip = Backup(Files);
        using (var stream = File.OpenWrite(zip)) stream.SetLength(stream.Length / 2);
        True(!ServerBackup.Restore(zip, Server, Marker).Success, "a damaged archive was accepted");
        Equal("a", File.ReadAllText(a));
        NoLeftovers();
    }

    static void ErrorHalfway()
    {
        string a = Write("serverfiles/a.txt", "a"), s = Write("saves/s.txt", new string('s', 200000)), ini = Write("other/x.ini", "i");
        string zip = Backup(ini, Files, Path.Combine(Server, "saves"));

        // Break the content of the last entry, so the error only shows after the other folders are already restored
        byte[] bytes = File.ReadAllBytes(zip);
        byte[] name = System.Text.Encoding.UTF8.GetBytes("save_2/s.txt");
        int at = Enumerable.Range(0, bytes.Length - name.Length).First(i => bytes.AsSpan(i, name.Length).SequenceEqual(name));
        for (int i = 0; i < 60; i++) bytes[at + name.Length + 5 + i] ^= 0xA5;
        File.WriteAllBytes(zip, bytes);

        File.WriteAllText(a, "now"); File.WriteAllText(s, "now"); File.WriteAllText(ini, "now");
        string extra = Write("serverfiles/new/b.txt", "b");
        var result = ServerBackup.Restore(zip, Server, Marker);
        True(!result.Success, "the broken entry was accepted");
        Equal("now", File.ReadAllText(a)); Equal("now", File.ReadAllText(s)); Equal("now", File.ReadAllText(ini)); Equal("b", File.ReadAllText(extra));
        NoLeftovers();
    }

    static void KilledHalfway()
    {
        string a = Write("serverfiles/a.txt", "a");
        for (int i = 0; i < 4000; i++) Write($"serverfiles/many/{i}.txt", "x");
        string zip = Backup(Files);
        File.WriteAllText(a, "now");
        Equal(null, ServerBackup.GetInterruptedRestore(Marker));

        var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        foreach (string arg in new[] { zip, Server, Marker }) start.ArgumentList.Add(arg);
        using (var p = System.Diagnostics.Process.Start(start))
        {
            while (!p.HasExited && !(Directory.Exists(Path.Combine(Files, "many")) && Directory.EnumerateFileSystemEntries(Path.Combine(Files, "..")).Any(f => f.Contains("before-restore")))) System.Threading.Thread.Sleep(1);
            p.Kill();
            p.WaitForExit();
        }

        string old = Directory.GetDirectories(Server).Single(f => f.Contains("before-restore")), text = ServerBackup.GetInterruptedRestore(Marker);
        True(text != null && text.Contains(Path.GetFileName(zip)) && text.Contains($"{old} (was {Files})"), "it says: " + text);
        Equal("now", File.ReadAllText(Path.Combine(old, "a.txt")));

        // Once more, all the way
        Directory.Delete(old, true);
        Restore();
        Equal(null, ServerBackup.GetInterruptedRestore(Marker));
        Equal("a", File.ReadAllText(a));
    }

    static void OutsidePath()
    {
        string a = Write("serverfiles/a.txt", "a"), zip = NewArchive(("backup_manifest.txt", $"0|{Files}\r\n"), ("save_0/../../../evil.txt", "x"));
        True(!ServerBackup.Restore(zip, Server, Marker).Success, "the path was accepted");
        True(!Directory.GetFiles(Root, "evil.txt", SearchOption.AllDirectories).Any(), "a file was written outside");
        Equal("a", File.ReadAllText(a));
        NoLeftovers();
    }

    static void OldEmptyEntry()
    {
        string a = Write("serverfiles/a.txt", "a"), s = Write("saves/s.txt", "s");
        string zip = NewArchive(("backup_manifest.txt", $"0|{Files}\r\n1|{Path.Combine(Server, "saves")}\r\n"), ("save_0/a.txt", "old"), ("save_1/", null));
        var result = ServerBackup.Restore(zip, Server, Marker);
        True(result.Success, result.Error);
        Equal("old", File.ReadAllText(a)); Equal("s", File.ReadAllText(s));
        Equal(1, result.Notices.Count);
    }

    static void WholeServer()
    {
        string a = Write("serverfiles/a.txt", "a"), cfg = Write("configs/WindowsGSM.cfg", "c");
        True(ServerBackup.Create("1", Server, Backups, new string[0], 3).Success, "backup failed");
        File.WriteAllText(a, "x"); File.Delete(cfg);
        Restore();
        Equal("a", File.ReadAllText(a)); Equal("c", File.ReadAllText(cfg));
        NoLeftovers();
    }

    // Settings stay closed, game files stay as open as they were, also with the backup of the whole server folder
    static void RightsStay()
    {
        string a = Write("serverfiles/a.txt", "a"), cfg = Write("configs/WindowsGSM.cfg", "c");
        var open = new DirectoryInfo(Files).GetAccessControl(AccessControlSections.Access);
        open.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(Files).SetAccessControl(open);
        Equal("", string.Join("; ", PrivateFiles.ProtectServer(Server)));
        string[] paths = { Server, Files, a, Path.GetDirectoryName(cfg), cfg };
        // Who may do what. Windows sometimes writes the same rights down in another way.
        string Rights() => string.Join("\n", paths.Select(p =>
        {
            FileSystemSecurity rights = Directory.Exists(p) ? new DirectoryInfo(p).GetAccessControl(AccessControlSections.Access) : new FileInfo(p).GetAccessControl(AccessControlSections.Access);
            return $"{Path.GetFileName(p)} own rules {rights.AreAccessRulesProtected}: " + string.Join(", ", rights.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .GroupBy(rule => $"{rule.AccessControlType} {rule.IdentityReference.Value} {rule.InheritanceFlags} {rule.PropagationFlags}").OrderBy(rules => rules.Key).Select(rules => $"{rules.Key} {rules.Aggregate(0, (sum, rule) => sum | (int)rule.FileSystemRights):X}"));
        }));
        string before = Rights();
        True(ServerBackup.Create("1", Server, Backups, new string[0], 3).Success, "backup failed");
        Restore();
        Equal(before, Rights());
        System.Threading.Thread.Sleep(1100); // The name of a backup goes by the second
        Backup(Files);
        Restore();
        Equal(before, Rights());
        NoLeftovers();
    }

    static void ReadOnly()
    {
        string a = Write("serverfiles/deep/a.txt", "a");
        Backup(Files);
        File.WriteAllText(a, "x");
        new FileInfo(a).IsReadOnly = true;
        Restore();
        Equal("a", File.ReadAllText(a));
        NoLeftovers();
    }

    static void OpenFile()
    {
        string log = Write("serverfiles/server.log", "log");
        using (new FileStream(log, FileMode.Open, FileAccess.Write, FileShare.Read)) Backup(Files);
    }

    static void LinkLoop()
    {
        Write("serverfiles/a.txt", "a");
        try { Directory.CreateSymbolicLink(Path.Combine(Files, "loop"), Files); }
        catch (IOException) { return; } // Windows without the right to create links
        Backup(Files);
    }

    static void LinkedFolder()
    {
        string real = Path.Combine(Root, "other-drive", "1");
        Directory.CreateDirectory(real);
        string link = Path.Combine(Server, "linked");
        try { Directory.CreateSymbolicLink(link, real); }
        catch (IOException) { return; }
        File.WriteAllText(Path.Combine(real, "a.txt"), "a");
        Backup(link);
        File.WriteAllText(Path.Combine(real, "a.txt"), "x");
        Restore();
        Equal("a", File.ReadAllText(Path.Combine(real, "a.txt")));
        True(new DirectoryInfo(link).LinkTarget != null, "the link is gone");
    }

    static void LinkInside()
    {
        string real = Path.Combine(Root, "other-drive", "world");
        Directory.CreateDirectory(real);
        Write("serverfiles/server.txt", "a");
        string link = Path.Combine(Files, "saves", "world");
        Directory.CreateDirectory(Path.GetDirectoryName(link));
        try { Directory.CreateSymbolicLink(link, real); }
        catch (IOException) { return; }
        File.WriteAllText(Path.Combine(real, "level.dat"), "first");
        Backup(Files);

        File.WriteAllText(Path.Combine(real, "level.dat"), "second");
        File.WriteAllText(Path.Combine(real, "later.dat"), "later");
        Restore();
        True(new DirectoryInfo(link).LinkTarget != null, "the link became a normal folder");
        Equal("first", File.ReadAllText(Path.Combine(real, "level.dat")));
        True(!File.Exists(Path.Combine(real, "later.dat")), "a file added after the backup is still behind the link");
        Equal("a", File.ReadAllText(Path.Combine(Files, "server.txt")));
        NoLeftovers();

        // An error halfway puts the link and what is behind it back
        File.WriteAllText(Path.Combine(real, "level.dat"), "third");
        string zip = ServerBackup.GetBackups(Backups, "1")[0].FullName;
        byte[] bytes = File.ReadAllBytes(zip);
        byte[] name = System.Text.Encoding.UTF8.GetBytes("server.txt");
        int at = Enumerable.Range(0, bytes.Length - name.Length).First(i => bytes.AsSpan(i, name.Length).SequenceEqual(name));
        bytes[at + name.Length] ^= 0xA5;
        File.WriteAllBytes(zip, bytes);
        True(!ServerBackup.Restore(zip, Server, Marker).Success, "the broken entry was accepted");
        True(new DirectoryInfo(link).LinkTarget != null, "the link is gone after a failed restore");
        Equal("third", File.ReadAllText(Path.Combine(real, "level.dat")));
        NoLeftovers();
    }

    // Stands in for a game class or a plugin
    class GameWithSaves
    {
        public string[] Folders;
        public string[] GetSaveFolders() { return Folders; }
    }

    static void SavesOutside()
    {
        string profile = Path.Combine(Root, "profile", "saves"), missing = Path.Combine(Root, "profile", "not-there"), zomboid = Path.Combine(Server, "Zomboid");
        string world = Path.Combine(profile, "world.db");
        Directory.CreateDirectory(profile); Directory.CreateDirectory(zomboid);
        File.WriteAllText(world, "first"); File.WriteAllText(Path.Combine(zomboid, "map.bin"), "map");
        Write("serverfiles/server.txt", "a");

        var named = SaveFolders.Get(new GameWithSaves { Folders = new[] { profile + Path.DirectorySeparatorChar, missing, zomboid, null, profile } });
        Equal(profile + "|" + zomboid, string.Join("|", named));
        Equal(0, SaveFolders.Get(new object()).Count);
        Equal(0, SaveFolders.Get(null).Count);

        // Default config: the folder outside is added, the one that is already in it is not
        var added = new System.Collections.Generic.List<string>();
        var locations = SaveFolders.Combine(new[] { Files, zomboid }, Server, named, added);
        Equal(Files + "|" + zomboid + "|" + profile, string.Join("|", locations));
        Equal(profile, string.Join("|", added));

        // A config that was changed by hand counts as it is
        added.Clear();
        Equal(1, SaveFolders.Combine(new[] { Path.Combine(Files, "world") }, Server, named, added).Count);
        Equal(1, SaveFolders.Combine(new[] { Path.Combine(Root, "elsewhere") }, Server, named, added).Count);
        Equal(0, added.Count);

        Equal("D:\\My Saves", SaveFolders.GetParameter("-batchmode -savefolderpath \"D:\\My Saves\" -x", "savefolderpath"));
        Equal("saves", SaveFolders.GetParameter("-savefolderpath=saves", "savefolderpath"));
        Equal(null, SaveFolders.GetParameter("-nosavefolderpath x", "savefolderpath"));

        // The backup takes the folder along and the restore puts it back there
        var backup = ServerBackup.Create("1", Server, Backups, locations, 3);
        True(backup.Success, "backup failed: " + backup.Error);
        File.WriteAllText(world, "second");
        // Before the restore: which folders outside it replaces, and whether another server keeps its saves there
        var targets = ServerBackup.OutsideTargets(ServerBackup.GetBackups(Backups, "1")[0].FullName, Server);
        Equal(profile, string.Join("|", targets));
        Equal(profile, SaveFolders.FirstShared(targets, new[] { Path.Combine(Root, "elsewhere"), profile.ToUpperInvariant() + Path.DirectorySeparatorChar }));
        Equal(profile, SaveFolders.FirstShared(targets, new[] { Path.Combine(profile, "slot1") }));
        Equal(profile, SaveFolders.FirstShared(targets, new[] { Path.Combine(Root, "profile") }));
        Equal(null, SaveFolders.FirstShared(targets, new[] { profile + "2", Path.Combine(Root, "elsewhere") }));
        Equal(null, SaveFolders.FirstShared(targets, new string[0]));

        var restore = ServerBackup.Restore(ServerBackup.GetBackups(Backups, "1")[0].FullName, Server, Marker);
        True(restore.Success, "restore failed: " + restore.Error);
        Equal("first", File.ReadAllText(world));
        Equal("Restored outside the server folder as well: " + profile, string.Join("|", restore.Notices));
        NoLeftovers();
    }

    static void FolderInUse()
    {
        string a = Write("serverfiles/a.txt", "a"), b = Write("serverfiles/b.txt", "b"), ini = Write("other/x.ini", "i");
        string zip = Backup(ini, Files);
        File.WriteAllText(a, "now"); File.WriteAllText(ini, "now");
        using (new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            True(!ServerBackup.Restore(zip, Server, Marker).Success, "the restore should have failed");
        }

        Equal("now", File.ReadAllText(a)); Equal("b", File.ReadAllText(b)); Equal("now", File.ReadAllText(ini));
        NoLeftovers();
    }

    static string Backup(params string[] locations)
    {
        var result = ServerBackup.Create("1", Server, Backups, locations, 3);
        True(result.Success, "backup failed: " + result.Error);
        return ServerBackup.GetBackups(Backups, "1")[0].FullName;
    }

    static void Restore()
    {
        var result = ServerBackup.Restore(ServerBackup.GetBackups(Backups, "1")[0].FullName, Server, Marker);
        True(result.Success, "restore failed: " + result.Error);
    }

    static string NewArchive(params (string Name, string Text)[] entries)
    {
        Directory.CreateDirectory(Backups);
        string file = Path.Combine(Backups, "WGSM-Backup-Server-1-20260101000000.zip");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            foreach (var entry in entries)
            {
                using (var stream = zip.CreateEntry(entry.Name).Open())
                {
                    if (entry.Text != null) stream.Write(System.Text.Encoding.UTF8.GetBytes(entry.Text));
                }
            }
        }

        return file;
    }

    static string Write(string name, string text)
    {
        string path = Path.Combine(Server, name.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
        return path;
    }

    static void MarkerInUse()
    {
        var result = new ServerBackup.Result();
        string folder = Path.Combine(Root, "a folder"); // Can't be deleted like a file, on any system
        Directory.CreateDirectory(folder);
        ServerBackup.DeleteMarker(folder, result);
        True(result.Success && result.Notices.Count == 1 && result.Notices[0].Contains(folder), "nobody hears of it");

        var scanner = new FileStream(Marker, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        System.Threading.Tasks.Task.Delay(300).ContinueWith(_ => scanner.Dispose());
        ServerBackup.DeleteMarker(Marker, result);
        True(!File.Exists(Marker) && result.Notices.Count == 1, "it doesn't wait for a virus scanner");

        // Nobody knows if a restore was cut off, so better leave the server off
        File.WriteAllLines(Marker, new[] { "first.zip" });
        using (new FileStream(Marker, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) True(ServerBackup.GetInterruptedRestore(Marker) != null, "a locked note counts as none");
        File.Delete(Marker);

        // Linux deletes open files
        if (!OperatingSystem.IsWindows()) return;
        string a = Write("serverfiles/a.txt", "a"), zip = Backup(Files), broken = Broken();
        foreach (string backup in new[] { zip, broken })
        {
            File.WriteAllText(Marker, "");
            using (new FileStream(Marker, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                result = ServerBackup.Restore(backup, Server, Marker);
                Equal(backup == zip, result.Success);
                True(backup == broken || result.Notices.Count(n => n.Contains(Marker)) == 1, "a restore keeps quiet about it");
            }
            File.Delete(Marker);
        }
    }

    // Fails halfway, one of its paths is outside of the folder
    static string Broken()
    {
        string file = Path.Combine(Root, "broken.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (string name in new[] { "good.txt", "../outside.txt" })
                using (var text = new StreamWriter(zip.CreateEntry(name).Open())) text.Write("x");
        }
        return file;
    }

    static void SecondRestoreFails()
    {
        string a = Write("serverfiles/a.txt", "half"), old = Path.Combine(Root, "old-files"), empty = Path.Combine(Root, "empty.zip"), broken = Broken();
        Directory.CreateDirectory(old);
        using (System.IO.Compression.ZipFile.Open(empty, System.IO.Compression.ZipArchiveMode.Create)) { }
        string[] first = { "first.zip", $"{Files}|{old}" };
        foreach (string zip in new[] { empty, broken })
        {
            File.WriteAllLines(Marker, first);
            True(!ServerBackup.Restore(zip, Server, Marker).Success, "the restore should have failed");
            Equal("half", File.ReadAllText(a));
            True(File.ReadAllLines(Marker).SequenceEqual(first), "after " + Path.GetFileName(zip) + " nobody knows about the first one");
        }
        File.Delete(Marker);
        NoLeftovers();
    }

    static void NoLeftovers()
    {
        var left = Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories).Where(p => p.Contains("before-restore") || p.EndsWith(".part") || p == Marker).ToList();
        True(left.Count == 0, "left behind: " + string.Join(", ", left));
    }

    static void Clean()
    {
        if (!Directory.Exists(Root)) return;
        foreach (var file in new DirectoryInfo(Root).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })) file.IsReadOnly = false;
        Directory.Delete(Root, true);
    }

    static void True(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}");
    }
}

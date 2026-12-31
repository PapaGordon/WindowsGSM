using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace WindowsGSM.Functions
{
    // Writes and restores the backup archives of a server.
    // A backup only counts once it's complete. A restore replaces everything or changes nothing.
    static class ServerBackup
    {
        public class Result
        {
            public string Error;
            public readonly List<string> Notices = new List<string>();
            public bool Success => string.IsNullOrEmpty(Error);
        }

        private const string ManifestName = "backup_manifest.txt";
        private const string UnfinishedExtension = ".part";

        private static string GetNamePrefix(string serverId) => $"WGSM-Backup-Server-{serverId}-";

        // newest first
        public static List<FileInfo> GetBackups(string backupLocation, string serverId)
        {
            if (!Directory.Exists(backupLocation)) return new List<FileInfo>();
            return new DirectoryInfo(backupLocation).GetFiles("*.zip")
                .Where(f => f.Name.Contains(GetNamePrefix(serverId)) && f.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTime)
                .ToList();
        }

        // Writes a new backup, then removes the oldest ones. No locations = the whole server folder.
        public static Result Create(string serverId, string serverFolder, string backupLocation, IReadOnlyList<string> locations, int maximumBackups)
        {
            var result = new Result();
            string unfinished = null;
            try
            {
                Directory.CreateDirectory(backupLocation);
                string backupFolder = Path.GetFullPath(backupLocation);
                foreach (string left in Directory.GetFiles(backupFolder, GetNamePrefix(serverId) + "*.zip" + UnfinishedExtension))
                {
                    TryDelete(left);
                }

                // Two within one second would get the same name
                DateTime time = DateTime.Now;
                string zipFile;
                while (File.Exists(zipFile = Path.Combine(backupFolder, GetNamePrefix(serverId) + time.ToString("yyyyMMddHHmmss") + ".zip"))) { time = time.AddSeconds(1); }

                string part = zipFile + UnfinishedExtension;
                unfinished = part;
                using (var stream = new FileStream(part, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    if (locations == null || locations.Count == 0)
                    {
                        AddFolder(zip, serverFolder, string.Empty, backupFolder, result);
                    }
                    else
                    {
                        AddLocations(zip, locations, backupFolder, result);
                    }
                }

                File.Move(part, zipFile);
                unfinished = null;

                // Only now, so a failed backup never costs an older one
                foreach (FileInfo old in GetBackups(backupFolder, serverId)
                    .Where(f => !string.Equals(f.FullName, zipFile, StringComparison.OrdinalIgnoreCase))
                    .Skip(Math.Max(1, maximumBackups) - 1))
                {
                    TryDelete(old.FullName);
                }
            }
            catch (Exception e)
            {
                result.Error = e.Message;
                if (unfinished != null) TryDelete(unfinished);
            }

            return result;
        }

        private static void AddLocations(ZipArchive zip, IReadOnlyList<string> locations, string backupFolder, Result result)
        {
            var manifest = new List<string>();
            for (int i = 0; i < locations.Count; i++)
            {
                string location = Environment.ExpandEnvironmentVariables(locations[i] ?? string.Empty).Trim();
                if (location.Length == 0) continue;

                if (Directory.Exists(location))
                {
                    AddFolder(zip, location, $"save_{i}/", backupFolder, result);
                }
                else if (File.Exists(location))
                {
                    AddFile(zip, location, $"save_{i}/{Path.GetFileName(location)}");
                }
                else
                {
                    result.Notices.Add($"This path from the backup config does not exist, so it is not in the backup: {location}");
                    continue;
                }

                manifest.Add($"{i}|{location}");
            }

            if (manifest.Count == 0)
            {
                throw new IOException("None of the paths under saveslocation in the backup config exist, so there is nothing to back up. Open the config with Browse > Server backups > Backup configs.");
            }

            using (var writer = new StreamWriter(zip.CreateEntry(ManifestName).Open()))
            {
                manifest.ForEach(line => writer.WriteLine(line));
            }
        }

        private static void AddFolder(ZipArchive zip, string folder, string prefix, string backupFolder, Result result)
        {
            // the backups themselves would make every new backup bigger than the last
            if (IsInside(backupFolder, folder) && IsInside(folder, backupFolder))
            {
                result.Notices.Add($"The backup folder itself is not in the backup: {backupFolder}");
                return;
            }

            var directory = new DirectoryInfo(folder);
            bool empty = true;
            foreach (FileInfo file in directory.GetFiles())
            {
                AddFile(zip, file.FullName, prefix + file.Name);
                empty = false;
            }

            foreach (DirectoryInfo sub in directory.GetDirectories())
            {
                if (sub.LinkTarget != null)
                {
                    // a link to nowhere has nothing to save, one to its own parent folder would never end
                    string linkTarget = sub.ResolveLinkTarget(true).FullName;
                    if (!Directory.Exists(linkTarget) || IsInside(sub.FullName, linkTarget)) continue;
                }

                AddFolder(zip, sub.FullName, prefix + sub.Name + "/", backupFolder, result);
                empty = false;
            }

            if (empty && prefix.Length > 0) zip.CreateEntry(prefix);
        }

        private static void AddFile(ZipArchive zip, string file, string name)
        {
            // Logs and the like may still be open elsewhere
            using (var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                ZipArchiveEntry entry = zip.CreateEntry(name);
                DateTime changed = File.GetLastWriteTime(file);
                entry.LastWriteTime = changed.Year < 1980 || changed.Year > 2107 ? new DateTime(1980, 1, 1) : changed;
                using (Stream target = entry.Open()) source.CopyTo(target);
            }
        }

        // folders outside the server folder that a restore of this backup replaces
        public static List<string> OutsideTargets(string backupFile, string serverFolder)
        {
            using (ZipArchive zip = ZipFile.OpenRead(backupFile))
            {
                return ReadItems(zip, serverFolder, new Result())
                    .Where(item => !IsInside(item.Target, serverFolder) && !IsInside(item.Target, ResolveFolder(serverFolder)))
                    .Select(item => item.Target).ToList();
            }
        }

        // What to tell when WindowsGSM ended in the middle of a restore. Null if it didn't.
        public static string GetInterruptedRestore(string marker)
        {
            string[] lines;
            try { lines = ReadMarker(marker); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { lines = new[] { "a backup" }; } // It's there, so it was interrupted
            if (lines == null || lines.Length == 0) return null;

            var old = lines.Skip(1).Select(line => line.Split('|')).Where(parts => parts.Length == 2 && Exists(parts[1])).ToList();
            string text = $"The restore of {lines[0]} was interrupted, so the files of this server can be a mix of old and new. The server isn't started. Restore the backup again.";
            return old.Count == 0 ? text : $"{text} The files from before the restore are still here: {string.Join(", ", old.Select(parts => $"{parts[1]} (was {parts[0]})"))}";
        }

        // Null if there is none
        private static string[] ReadMarker(string marker)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllLines(marker); }
                catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { return null; }
                catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && attempt < 10) { Thread.Sleep(100); }
            }
        }

        // Puts everything from the backup back. If anything fails the current files stay.
        // marker: a file outside of what is replaced. It names the backup and then everything that is moved out of the way,
        // from the first change until the restore is through. If it's still there later, something came in between.
        public static Result Restore(string backupFile, string serverFolder, string marker)
        {
            var result = new Result();
            var undo = new Stack<Action>();
            var replaced = new Replaced { Marker = marker };
            string[] before = null; // From a restore that was interrupted. If this one fails, the server is still half of each.
            bool noted = false;
            try
            {
                before = ReadMarker(marker);
                using (ZipArchive zip = ZipFile.OpenRead(backupFile))
                {
                    List<Item> items = ReadItems(zip, serverFolder, result);
                    if (items.Count == 0) throw new IOException("This backup contains no files. Nothing was changed.");

                    foreach (Item item in items)
                    {
                        if (IsInside(backupFile, item.Target))
                        {
                            throw new IOException($"The backup is inside the folder it would replace ({item.Target}). Move the backups to another folder first.");
                        }
                    }

                    noted = true;
                    File.WriteAllLines(marker, new[] { Path.GetFileName(backupFile) }.Concat((before ?? new string[0]).Skip(1)));
                    foreach (Item item in items) RestoreItem(item, undo, replaced);

                    // folders the game keeps elsewhere, so the admin knows what else changed
                    result.Notices.AddRange(items.Where(item => !IsInside(item.Target, serverFolder) && !IsInside(item.Target, ResolveFolder(serverFolder)))
                        .Select(item => $"Restored outside the server folder as well: {item.Target}"));
                }
            }
            catch (Exception e)
            {
                result.Error = e.Message;
                bool undone = true;
                while (undo.Count > 0)
                {
                    try { undo.Pop()(); }
                    catch (Exception undoError)
                    {
                        result.Error += " " + undoError.Message;
                        undone = false;
                    }
                }
                if (undone && noted)
                {
                    if (before == null) { DeleteMarker(marker, result); }
                    else
                    {
                        try { File.WriteAllLines(marker, before); }
                        catch (Exception markerError) when (markerError is IOException || markerError is UnauthorizedAccessException) { } // Then it names both, that's right too
                    }
                }

                result.Notices.AddRange(replaced.Where(Exists).Select(path => $"Not everything could be moved back. The files from before the restore are here: {path}"));
                return result;
            }

            DeleteMarker(marker, result);
            foreach (string old in replaced)
            {
                try { DeleteReplaced(old); }
                catch { result.Notices.Add($"The restore is done, but the old files could not be deleted. You can remove them yourself: {old}"); }
            }

            return result;
        }

        // Where the files from before went
        private class Replaced : List<string>
        {
            public string Marker;
        }

        private class Item
        {
            public string Target;
            public string Prefix;
            public ZipArchiveEntry SingleFile;
            public List<ZipArchiveEntry> Entries;

            private HashSet<string> _folders;

            // name is relative to the item and ends with a slash
            public bool HasFolder(string name)
            {
                if (_folders == null)
                {
                    _folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (ZipArchiveEntry entry in Entries)
                    {
                        string path = GetName(entry);
                        for (int slash = path.LastIndexOf('/'); slash >= Prefix.Length && _folders.Add(path.Substring(Prefix.Length, slash + 1 - Prefix.Length)); slash = path.LastIndexOf('/', slash - 1))
                        {
                            if (slash == 0) break;
                        }
                    }
                }

                return _folders.Contains(name);
            }
        }

        private static List<Item> ReadItems(ZipArchive zip, string serverFolder, Result result)
        {
            var items = new List<Item>();
            ZipArchiveEntry manifest = zip.GetEntry(ManifestName);
            if (manifest == null)
            {
                // Backup of the whole server folder
                if (zip.Entries.Any(e => e.Name.Length > 0))
                {
                    items.Add(new Item { Target = ResolveFolder(serverFolder), Prefix = string.Empty, Entries = zip.Entries.ToList() });
                }

                return items;
            }

            using (var reader = new StreamReader(manifest.Open()))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] parts = line.Split(new[] { '|' }, 2);
                    if (parts.Length != 2 || !int.TryParse(parts[0], out int index)) continue;
                    string location = Environment.ExpandEnvironmentVariables(parts[1]).Trim();
                    if (location.Length == 0) continue;

                    // Backups by older versions on some systems use backslashes in names
                    string prefix = $"save_{index}/";
                    var entries = zip.Entries.Where(e => GetName(e).StartsWith(prefix, StringComparison.Ordinal)).ToList();
                    if (!entries.Any(e => e.Name.Length > 0))
                    {
                        result.Notices.Add($"The backup has no files for {location}, so nothing was changed there.");
                        continue;
                    }

                    // A single file is stored as a folder that holds only this file.
                    // A folder that still exists at the original place always stays a folder.
                    bool singleFile = !Directory.Exists(location) && entries.Count(e => e.Name.Length > 0) == 1
                        && entries.All(e => e.Name.Length == 0 ? GetName(e) == prefix : GetName(e) == prefix + Path.GetFileName(location));
                    items.Add(new Item
                    {
                        Target = singleFile ? Path.GetFullPath(location) : ResolveFolder(location),
                        Prefix = prefix,
                        SingleFile = singleFile ? entries.First(e => e.Name.Length > 0) : null,
                        Entries = entries
                    });
                }
            }

            return items;
        }

        private static void RestoreItem(Item item, Stack<Action> undo, Replaced replaced)
        {
            string target = item.Target;
            string old = $"{target}.before-restore-{DateTime.Now:yyyyMMddHHmmss}-{replaced.Count}";

            if (item.SingleFile != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                MoveAside(target, old, undo, replaced);
                item.SingleFile.ExtractToFile(target, true);
                return;
            }

            // Fails right here, before anything has changed, if a program still uses the folder
            MoveAside(target, old, undo, replaced);

            string root = Directory.CreateDirectory(target).FullName;
            PrivateFiles.TakeOver(old, root);
            if (Directory.Exists(old)) KeepLinks(old, root, string.Empty, item, new[] { old, root }, undo, replaced);

            foreach (ZipArchiveEntry entry in item.Entries)
            {
                string name = GetName(entry).Substring(item.Prefix.Length);
                if (name.Length == 0) continue;
                string path = Path.GetFullPath(Path.Combine(root, name));
                if (!IsInside(path, root)) throw new IOException($"The backup contains an invalid path: {entry.FullName}");
                if (name.EndsWith("/"))
                {
                    Directory.CreateDirectory(path);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                entry.ExtractToFile(path, true);
            }
        }

        // A folder inside the server folder can be a link, e.g. a world on another drive. The backup holds the files behind it.
        // So the restore doesn't turn the link into a normal folder, the link is moved over as it is
        // and the folder it points to is replaced like the server folder itself.
        private static void KeepLinks(string oldFolder, string newFolder, string relative, Item item, string[] roots, Stack<Action> undo, Replaced replaced)
        {
            foreach (DirectoryInfo sub in new DirectoryInfo(oldFolder).GetDirectories())
            {
                // what the backup doesn't hold isn't there after the restore either
                string name = relative + sub.Name + "/";
                if (!item.HasFolder(name)) continue;

                string place = Path.Combine(newFolder, sub.Name);
                if (sub.LinkTarget == null)
                {
                    PrivateFiles.TakeOver(sub.FullName, place);
                    KeepLinks(sub.FullName, place, name, item, roots, undo, replaced);
                    continue;
                }

                // A link to nowhere or into the folder that is being replaced becomes a normal folder
                FileSystemInfo resolved = sub.ResolveLinkTarget(true);
                if (resolved == null || !Directory.Exists(resolved.FullName) || roots.Any(root => IsInside(resolved.FullName, root))) continue;

                string content = Path.TrimEndingDirectorySeparator(resolved.FullName), link = sub.FullName;
                Directory.CreateDirectory(newFolder);
                Directory.Move(link, place); // Moves the link, not what it points to
                undo.Push(() => Directory.Move(place, link));

                string oldContent = $"{content}.before-restore-{DateTime.Now:yyyyMMddHHmmss}-{replaced.Count}";
                MoveAside(content, oldContent, undo, replaced);
                Directory.CreateDirectory(content);
                PrivateFiles.TakeOver(oldContent, content);
                KeepLinks(oldContent, content, name, item, roots.Append(oldContent).Append(content).ToArray(), undo, replaced);
            }
        }

        private static void MoveAside(string target, string old, Stack<Action> undo, Replaced replaced)
        {
            File.AppendAllLines(replaced.Marker, new[] { $"{target}|{old}" });
            bool folder = Directory.Exists(target);
            if (!folder && !File.Exists(target))
            {
                undo.Push(() => DeleteReplaced(target));
                return;
            }

            if (folder) Directory.Move(target, old); else File.Move(target, old);
            replaced.Add(old);
            undo.Push(() =>
            {
                DeleteReplaced(target);
                if (folder) Directory.Move(old, target); else File.Move(old, target);
            });
        }

        private static string GetName(ZipArchiveEntry entry) => entry.FullName.Replace('\\', '/');

        // Replaces the content behind a link, so servers on another drive stay there
        private static string ResolveFolder(string folder)
        {
            var directory = new DirectoryInfo(Path.GetFullPath(folder));
            string path = directory.Exists && directory.LinkTarget != null ? directory.ResolveLinkTarget(true).FullName : directory.FullName;
            return Path.TrimEndingDirectorySeparator(path);
        }

        private static bool IsInside(string path, string folder)
        {
            string Normalize(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)) + Path.DirectorySeparatorChar;
            return Normalize(path).StartsWith(Normalize(folder), StringComparison.OrdinalIgnoreCase);
        }

        private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        private static void DeleteReplaced(string path)
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                return;
            }

            if (!Directory.Exists(path)) return;

            // Read-only files would stop the delete halfway. Links are removed, never what they point to.
            foreach (FileInfo file in new DirectoryInfo(path).EnumerateFiles("*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            }))
            {
                if (file.IsReadOnly) file.IsReadOnly = false;
            }

            Directory.Delete(path, true);
        }

        // If it stays, the next start of WindowsGSM leaves the server off
        internal static void DeleteMarker(string marker, Result result)
        {
            for (int attempt = 1; attempt <= 10; attempt++)
            {
                try { File.Delete(marker); return; }
                catch (DirectoryNotFoundException) { return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(100); } // A virus scanner can have it open for a moment
            }
            result.Notices.Add($"WindowsGSM couldn't delete its note about this restore ({marker}). Delete the file, or WindowsGSM takes the restore for interrupted the next time it opens and leaves the server off until you start it.");
        }

        private static void TryDelete(string file)
        {
            try { File.Delete(file); } catch { }
        }
    }
}

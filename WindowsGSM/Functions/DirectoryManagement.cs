using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    public static class DirectoryManagement
    {
        // Moves everything from a prepared folder into a server folder. Same name = replaced, the rest stays.
        // If something can't be replaced the server folder is put back as it was.
        // mergeFolders: top-level folders that aren't replaced as a whole, only the files the prepared folder brings.
        // For folders where admins keep their own files next to the game's, like mods.
        public static void ReplaceContent(string preparedFolder, string targetFolder, params string[] mergeFolders)
        {
            ReplaceContent(preparedFolder, targetFolder, mergeFolders, null, null);
        }

        // packFolders: top-level folders with one folder or file per pack. A pack the prepared folder brings
        // is replaced as a whole, other packs stay.
        // keptEntries: top-level files and folders of the admin. Nothing replaced, only missing things added.
        public static void ReplaceContent(string preparedFolder, string targetFolder, string[] mergeFolders, string[] packFolders, string[] keptEntries)
        {
            string oldFolder = preparedFolder + ".old";
            if (Directory.Exists(oldFolder)) Directory.Delete(oldFolder, true);
            Directory.CreateDirectory(oldFolder);
            Directory.CreateDirectory(targetFolder);

            var undo = new Stack<Action>();
            try
            {
                foreach (FileSystemInfo entry in new DirectoryInfo(preparedFolder).GetFileSystemInfos())
                {
                    How how = Listed(keptEntries, entry) ? How.Keep
                        : entry is DirectoryInfo && Listed(packFolders, entry) ? How.Packs
                        : entry is DirectoryInfo && Listed(mergeFolders, entry) ? How.Merge
                        : How.Replace;
                    Replace(entry, Path.Combine(targetFolder, entry.Name), Path.Combine(oldFolder, entry.Name), how, undo);
                }
            }
            catch
            {
                while (undo.Count > 0) undo.Pop()();

                // everything is back in place, only empty folders left here
                if (!Directory.EnumerateFiles(oldFolder, "*", SearchOption.AllDirectories).Any()) Directory.Delete(oldFolder, true);
                throw;
            }

            Directory.Delete(preparedFolder, true);
            Directory.Delete(oldFolder, true);
        }

        private enum How { Replace, Merge, Packs, Keep }

        private static bool Listed(string[] names, FileSystemInfo entry)
        {
            return names != null && Array.Exists(names, name => string.Equals(name, entry.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static void Replace(FileSystemInfo entry, string target, string old, How how, Stack<Action> undo)
        {
            string prepared = entry.FullName;
            if (how != How.Replace && entry is DirectoryInfo && Directory.Exists(target))
            {
                Directory.CreateDirectory(old);
                foreach (FileSystemInfo inside in ((DirectoryInfo)entry).GetFileSystemInfos())
                {
                    How next = how == How.Keep ? How.Keep : how == How.Merge && inside is DirectoryInfo ? How.Merge : How.Replace;
                    Replace(inside, Path.Combine(target, inside.Name), Path.Combine(old, inside.Name), next, undo);
                }
                return;
            }

            // The admin's stuff stays. The update's copy goes away with the prepared folder.
            if (how == How.Keep && (File.Exists(target) || Directory.Exists(target))) { return; }

            if (File.Exists(target) || Directory.Exists(target))
            {
                Directory.Move(target, old); // moves files too
                undo.Push(() => Directory.Move(old, target));
            }

            Directory.Move(prepared, target);
            undo.Push(() => Directory.Move(target, prepared));
        }

        // For a file an update replaces although admins edit it by hand: if the new one differs, the old one
        // is written next to it as .before-wgsm. If the update brought none, the old one is put back.
        // previous: content before the update, null if there was none. True if the old file was set aside.
        public static bool KeepPrevious(string path, byte[] previous)
        {
            if (previous == null) { return false; }
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, previous);
                return false;
            }

            if (previous.SequenceEqual(File.ReadAllBytes(path))) { return false; }
            File.WriteAllBytes(path + ".before-wgsm", previous);
            return true;
        }

        // Deletes a folder completely or not at all. Windows won't rename a folder while a program uses
        // something in it, so it's renamed first. What can't be deleted after that is left for DeleteLeftovers.
        // Returns what went wrong, null if everything is gone.
        public static string DeleteCompletely(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) { return null; }

                string trash = folder + LeftoverMark + Guid.NewGuid().ToString("N").Substring(0, 8);
                Directory.Move(folder, trash);
                Directory.Delete(trash, true);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return e.Message;
            }
        }

        private const string LeftoverMark = ".deleted-";

        // second try for what DeleteCompletely left behind
        public static void DeleteLeftovers(string parent)
        {
            if (!Directory.Exists(parent)) { return; }

            foreach (string folder in Directory.GetDirectories(parent, "*" + LeftoverMark + "*"))
            {
                try { Directory.Delete(folder, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }

        public static async Task<bool> DeleteAsync(string path, bool recursive)
        {
            return await Task.Run(() =>
            {
                try
                {
                    Directory.Delete(path, recursive);
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            });
        }
    }
}

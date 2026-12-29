using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    public static class DirectoryManagement
    {
        /// <summary>
        /// Moves everything from a prepared folder into a server folder. Files and folders with the same name are replaced,
        /// everything else stays. If something can't be replaced, the server folder is put back as it was.
        /// </summary>
        /// <param name="mergeFolders">
        /// Folders of the top level that are not replaced as a whole: only the files that the prepared folder brings are replaced in them,
        /// what else lies there stays. For folders in which admins keep files of their own next to those of the game, like mods.
        /// </param>
        public static void ReplaceContent(string preparedFolder, string targetFolder, params string[] mergeFolders)
        {
            ReplaceContent(preparedFolder, targetFolder, mergeFolders, null, null);
        }

        /// <param name="packFolders">
        /// Folders of the top level that hold one folder or file per pack: a pack that the prepared folder brings is replaced as a whole,
        /// packs it does not bring stay. For folders in which admins put packs of their own next to those of the game.
        /// </param>
        /// <param name="keptEntries">
        /// Files and folders of the top level that belong to the admin: nothing in them is replaced, only what is missing is added.
        /// </param>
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

                // Everything is back in place, so only empty folders are left here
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

            // What the admin owns stays as it is. The copy of the update is thrown away with the prepared folder.
            if (how == How.Keep && (File.Exists(target) || Directory.Exists(target))) { return; }

            if (File.Exists(target) || Directory.Exists(target))
            {
                Directory.Move(target, old); // Moves files as well
                undo.Push(() => Directory.Move(old, target));
            }

            Directory.Move(prepared, target);
            undo.Push(() => Directory.Move(target, prepared));
        }

        /// <summary>
        /// For a file that an update replaces although admins edit it by hand: if the new one differs, the previous one is written
        /// next to it with the ending .before-wgsm. If the update brought none, the previous one is put back.
        /// </summary>
        /// <param name="previous">What the file held before the update, null if there was none</param>
        /// <returns>True if the previous file was set aside</returns>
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

        /// <summary>
        /// Deletes a folder completely or not at all. Windows refuses to rename a folder while a program uses something in it,
        /// so the folder gets another name first. Whatever can't be deleted after that is left for <see cref="DeleteLeftovers"/>.
        /// </summary>
        /// <returns>What went wrong, null if everything is gone</returns>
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

        /// <summary>Tries again to delete what <see cref="DeleteCompletely"/> had to leave behind</summary>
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

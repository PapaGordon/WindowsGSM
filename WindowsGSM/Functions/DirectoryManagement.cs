using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    public static class DirectoryManagement
    {
        /// <summary>
        /// Moves everything from a prepared folder into a server folder. Files and folders with the same name are replaced,
        /// everything else stays. If something can't be replaced, the server folder is put back as it was.
        /// </summary>
        public static void ReplaceContent(string preparedFolder, string targetFolder)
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
                    string target = Path.Combine(targetFolder, entry.Name), old = Path.Combine(oldFolder, entry.Name), prepared = entry.FullName;
                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        Directory.Move(target, old); // Moves files as well
                        undo.Push(() => Directory.Move(old, target));
                    }

                    Directory.Move(prepared, target);
                    undo.Push(() => Directory.Move(target, prepared));
                }
            }
            catch
            {
                while (undo.Count > 0) undo.Pop()();
                throw;
            }

            Directory.Delete(preparedFolder, true);
            Directory.Delete(oldFolder, true);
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

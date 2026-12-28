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

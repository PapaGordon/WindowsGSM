// Made by PapaGordon
using System;
using System.IO;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The files a game server signs in to Steam with. Most games bring a set that fits together. A few bring none and
    /// print "Unable to load Steam support library", and a few bring a set that no longer fits together, so that Windows
    /// stops the start with "Entry Point Not Found". SteamCMD has a current set of the same files.
    /// </summary>
    public static class SteamClientFiles
    {
        private static readonly string[] Names =
        {
            "steamclient.dll", "tier0_s.dll", "vstdlib_s.dll",
            "steamclient64.dll", "tier0_s64.dll", "vstdlib_s64.dll"
        };

        /// <summary>The folder a Source server loads these files from: its bin folder, or the server folder when it has none</summary>
        public static string FolderOf(string serverFolder)
        {
            string bin = Path.Combine(serverFolder, "bin");
            return Directory.Exists(bin) ? bin : serverFolder;
        }

        /// <summary>
        /// Gives the server the set of SteamCMD: files it lacks are copied, files that differ are replaced.
        /// A replaced file stays next to the new one with the ending .before-wgsm. Returns how many files were written.
        /// </summary>
        public static int Refresh(string steamCmdFolder, string serverFolder)
        {
            int written = 0;
            string folder = FolderOf(serverFolder);
            foreach (string name in Names)
            {
                try
                {
                    string source = Path.Combine(steamCmdFolder, name), target = Path.Combine(folder, name);
                    if (!File.Exists(source)) { continue; }

                    if (File.Exists(target))
                    {
                        if (Same(source, target)) { continue; }

                        string kept = target + ".before-wgsm";
                        if (!File.Exists(kept)) { File.Move(target, kept); }
                    }

                    File.Copy(source, target, true);
                    written++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return written;
        }

        private static bool Same(string a, string b)
        {
            var first = new FileInfo(a);
            var second = new FileInfo(b);
            return first.Length == second.Length && first.LastWriteTimeUtc == second.LastWriteTimeUtc;
        }
    }
}

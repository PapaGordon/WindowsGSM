using System;
using System.IO;

namespace WindowsGSM.Functions
{
    // The files a game server signs in to Steam with. Most games bring a set that fits together. A few bring none
    // and print "Unable to load Steam support library", a few bring a set that doesn't fit anymore
    // and Windows stops the start with "Entry Point Not Found". SteamCMD has a current set of the same files.
    public static class SteamClientFiles
    {
        private static readonly string[] Names =
        {
            "steamclient.dll", "tier0_s.dll", "vstdlib_s.dll",
            "steamclient64.dll", "tier0_s64.dll", "vstdlib_s64.dll"
        };

        // where a Source server loads these files from: its bin folder, or the server folder if it has none
        public static string FolderOf(string serverFolder)
        {
            string bin = Path.Combine(serverFolder, "bin");
            return Directory.Exists(bin) ? bin : serverFolder;
        }

        // Gives the server SteamCMD's set: missing files are copied, different ones replaced.
        // A replaced file stays next to the new one as .before-wgsm. Returns the number of files written.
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

                    if (File.Exists(target) && Same(source, target)) { continue; }

                    // The old file goes only once the new one is there
                    string part = target + ".part";
                    File.Copy(source, part, true);
                    string kept = target + ".before-wgsm";
                    if (File.Exists(target) && !File.Exists(kept)) { File.Copy(target, kept); }
                    File.Move(part, target, true);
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

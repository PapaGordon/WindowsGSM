// Made by PapaGordon
using System;
using System.IO;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The files a game server signs in to Steam with. Most games bring them along. A few expect them from an installed
    /// Steam, and without them the server prints "Unable to load Steam support library" and runs in LAN mode only.
    /// SteamCMD has the same files.
    /// </summary>
    public static class SteamClientFiles
    {
        private static readonly string[] Names =
        {
            "steamclient.dll", "tier0_s.dll", "vstdlib_s.dll",
            "steamclient64.dll", "tier0_s64.dll", "vstdlib_s64.dll"
        };

        /// <summary>Copies the files the server folder lacks. Files that are there stay as they are. Returns how many were copied.</summary>
        public static int CopyMissing(string steamCmdFolder, string serverFolder)
        {
            int copied = 0;
            foreach (string name in Names)
            {
                try
                {
                    string source = Path.Combine(steamCmdFolder, name), target = Path.Combine(serverFolder, name);
                    if (!File.Exists(source) || File.Exists(target)) { continue; }

                    File.Copy(source, target);
                    copied++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return copied;
        }
    }
}

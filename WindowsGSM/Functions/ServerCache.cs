using System;
using System.IO;
using System.Threading;

namespace WindowsGSM.Functions
{
    static class ServerCache
    {
        public static int GetPID(string serverId)
        {
            string cacheFile = GetPIDPath(serverId);
            if (File.Exists(cacheFile))
            {
                string text = File.ReadAllText(cacheFile).Trim();
                if (int.TryParse(text, out int pid))
                {
                    return pid;
                }
            }

            return -1;
        }

        // last state of the server, for the next start of WindowsGSM
        public enum State { Unknown, Running, Stopped, Crashed }

        public static State GetState(string serverId)
        {
            try { return Enum.TryParse(File.ReadAllText(GetStatePath(serverId)).Trim(), out State state) ? state : State.Unknown; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return State.Unknown; }
        }

        public static void SaveState(string serverId, State state)
        {
            Save(() => GetStatePath(serverId), state.ToString());
        }

        // These files only help the next start of WindowsGSM. A full drive must not end the one that runs.
        private static void Save(Func<string> path, string text)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try { SafeFile.Write(path(), text); return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(20); } // A virus scanner can have it open for a moment
            }
        }

        private static string GetStatePath(string serverId) => Path.Combine(ServerPath.GetServersCache(serverId), "state");

        public static void SavePID(string serverId, int pid)
        {
            Save(() => GetPIDPath(serverId), pid.ToString());
        }

        private static string GetPIDPath(string serverId)
        {
            string cachePath = ServerPath.GetServersCache(serverId);
            Directory.CreateDirectory(cachePath);
            return Path.Combine(cachePath, "pid");
        }

        public static string GetProcessName(string serverId)
        {
            string cacheFile = GetProcessNamePath(serverId);
            return File.ReadAllText(cacheFile).Trim();
        }

        public static void SaveProcessName(string serverId, string pName)
        {
            Save(() => GetProcessNamePath(serverId), pName);
        }

        private static string GetProcessNamePath(string serverId)
        {
            string cachePath = ServerPath.GetServersCache(serverId);
            Directory.CreateDirectory(cachePath);
            return Path.Combine(cachePath, "processName");
        }

        public static IntPtr GetWindowsIntPtr(string serverId)
        {
            string cacheFile = GetWindowsIntPtrPath(serverId);
            if (File.Exists(cacheFile))
            {
                string text = File.ReadAllText(cacheFile).Trim();
                if (long.TryParse(text, out long windows))
                {
                    return (IntPtr)windows;
                }
            }

            return (IntPtr)0;
        }

        public static void SaveWindowsIntPtr(string serverId, IntPtr windows)
        {
            Save(() => GetWindowsIntPtrPath(serverId), windows.ToString());
        }

        private static string GetWindowsIntPtrPath(string serverId)
        {
            string cachePath = ServerPath.GetServersCache(serverId);
            Directory.CreateDirectory(cachePath);
            return Path.Combine(cachePath, "windowsIntPtr");
        }
    }
}

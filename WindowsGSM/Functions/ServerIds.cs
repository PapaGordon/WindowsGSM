// Made by PapaGordon
using System;
using System.IO;
using System.Linq;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Which ID a new server gets. An ID is only free when nothing of an earlier server is left under it:
    /// no settings, no files and no backups. Otherwise the new server would start in foreign files or
    /// take over the backups of a deleted server and thin them out.
    /// </summary>
    public static class ServerIds
    {
        public enum Use { Free, Listed, HoldsFiles, HoldsBackups }

        public static Use Check(string wgsmPath, int id)
        {
            string server = Path.Combine(wgsmPath, "servers", id.ToString());
            if (File.Exists(Path.Combine(server, "configs", "WindowsGSM.cfg"))) { return Use.Listed; }
            if (HoldsFiles(server)) { return Use.HoldsFiles; }
            if (HoldsFiles(Path.Combine(wgsmPath, "backups", id.ToString()))) { return Use.HoldsBackups; }
            return Use.Free;
        }

        /// <summary>The lowest free ID, 0 when all are in use</summary>
        /// <param name="skipped">Called for every ID that is not in the list and still not free</param>
        public static int FindFree(string wgsmPath, int max, Action<int, Use> skipped = null)
        {
            for (int id = 1; id <= max; id++)
            {
                Use use = Check(wgsmPath, id);
                if (use == Use.Free) { return id; }
                if (use != Use.Listed) { skipped?.Invoke(id, use); }
            }

            return 0;
        }

        // Empty folders don't count. A folder that can't be read counts as in use
        private static bool HoldsFiles(string folder)
        {
            if (!Directory.Exists(folder)) { return false; }

            try
            {
                return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}

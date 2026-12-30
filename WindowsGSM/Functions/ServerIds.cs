using System;
using System.IO;
using System.Linq;

namespace WindowsGSM.Functions
{
    // Which ID a new server gets. An ID is only free when nothing of an earlier server is left under it:
    // no settings, no files, no backups. Otherwise the new server starts in foreign files
    // or takes over a deleted server's backups and thins them out.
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

        // lowest free ID, 0 when all are in use
        // skipped: called for every ID that isn't in the list and still not free
        // taken: IDs that somebody else is just filling
        public static int FindFree(string wgsmPath, int max, Action<int, Use> skipped = null, params string[] taken)
        {
            for (int id = 1; id <= max; id++)
            {
                if (taken.Contains(id.ToString())) { continue; }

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

using System;

namespace WindowsGSM.Functions
{
    // Counts crashes in a row, so "Restart after a crash" doesn't start a broken server forever.
    // A crash counts when the server only ran a short time before it.
    // Big modded servers need minutes to load, so the time runs from each start.
    public class CrashGuard
    {
        public const int MaxCrashes = 3;
        public static readonly TimeSpan ShortRun = TimeSpan.FromMinutes(10);

        public int Crashes { get; private set; }

        // A server that closes itself again and again would otherwise go on forever.
        // More than for crashes, an admin may shut a server down a few times while setting it up.
        public const int MaxQuickExits = 5;
        public int QuickExits { get; private set; }

        // false = crashed or closed too often in a row, stays off
        public bool MayRestart => Crashes < MaxCrashes && QuickExits < MaxQuickExits;

        // Only the first crash of a row makes a backup. Backups of a broken server would push out
        // the good ones, only the newest few are kept.
        public bool MayBackup => Crashes <= 1 && QuickExits <= 1;

        // ranFor: time since the last start, null if unknown
        public void ReportCrash(TimeSpan? ranFor)
        {
            bool shortRun = ranFor.HasValue && ranFor.Value < ShortRun;
            Crashes = shortRun ? Crashes + 1 : 1;
            if (!shortRun) { QuickExits = 0; }
        }

        // The server shut itself down
        public void ReportCleanExit(TimeSpan? ranFor)
        {
            Crashes = 0;
            QuickExits = ranFor.HasValue && ranFor.Value < ShortRun ? QuickExits + 1 : 0;
        }

        // exit code 0 only counts as the server's own shutdown after this long
        public static readonly TimeSpan CleanExitAfter = TimeSpan.FromMinutes(1);

        // Exit code 0 = normal shutdown: a command in the game, a mod restarting for an update, the game's own schedule.
        // Right after the start it rather means the server couldn't start at all,
        // and "Restart after a crash" would start it forever.
        // exitCode, ranFor: null if unknown
        public static bool IsCleanExit(int? exitCode, TimeSpan? ranFor)
        {
            return exitCode == 0 && RanLongEnough(ranFor);
        }

        public static bool RanLongEnough(TimeSpan? ranFor)
        {
            return !ranFor.HasValue || ranFor.Value >= CleanExitAfter;
        }

        // Windows: the program couldn't load a DLL (0xC0000135)
        public const int DllNotFound = -1073741515;

        // a hint for exit codes that name their cause, else null
        public static string Explain(int? exitCode)
        {
            if (exitCode == DllNotFound)
            {
                return "[NOTICE] Windows could not find a DLL that the server needs (exit code " + DllNotFound + "). Steam installs such files along with a game, SteamCMD does not. "
                     + "Look for installers in the folders _CommonRedist and Engine\\Extras\\Redist of the server and run them.";
            }

            return null;
        }

        // for every start and stop that wasn't a crash
        public void Reset()
        {
            Crashes = 0;
            QuickExits = 0;
        }
    }
}

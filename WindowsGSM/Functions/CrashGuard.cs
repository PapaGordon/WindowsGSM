// Made by PapaGordon
using System;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Counts crashes in a row of one server, so "Restart after a crash" doesn't start a broken server forever.
    /// A crash belongs to the row when the server ran only for a short time before it.
    /// Big modded servers need several minutes to load, so the time counts from each start and not over all crashes.
    /// </summary>
    public class CrashGuard
    {
        public const int MaxCrashes = 3;
        public static readonly TimeSpan ShortRun = TimeSpan.FromMinutes(10);

        public int Crashes { get; private set; }

        /// <summary>False when the server has crashed too often in a row and should stay off.</summary>
        public bool MayRestart => Crashes < MaxCrashes;

        /// <summary>
        /// Only the first crash of a row may make a backup. Otherwise the backups of a broken server
        /// would push out the good ones, because only the newest few are kept.
        /// </summary>
        public bool MayBackup => Crashes <= 1;

        /// <param name="ranFor">Time since the last start, null when it is unknown.</param>
        public void ReportCrash(TimeSpan? ranFor)
        {
            bool shortRun = ranFor.HasValue && ranFor.Value < ShortRun;
            Crashes = shortRun ? Crashes + 1 : 1;
        }

        /// <summary>A server needs to have run at least this long before an end with exit code 0 counts as a shutdown of its own.</summary>
        public static readonly TimeSpan CleanExitAfter = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Exit code 0 is what a server returns after a normal shutdown: a command in the game, a mod that restarts the server for an update,
        /// or the game's own restart schedule. Right after the start it rather means that the server could not start at all,
        /// and without this limit "Restart after a crash" would start such a server forever.
        /// </summary>
        /// <param name="exitCode">Null when it is unknown</param>
        /// <param name="ranFor">Time since the last start, null when it is unknown</param>
        public static bool IsCleanExit(int? exitCode, TimeSpan? ranFor)
        {
            return exitCode == 0 && RanLongEnough(ranFor);
        }

        /// <summary>True when the server ran long enough for an end without a crash to count as a shutdown of its own.</summary>
        public static bool RanLongEnough(TimeSpan? ranFor)
        {
            return !ranFor.HasValue || ranFor.Value >= CleanExitAfter;
        }

        /// <summary>Exit code of Windows for a program that could not load a DLL (0xC0000135)</summary>
        public const int DllNotFound = -1073741515;

        /// <summary>A hint for exit codes that name their cause, otherwise null</summary>
        public static string Explain(int? exitCode)
        {
            if (exitCode == DllNotFound)
            {
                return "[NOTICE] Windows could not find a DLL that the server needs (exit code " + DllNotFound + "). Steam installs such files along with a game, SteamCMD does not. "
                     + "Look for installers in the folders _CommonRedist and Engine\\Extras\\Redist of the server and run them.";
            }

            return null;
        }

        /// <summary>For every start and stop that was not caused by a crash.</summary>
        public void Reset()
        {
            Crashes = 0;
        }
    }
}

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

        /// <summary>For every start and stop that was not caused by a crash.</summary>
        public void Reset()
        {
            Crashes = 0;
        }
    }
}

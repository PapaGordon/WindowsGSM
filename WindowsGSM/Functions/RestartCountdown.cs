// Made by PapaGordon
using System;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The wait before an update restarts a server: the players are warned, and the restart comes when the longest
    /// warning time is over. An empty server doesn't wait. What the countdown has to know about the server is handed
    /// in, so it can be run against a clock that is not the real one.
    /// </summary>
    public class RestartCountdown
    {
        public enum Result
        {
            /// <summary>Restart now.</summary>
            Restart,
            /// <summary>No restart: the server or Auto update is off by now.</summary>
            Off,
            /// <summary>No restart of its own: a planned restart is close and installs the update.</summary>
            WithPlannedRestart
        }

        public static readonly TimeSpan Step = TimeSpan.FromSeconds(5);

        public Func<DateTime> Now = () => DateTime.Now;
        public Func<TimeSpan, Task> Wait = time => Task.Delay(time);

        /// <summary>The switch Warn players.</summary>
        public Func<bool> Warns;
        /// <summary>Players online. Null when the server doesn't tell.</summary>
        public Func<int?> Players;
        /// <summary>Still the same running server.</summary>
        public Func<bool> Running;
        public Func<bool> AutoUpdate;
        /// <summary>Tells the players. False when there is no way to reach them.</summary>
        public Func<int, Task<bool>> Warn;
        /// <summary>The next planned restart after the given time, null without one.</summary>
        public Func<DateTime, DateTime?> PlannedRestart;
        public Action<string> Log;

        /// <summary>The planned restart that takes the update along, when the result says so.</summary>
        public DateTime? PlannedAt { get; private set; }

        public async Task<Result> Run(int[] minutes)
        {
            // Nobody is told, or nobody is there: no reason to wait. Without an answer from the server nobody knows, so it waits.
            if (!Warns() || Players() == 0) { return Result.Restart; }

            DateTime lastLook = Now();
            DateTime restart = lastLook.AddMinutes(minutes[0]);

            // A planned restart warns the players itself. When its warnings would mix with these, it installs the update,
            // and the players read one countdown and see one restart.
            DateTime? planned = PlannedRestart?.Invoke(lastLook);
            if (planned.HasValue && planned.Value <= restart.AddMinutes(minutes[0]))
            {
                PlannedAt = planned;
                return Result.WithPlannedRestart;
            }

            if (!await Warn(minutes[0])) { return Result.Restart; } // Nobody can be told, so waiting helps nobody

            while (true)
            {
                await Wait(Step);

                if (!Running()) { return Result.Off; }
                if (!AutoUpdate())
                {
                    Log?.Invoke("[NOTICE] The update was not installed because Auto update was turned off.");
                    return Result.Off;
                }

                DateTime now = Now();
                if (now >= restart || Players() == 0) { return Result.Restart; }

                int? due = PlayerWarning.Due(lastLook, now, restart, minutes);
                lastLook = now;
                if (due.HasValue) { await Warn(due.Value); }
            }
        }
    }
}

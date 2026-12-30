// Made by PapaGordon
using System;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    // The wait before an update restarts a server: players are warned, the restart comes when the longest warning time is over.
    // An empty server doesn't wait. What the countdown needs to know about the server is handed in,
    // so it can run against a clock that isn't the real one.
    public class RestartCountdown
    {
        public enum Result
        {
            Restart,
            // server or Auto update is off by now
            Off,
            // a planned restart is close and installs the update
            WithPlannedRestart
        }

        public static readonly TimeSpan Step = TimeSpan.FromSeconds(5);

        public Func<DateTime> Now = () => DateTime.Now;
        public Func<TimeSpan, Task> Wait = time => Task.Delay(time);

        // the switch Warn players
        public Func<bool> Warns;
        // players online, null if the server doesn't tell
        public Func<int?> Players;
        // still the same running server
        public Func<bool> Running;
        public Func<bool> AutoUpdate;
        // tells the players, false if there's no way to reach them
        public Func<int, Task<bool>> Warn;
        // next planned restart after this time, null without one
        public Func<DateTime, DateTime?> PlannedRestart;
        public Action<string> Log;

        // the planned restart that takes the update along, if the result says so
        public DateTime? PlannedAt { get; private set; }

        public async Task<Result> Run(int[] minutes)
        {
            // Nobody is told or nobody is there: no reason to wait. No answer from the server = nobody knows, so it waits.
            if (!Warns() || Players() == 0) { return Result.Restart; }

            DateTime lastLook = Now();
            DateTime restart = lastLook.AddMinutes(minutes[0]);

            // A planned restart warns the players itself. If its warnings would mix with these, it installs the update,
            // so players read one countdown and see one restart.
            DateTime? planned = PlannedRestart?.Invoke(lastLook);
            if (planned.HasValue && planned.Value <= restart.AddMinutes(minutes[0]))
            {
                PlannedAt = planned;
                return Result.WithPlannedRestart;
            }

            if (!await Warn(minutes[0])) { return Result.Restart; } // nobody can be told, waiting helps nobody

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

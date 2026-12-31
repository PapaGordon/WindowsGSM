using System;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    // Why a server restarts and what that means. ServerCore.Restart goes the same way for all of them, only this table tells them apart.
    public sealed class RestartReason
    {
        public static readonly RestartReason
            ByHand      = new RestartReason(Sender.Window, "Server: Restarted") { ClearsConsole = true },
            Schedule    = new RestartReason(Sender.Schedule, "Server: Restarted | Scheduled restart") { ClearsConsole = true, Tells = m => m.RestartCrontabAlert, Alert = Alert.ScheduledRestart },
            Hang        = new RestartReason(Sender.Hang, "Server: Restarted") { CountsAsCrash = true, Tells = m => m.AutoRestartAlert, Alert = Alert.HungAndRestarted },
            Crash       = new RestartReason(Sender.Crash, "Server: Started | Restart after a crash") { HasEnded = true, CountsAsCrash = true, Tells = m => m.AutoRestartAlert, Alert = Alert.CrashedAndRestarted },
            // After its own shutdown that's the reason. "Restart after a crash" would read like a crash that never happened.
            ClosedItself = new RestartReason(Sender.Crash, "Server: Started | Closed on its own") { Why = "closed on its own", HasEnded = true, CountsAsCrash = true, Tells = m => m.AutoRestartAlert, Alert = Alert.ClosedAndRestarted },
            // WindowsGSM ended in the middle of a restart, and this is the rest of it
            CutOff      = new RestartReason(Sender.AutoStart, "Server: Restarted") { Why = "the last restart was cut off", HasEnded = true },
            // Tells Discord right after the update
            AutoUpdate  = new RestartReason(Sender.AutoUpdate, "Server: Started | Auto update") { ClearsConsole = true, IsUpdate = true, WarnsPlayers = true };

        public Sender By { get; }
        public string Line { get; } // What the log says once the server is up
        public string Why { get; private set; } // For the history, where By doesn't say it
        public bool HasEnded { get; private set; } // Nothing to stop. Only then Backup on start makes one, with every schedule it would take too long.
        public bool CountsAsCrash { get; private set; } // The row of crashes goes on
        public bool ClearsConsole { get; private set; } // With the errors counted so far. After a crash, a hang or a server that closed itself all of it stays, somebody wants to know what happened.
        public bool WarnsPlayers { get; private set; } // And waits, if there are any. The schedule warns by itself, it knows the time before.
        public bool IsUpdate { get; private set; } // Installs what it has found
        public Func<ServerMetadata, bool> Tells { get; private set; } = m => false; // The switch for the alert
        public Alert Alert { get; private set; }

        private RestartReason(Sender by, string line)
        {
            By = by;
            Line = line;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    // What happens to the servers when WindowsGSM is opened, and what it writes down for that while it runs
    public partial class ServerCore
    {
        private const string START_NOTES = " | Auto start", START_AGAIN_NOTES = " | Ended while WindowsGSM was closed", UPDATE_AGAIN_NOTES = " | The last one was interrupted";

        private readonly string _session;
        private readonly HashSet<string> _notSaved = new HashSet<string>();
        private readonly List<(ServerTable Server, string Notes)> _toStart = new List<(ServerTable, string)>();
        private readonly HashSet<string> _decided = new HashSet<string>();

        // There was a run.json, so nobody else has to care about this server after WindowsGSM was opened
        public bool HasDecided(string serverId) => _decided.Contains(serverId);

        private void SaveRun(ServerTable server)
        {
            RunState run = Metadata(server).Run;
            run.Session = _session;
            string error = run.Save(server.ID);
            if (error == null) { _notSaved.Remove(server.ID); }
            else if (_notSaved.Add(server.ID)) { Log(server.ID, $"[NOTICE] WindowsGSM couldn't write down what this server is doing (cache\\run.json). The server isn't affected, but the next time WindowsGSM is opened it may not know if the server should run. {error}"); }
        }

        // Whether the server should run from now on. reason: start, stop, kill, crash and so on
        private void SetWanted(ServerTable server, bool wanted, Sender by, string reason)
        {
            RunState run = Metadata(server).Run;
            run.Wanted = wanted;
            run.By = by.Kind;
            run.Reason = reason;
            run.At = DateTime.UtcNow;
            if (wanted) { run.Closed = false; } else { run.ComesBack = false; }
            SaveRun(server);
        }

        // p: null once it has ended
        private void SaveProcess(ServerTable server, Process p)
        {
            RunState run = Metadata(server).Run;
            string name = string.Empty;
            try { name = p?.ProcessName ?? string.Empty; }
            catch (InvalidOperationException) { } // It has already closed again, see NoticeEarlyExit

            ServerCache.SavePID(server.ID, p?.Id ?? -1);
            if (p == null || name.Length > 0) { ServerCache.SaveProcessName(server.ID, name); }

            run.Pid = p?.Id;
            run.Started = p == null ? null : GetStartTime(p);
            if (name.Length > 0) { run.Process = name; }
            SaveRun(server);
        }

        // An update that was cut off leaves a mix of old and new files
        private void BeginUpdate(ServerTable server)
        {
            Metadata(server).Run.Operation = RunState.Updating;
            SaveRun(server);
        }

        private void EndUpdate(ServerTable server, bool done)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.Run.Operation = metadata.Operation?.Job.ToString().ToLowerInvariant();
            if (done) { metadata.Run.UpdateAgain = false; }
            SaveRun(server);
        }

        // Outside the server folder, a restore replaces that one
        private static string RestoreMarker(string serverId) => ServerPath.Get(ServerPath.FolderName.Configs, $"restore-{serverId}.txt");

        private void ForgetInterruptedRestore(string serverId)
        {
            var result = new ServerBackup.Result();
            ServerBackup.DeleteMarker(RestoreMarker(serverId), result);
            result.Notices.ForEach(notice => Log(serverId, "[NOTICE] " + notice));
        }

        // Into the archive, or back it would still say "Crashed"
        public void SetAside(ServerTable server)
        {
            SetState(server, ServerStatus.Stopped);
            SetWanted(server, false, Sender.Window, "archive");
            Record(server, "archive", Sender.Window, "done");
        }

        // WindowsGSM was closed with its X. Without this it was swapped or ended while servers ran.
        public void SayGoodbye()
        {
            foreach (ServerTable server in Servers)
            {
                Metadata(server).Run.Closed = true;
                SaveRun(server);
            }
        }

        // Takes over the servers that ran on while WindowsGSM was closed and decides about the others
        public void PickUpServers()
        {
            foreach (ServerTable server in Servers.ToList())
            {
                ServerMetadata metadata = Metadata(server);
                ServerCache.State lastState = ServerCache.GetState(server.ID);
                RunState run = RunState.Read(server.ID);
                // A version up to 1.26 was here in between and only wrote its own files
                if (run != null && RunState.IsOutdated(server.ID, run)) { run = null; }

                int pid = run == null ? ServerCache.GetPID(server.ID) : run.Pid ?? -1;
                Process p = FindProcess(server.ID, pid, run);
                string restore = ServerBackup.GetInterruptedRestore(RestoreMarker(server.ID));
                bool closed = run?.Closed == true;
                var (what, why) = new StartupDecision
                {
                    Runs = p != null,
                    StillThere = p == null && run?.Process != null && RunsFromFolder(server.ID, run.Process),
                    RestoreInterrupted = restore != null,
                    Known = run != null,
                    SameSession = _session != null && run?.Session == _session,
                    Wanted = run?.Wanted == true,
                    ComesBack = run?.ComesBack == true,
                    Closed = closed,
                    AutoStart = metadata.AutoStart,
                    AutoRestart = metadata.AutoRestart
                }.Decide();

                metadata.Run = run ?? new RunState { Wanted = p != null };
                if (run != null || restore != null) { _decided.Add(server.ID); }
                metadata.Run.UpdateAgain |= metadata.Run.Operation == RunState.Updating;
                metadata.Run.Operation = null;
                if (p == null || !metadata.Run.ComesBack) { metadata.Run.Closed = false; } // Otherwise it still counts until the process is gone

                if (p != null) { TakeOver(server, p); continue; }

                // Also the first time that run.json is written
                SetState(server, ServerStatus.Stopped, crashed: lastState == ServerCache.State.Crashed);
                // It was closed on purpose, whatever else keeps it off right now
                if (run?.Wanted == true && closed && !metadata.AutoStart) { SetWanted(server, false, Sender.AutoStart, "no auto start"); }
                if (pid != -1 && lastState == ServerCache.State.Running)
                {
                    // Nobody saw how it ended: a crash, a shutdown by the game itself or a restart of the computer
                    Log(server.ID, "[NOTICE] The server was running when WindowsGSM was last open. It has ended since then.");
                }

                switch (why)
                {
                    case StartupDecision.Why.StillThere:
                        Log(server.ID, $"[NOTICE] {run.Process} still runs from the folder of this server, but it isn't the one WindowsGSM started. It is left alone, and the server isn't started. If you start the server by hand, WindowsGSM ends it first.");
                        break;
                    case StartupDecision.Why.RestoreInterrupted:
                        Log(server.ID, $"[NOTICE] {restore}");
                        break;
                    case StartupDecision.Why.WasOff:
                        Log(server.ID, $"[NOTICE] Auto start leaves the server off, because {WhyOff(run.Reason)}.");
                        break;
                    case StartupDecision.Why.NoAutoStart:
                        // Otherwise the next time it would look like one that ended by itself
                        if (metadata.Run.Wanted) { SetWanted(server, false, Sender.AutoStart, "no auto start"); }
                        break;
                }

                if (what == StartupDecision.What.Start)
                {
                    // Right away. The ones before it can take minutes, and WindowsGSM can be closed in the meantime.
                    SetWanted(server, true, Sender.AutoStart, "start");
                    _toStart.Add((server, metadata.AutoStart ? START_NOTES : START_AGAIN_NOTES));
                }
            }

            // A restore can also end so early that not even WindowsGSM.cfg is back
            for (int i = 1; i <= MAX_SERVER; i++)
            {
                string id = i.ToString();
                if (File.Exists(ServerPath.GetServersConfigs(id, "WindowsGSM.cfg"))) { continue; }
                if (ServerBackup.GetInterruptedRestore(RestoreMarker(id)) is string restore) { Log(id, $"[ERROR] {restore}"); }
            }
        }

        // reason: see SetWanted
        private static string WhyOff(string reason)
        {
            switch (reason)
            {
                case "stop":
                case "kill": return "somebody stopped it";
                case "crash": return "it crashed and wasn't restarted";
                case "closed itself": return "it closed on its own and wasn't restarted";
                case "didn't start": return "its last start failed";
                default: return "it was off when WindowsGSM was last open";
            }
        }

        // The process WindowsGSM started before, null if it's gone
        private static Process FindProcess(string serverId, int pid, RunState run)
        {
            if (pid == -1) { return null; }

            Process p;
            try { p = Process.GetProcessById(pid); }
            catch (ArgumentException) { return null; } // No such process

            string name = run?.Process ?? ServerCache.GetProcessName(serverId);
            if (string.IsNullOrWhiteSpace(name) || p.ProcessName != name) { return null; }

            // Windows gives a PID to somebody else later, and two servers can both be "java"
            DateTime? started = GetStartTime(p);
            bool other = run?.Started != null && started != null && (started.Value - run.Started.Value).Duration() > TimeSpan.FromSeconds(2);
            return other ? null : p;
        }

        private static bool RunsFromFolder(string serverId, string name)
        {
            // Windows names the real folder if the one of the server is a link
            var server = new DirectoryInfo(ServerPath.GetServers(serverId));
            var folders = new List<string> { server.FullName };
            try { if (server.ResolveLinkTarget(true) is FileSystemInfo real) { folders.Add(real.FullName); } }
            catch (IOException) { }
            foreach (Process p in Process.GetProcessesByName(name))
            {
                using (p)
                {
                    try { if (folders.Any(folder => p.MainModule?.FileName.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) == true)) { return true; } }
                    catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
                }
            }
            return false;
        }

        private void TakeOver(ServerTable server, Process p)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.Process = p;
            metadata.PickedUp = true;
            metadata.StartedAt = GetStartTime(p);
            SaveProcess(server, p);
            SetState(server, ServerStatus.Started);
            if (!metadata.Run.Wanted || (metadata.Run.ComesBack && !metadata.Run.StartsAgain(metadata.AutoStart)))
            {
                Log(server.ID, "[NOTICE] The server was being stopped when WindowsGSM ended, but it still runs. If it doesn't close in a moment, stop it again.");
                WaitForEnd(server, p);
            }
            else if (metadata.Run.ComesBack)
            {
                Log(server.ID, "[NOTICE] The server was going down for a restart, or because WindowsGSM was closing, but it still runs. As soon as it has closed, WindowsGSM starts it again.");
                WaitForEnd(server, p);
            }

            metadata.MainWindow = ServerCache.GetWindowsIntPtr(server.ID);
            ServerStop.RememberWindow(p, metadata.MainWindow);

            // Windows only keeps the exit code of a process while somebody holds on to it.
            // Without this a crash of a picked up server would look like a clean exit with code 0.
            try
            {
                _ = p.SafeHandle;
                metadata.ExitCodeUnknown = false;
            }
            catch (Exception)
            {
                metadata.ExitCodeUnknown = true;
            }

            p.Exited += (sender, e) => Task.Run(() => OnExited(server, p)); // On another thread, see BeginStart
            // Without this it's only noticed once something asks the process. Windows doesn't always allow it.
            try { p.EnableRaisingEvents = true; }
            catch (Exception) { }
            ResumeConsole(server, p);

            StartAutoUpdateCheck(server);
            StartSchedule(server);
            StartQuery(server);
        }

        public int EndExtraMs = ServerStop.HangingStopMs; // The checks can't wait that long

        // Only for as long as a stop can take. If it still runs then, it never got the stop command, and its end is one like any other.
        private async void WaitForEnd(ServerTable server, Process p)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.Ending = true;

            int seconds = ServerStop.MaximumSeconds;
            try
            {
                var config = new ServerConfig(server.ID);
                seconds = ServerStop.GetSeconds(config.StopTimeout, GameServer.Data.Class.Get(server.Game, config, Plugins));
            }
            catch (Exception) { } // A broken plugin, then the longest time
            await Task.Delay(seconds * 1000 + EndExtraMs);

            if (Closed || !metadata.Ending || !ReferenceEquals(metadata.Process, p)) { return; }
            metadata.Ending = false;
            metadata.Run.ComesBack = false;
            metadata.Run.Closed = false;
            SaveRun(server);
        }

        public async void AutoStart()
        {
            foreach (var (server, notes) in _toStart.ToList())
            {
                ServerMetadata metadata = Metadata(server);
                bool auto = notes == START_NOTES;
                if (auto && !metadata.AutoStart) // Switched off while the others started
                {
                    if (metadata.Operation == null && metadata.ServerStatus == ServerStatus.Stopped) { SetWanted(server, false, Sender.AutoStart, "no auto start"); }
                    continue;
                }

                try
                {
                    Answer answer = await Start(server, Sender.AutoStart, notes);

                    if (answer.Done && auto && metadata.DiscordAlert && metadata.AutoStartAlert)
                    {
                        await ServerAlerts.Send(server, Alert.AutoStarted);
                        metadata.LatestAlert = metadata.ServerStatus;
                    }
                }
                catch (Exception e) { Report(server, e); } // The ones after it still have to start
            }
            _toStart.Clear();
        }

        // Some games write their console into a file. For those the output goes on after a restart of WindowsGSM,
        // and commands reach the console window.
        private void ResumeConsole(ServerTable server, Process p)
        {
            try
            {
                var config = new ServerConfig(server.ID);
                if (config.EmbedConsole && GameServer.Data.Class.Get(server.Game, config, Plugins) is IConsoleResume game && game.ResumeConsole(p))
                {
                    Metadata(server).PickedUp = false;
                }
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The console output could not be continued. {e.Message}");
            }
        }
    }
}

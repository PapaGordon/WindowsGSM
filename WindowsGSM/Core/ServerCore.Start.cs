using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Query;
using WindowsGSM.Installer;
using static WindowsGSM.Functions.NativeWindow;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    public partial class ServerCore
    {
        // Finds the server window, then keeps it in line with Toggle Console.
        // SRCDS shows its console again shortly after the start, hiding it once isn't enough.
        private static async Task WatchWindow(Process process, string serverId, string title)
        {
            // A server whose output WindowsGSM shows can still open a console, Unreal Engine servers do with -log.
            // That window stays hidden but has to be known, the stop goes there.
            bool embedded = process.StartInfo.RedirectStandardOutput;
            if (process.StartInfo.CreateNoWindow && !embedded) return;
            int id = int.Parse(serverId);
            try
            {
                IntPtr window = IntPtr.Zero;
                for (int attempt = 0; !process.HasExited; attempt++)
                {
                    // until the server was stopped or replaced by a restart
                    if (!_serverMetadata.TryGetValue(id, out var metadata) || metadata.Process != process) return;
                    // follow a handle a game module (DayZ, Arma 3) found on its own
                    if (metadata.MainWindow != IntPtr.Zero && metadata.MainWindow != window && IsWindow(metadata.MainWindow)) window = metadata.MainWindow;
                    if (window == IntPtr.Zero || !IsWindow(window))
                    {
                        // give up after 15 seconds, like before
                        if (window == IntPtr.Zero && attempt >= 60) return;
                        process.Refresh();
                        window = metadata.MainWindow != IntPtr.Zero && IsWindow(metadata.MainWindow) ? metadata.MainWindow : process.MainWindowHandle;
                        if (window != IntPtr.Zero)
                        {
                            metadata.MainWindow = window;
                            ServerStop.RememberWindow(process, window);
                            ServerCache.SaveWindowsIntPtr(serverId, window);
                            SetWindowText(window, title);
                            ShowWindow(window, metadata.ShowConsole && !embedded ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
                        }
                    }
                    else if (IsWindowVisible(window) != (metadata.ShowConsole && !embedded))
                    {
                        ShowWindow(window, metadata.ShowConsole && !embedded ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
                    }
                    await Task.Delay(250);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private async Task<dynamic> BeginStart(ServerTable server, Operation operation)
        {
            ServerMetadata metadata = Metadata(server);
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), Plugins);
            if (gameServer == null)
            {
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + $"The plugin for {server.Game} is missing or failed to load. Check it under Plugins.");
                return null;
            }

            await EndAllRunningProcess(server.ID);
            await Task.Delay(500);
            string leftOver = await FindLeftOver(server.ID);
            if (leftOver != null)
            {
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + leftOver);
                return null;
            }

            if (!await UpdateFirewall(server, (string)gameServer.StartPath)
                && !metadata.AutoFirewall)
            {
                Log(server.ID, "Server: Failed to start | Automatic firewall rule could not be removed");
                return null;
            }

            if (operation.Killed) { return null; }

            metadata.MainWindow = IntPtr.Zero;
            ServerCache.SaveWindowsIntPtr(server.ID, IntPtr.Zero);
            // A game that doesn't offer its console inside WindowsGSM runs in its own window, whatever an older setting says
            gameServer.AllowsEmbedConsole = gameServer.AllowsEmbedConsole && metadata.EmbedConsole;
            Process p = null;
            string startError = null;
            try
            {
                using (await ServerStop.BeginStartAsync())
                {
                    p = await gameServer.Start();
                }
            }
            catch (Exception e)
            {
                startError = e.Message;
            }

            if (p == null)
            {
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + (startError ?? (string)gameServer.Error));

                return null;
            }

            // Kill, while the game was still getting ready
            if (operation.Killed)
            {
                ServerStop.Kill(p);
                return null;
            }

            metadata.Process = p;
            metadata.PickedUp = false;
            metadata.ExitCodeUnknown = false;
            // The start of the process itself. A log the server creates in its first moments is never older than that.
            metadata.StartedAt = GetStartTime(p) ?? DateTime.UtcNow;
            p.Exited += (sender, e) => OnExited(server, p);

            var task = WatchWindow(p, server.ID, server.Name);

            // already exited right after the start, ShowWindow has nothing to work on then
            if (ServerStop.HasExited(p))
            {
                metadata.Process = null;

                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] Exit Code: " + p.ExitCode.ToString());
                if (CrashGuard.Explain(p.ExitCode) != null) { Log(server.ID, CrashGuard.Explain(p.ExitCode)); }

                return null;
            }

            try
            {
                Functions.CPU.Priority.SetProcessWithPriority(p, Functions.CPU.Priority.GetPriorityInteger(metadata.CPUPriority));
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The priority could not be set. ({e.Message})");
            }

            try
            {
                p.ProcessorAffinity = Functions.CPU.Affinity.GetAffinityIntPtr(metadata.CPUAffinity);
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The CPU cores could not be set. ({e.Message})");
            }

            ServerCache.SavePID(server.ID, p.Id);
            try
            {
                ServerCache.SaveProcessName(server.ID, p.ProcessName);

                SetWindowText(p.MainWindowHandle, server.Name);

                // A console that a server opens next to the output WindowsGSM shows stays hidden
                bool show = metadata.ShowConsole && !p.StartInfo.RedirectStandardOutput;
                ShowWindow(p.MainWindowHandle, show ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
            }
            catch (InvalidOperationException)
            {
                // The server has already closed again, see NoticeEarlyExit
            }

            StartAutoUpdateCheck(server);

            StartSchedule(server);

            StartQuery(server);

            return gameServer;
        }

        // For every start that nobody clicked. A server that doesn't come up counts as crashed: with "Restart after a crash"
        // it gets more tries, and either way Discord hears about it. Null when it stays off.
        private async Task<dynamic> BeginStartUnattended(ServerTable server, Operation operation)
        {
            ServerMetadata metadata = Metadata(server);
            while (!Closed)
            {
                dynamic gameServer = await TryBeginStart(server, operation);
                if (gameServer != null) { return gameServer; }
                if (WasKilled(server, operation)) { return null; }

                metadata.CrashGuard.ReportCrash(TimeSpan.Zero);
                if (!metadata.AutoRestart || !metadata.CrashGuard.MayRestart || Closing)
                {
                    SetState(server, ServerStatus.Stopped, crashed: true);
                    if (!metadata.CrashGuard.MayRestart) { Log(server.ID, $"[NOTICE] The server failed to start {metadata.CrashGuard.Crashes} times in a row. WindowsGSM won't try again. Check the game's own log, then start it by hand."); }
                    if (metadata.DiscordAlert && metadata.CrashAlert) { await ServerAlerts.Send(server, Alert.NotStarted); }
                    return null;
                }

                SetState(server, ServerStatus.Restarting);
                Log(server.ID, $"[NOTICE] The server didn't start. Trying again in {START_AGAIN_SECONDS} seconds (try {metadata.CrashGuard.Crashes + 1} of {CrashGuard.MaxCrashes}).");

                using (metadata.NextTry = new CancellationTokenSource())
                {
                    try { await Task.Delay(START_AGAIN_SECONDS * 1000, metadata.NextTry.Token); }
                    catch (OperationCanceledException) { }
                }
                metadata.NextTry = null;

                if (WasKilled(server, operation)) { return null; }
                if (!metadata.AutoRestart || Closing)
                {
                    Log(server.ID, "Server: Stopped");
                    SetState(server, ServerStatus.Stopped);
                    return null;
                }
            }

            return null;
        }

        // An error on the way, a locked WindowsGSM.cfg for example, must not leave the server on "Starting" with its buttons locked
        private async Task<dynamic> TryBeginStart(ServerTable server, Operation operation)
        {
            try
            {
                return await BeginStart(server, operation);
            }
            catch (Exception e) when (ServerStop.HasExited(Metadata(server).Process))
            {
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + e.Message);
                return null;
            }
        }

        // Kill, while there was no process to end
        private bool WasKilled(ServerTable server, Operation operation)
        {
            if (!operation.Killed) { return false; }

            Log(server.ID, "Server: Killed");
            SetState(server, ServerStatus.Stopped);
            return true;
        }

        private const int START_AGAIN_SECONDS = 10;

        // While something is being done with a server nobody looks whether it ended. This looks once that is over.
        private void NoticeEarlyExit(ServerTable server)
        {
            Process p = Metadata(server).Process;
            if (p != null && ServerStop.HasExited(p)) { OnExited(server, p); }
        }

        private static DateTime? GetStartTime(Process p)
        {
            try { return p.StartTime.ToUniversalTime(); }
            catch { return null; }
        }

        // notes: with them WindowsGSM starts it by itself, without them somebody clicked and sees what happens
        public async Task<Answer> Start(ServerTable server, Sender by, string notes = "")
        {
            ServerMetadata metadata = Metadata(server);

            // "Start all servers" can take minutes. This one may be in the archive by now.
            if (Servers.All(s => s.ID != server.ID)) { return Answer.No("The server isn't in the list."); }
            if (Closing) { return Answer.No("WindowsGSM is closing."); }

            Answer answer = await Do(server, Job.Start, by, async operation =>
            {
                string error = string.Empty;
                if (!string.IsNullOrWhiteSpace(server.IP) && !IsValidIPAddress(server.IP))
                {
                    error += " IP address is not valid.";
                }

                if (!string.IsNullOrWhiteSpace(server.Port) && !IsValidPort(server.Port))
                {
                    error += " Port number is not valid.";
                }

                if (error != string.Empty)
                {
                    Log(server.ID, "Server: Failed to start");
                    Log(server.ID, "[ERROR]" + error);

                    return false;
                }

                ReloadSettings(server);
                metadata.CrashGuard.Reset();

                if (metadata.BackupOnStart)
                {
                    await RunBackup(server, " | Backup on start");
                }

                if (metadata.UpdateOnStart && !operation.Killed)
                {
                    await RunUpdate(server, " | Update on start");
                }

                if (WasKilled(server, operation)) { return false; }
                if (Closing)
                {
                    SetState(server, ServerStatus.Stopped);
                    return false;
                }

                // The output of the last run stays readable until here
                metadata.ServerConsole.Clear();
                Log(server.ID, "Action: Start" + notes);
                SetState(server, ServerStatus.Starting);

                dynamic gameServer;
                if (notes.Length > 0)
                {
                    gameServer = await BeginStartUnattended(server, operation);
                }
                else
                {
                    gameServer = await TryBeginStart(server, operation);
                    if (gameServer == null && !WasKilled(server, operation)) { SetState(server, ServerStatus.Stopped); }
                }
                if (gameServer == null) { return false; }

                IsUp(server, gameServer, "Server: Started");
                return true;
            });

            return StillUp(server, answer);
        }

        private void IsUp(ServerTable server, dynamic gameServer, string line)
        {
            Log(server.ID, line);
            if (!string.IsNullOrWhiteSpace(gameServer.Notice))
            {
                Log(server.ID, "[Notice] " + gameServer.Notice);
            }
            SetState(server, ServerStatus.Started, pid: ServerCache.GetPID(server.ID));
        }

        // Before every start, somebody could have edited WindowsGSM.cfg
        private void ReloadSettings(ServerTable server)
        {
            try
            {
                if (File.Exists(ServerPath.GetServersConfigs(server.ID, "WindowsGSM.cfg"))) { ReadSettings(new ServerConfig(server.ID)); }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log(server.ID, $"[NOTICE] WindowsGSM.cfg couldn't be read, so the settings from before still count. {e.Message}");
            }
        }

        public async void AutoStart()
        {
            foreach (ServerTable server in Servers.ToList())
            {
                ServerMetadata metadata = Metadata(server);

                if (metadata.AutoStart && metadata.ServerStatus == ServerStatus.Stopped)
                {
                    await Start(server, Sender.AutoStart, " | Auto start");

                    if (metadata.ServerStatus == ServerStatus.Started)
                    {
                        if (metadata.DiscordAlert && metadata.AutoStartAlert)
                        {
                            await ServerAlerts.Send(server, Alert.AutoStarted);
                            metadata.LatestAlert = metadata.ServerStatus;
                        }
                    }
                }
            }
        }

        // A Minecraft server that still runs although WindowsGSM lost it. Null if there is none.
        private static async Task<string> FindLeftOver(string serverId)
        {
            string holder = null;
            for (int look = 0; look < 5; look++) // One that just ended needs a moment
            {
                if (look > 0) { await Task.Delay(1000); }
                holder = await Task.Run(() => WorldLock.FindHolder(ServerPath.GetServersServerFiles(serverId)));
                if (holder == null) { return null; }
            }

            return $"{holder} still has the world of this server open. That's most likely the server itself, still running from before. End it in Task Manager, then try again.";
        }

        private async Task EndAllRunningProcess(string serverId)
        {
            await Task.Run(() =>
            {
                // processes that run from this server's folder
                var processes = (from p in Process.GetProcesses()
                                 where ((Predicate<Process>)(p_ =>
                                 {
                                     try
                                     {
                                         return p_.MainModule.FileName.Contains(Path.Combine(WGSM_PATH, "servers", serverId) + "\\");
                                     }
                                     catch
                                     {
                                         return false;
                                     }
                                 }))(p)
                                 select p).ToList();

                foreach (var process in processes)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                    }
                }
            });
        }

        public async Task<bool> UpdateFirewall(ServerTable server, string startPath)
        {
            var metadata = Metadata(server);
            await metadata.FirewallLock.WaitAsync();
            try
            {
                var settings = new ServerConfig(server.ID)
                {
                    ServerGame = server.Game,
                    AutoFirewall = metadata.AutoFirewall
                };
                return await ServerFirewall.Synchronize(settings, startPath,
                    async (programPath, enabled) =>
                    {
                        var firewall = new WindowsFirewall(Path.GetFileName(programPath), programPath);
                        bool success = await firewall.SetEnabled(enabled);
                        if (!success) Log(server.ID, $"[ERROR] Firewall rules: {firewall.Error}");
                        return success;
                    },
                    async (rule, enabled) =>
                    {
                        var firewall = new WindowsFirewall(rule.Name, string.Empty);
                        bool success = await firewall.SetPortEnabled(rule, enabled);
                        if (!success) Log(server.ID, $"[ERROR] Firewall rules: {firewall.Error}");
                        return success;
                    });
            }
            catch (Exception ex)
            {
                Log(server.ID, $"[ERROR] Firewall rules: {ex.Message}");
                return false;
            }
            finally
            {
                metadata.FirewallLock.Release();
            }
        }

        // Servers that ran on while WindowsGSM was closed
        public void PickUpServers()
        {
            foreach (var server in Servers.ToList())
            {
                ServerMetadata metadata = Metadata(server);
                var lastState = ServerCache.GetState(server.ID);
                if (lastState == ServerCache.State.Crashed) { SetState(server, ServerStatus.Stopped, crashed: true); }

                int pid = ServerCache.GetPID(server.ID);
                if (pid != -1)
                {
                    Process p = null;
                    try
                    {
                        p = Process.GetProcessById(pid);
                    }
                    catch (ArgumentException)
                    {
                        // No such process
                    }

                    string pName = ServerCache.GetProcessName(server.ID);
                    if (p != null && !string.IsNullOrWhiteSpace(pName) && p.ProcessName == pName)
                    {
                        metadata.Process = p;
                        metadata.PickedUp = true;
                        metadata.StartedAt = GetStartTime(p);
                        SetState(server, ServerStatus.Started);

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

                        p.Exited += (sender, e) => OnExited(server, p);
                        // Without this it's only noticed once something asks the process. Windows doesn't always allow it.
                        try { p.EnableRaisingEvents = true; }
                        catch (Exception) { }
                        ResumeConsole(server, p);

                        StartAutoUpdateCheck(server);
                        StartSchedule(server);
                        StartQuery(server);
                    }
                    else if (lastState == ServerCache.State.Running)
                    {
                        // Nobody saw how it ended: a crash, a shutdown by the game itself or a restart of the computer
                        SetState(server, ServerStatus.Stopped);
                        Log(server.ID, "[NOTICE] The server was running when WindowsGSM was last open. It has ended since then.");
                    }
                }
            }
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

        private static bool IsValidIPAddress(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
            {
                return false;
            }

            string[] splitValues = ip.Split('.');
            if (splitValues.Length != 4)
            {
                return false;
            }

            return splitValues.All(r => byte.TryParse(r, out byte tempForParsing));
        }

        private static bool IsValidPort(string port)
        {
            if (!int.TryParse(port, out int portnum))
            {
                return false;
            }

            return portnum > 1 && portnum < 65535;
        }
    }
}

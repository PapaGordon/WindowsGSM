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
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    public partial class ServerCore
    {
        public async Task<Answer> Restart(ServerTable server, Sender by) => StillUp(server, await Restart(server, by, RestartReason.ByHand));

        // Every restart goes this way: stop, backup, update, start. What a reason leaves out is in its table.
        // prepare: what comes before anything else, once the server is taken
        // install: installs the update that is the reason
        public async Task<Answer> Restart(ServerTable server, Sender by, RestartReason reason, Func<Task> prepare = null, Func<Task> install = null)
        {
            ServerMetadata metadata = Metadata(server);

            // The server isn't taken yet, until the time is up it can still be stopped or restarted
            if (reason.WarnsPlayers && !await CountDownToRestart(server, metadata.Process)) { return Answer.No("Not now."); }

            Answer answer = await Do(server, Job.Restart, by, async operation =>
            {
                Process p = metadata.Process;
                if (p == null) { return false; }
                metadata.Process = null;
                metadata.Run.ComesBack = true;
                SetWanted(server, true, by, "restart");

                // For an update the log says why, two lines further up
                if (!reason.HasEnded && !reason.IsUpdate) { Log(server.ID, "Action: Restart"); }
                SetState(server, reason.IsUpdate ? ServerStatus.Stopping : ServerStatus.Restarting);
                if (prepare != null) { await prepare(); }

                if (!reason.HasEnded)
                {
                    await BeginStop(server, p, reason.CountsAsCrash);
                    if (!ServerStop.HasExited(p)) { ServerStop.Kill(p); }
                    if (reason.ClearsConsole) { metadata.ServerConsole.Clear(); }
                    await Task.Delay(500);
                }

                ReloadSettings(server);

                if (reason.HasEnded && metadata.BackupOnStart && !metadata.CrashGuard.MayBackup)
                {
                    Log(server.ID, "[NOTICE] Backup on start skipped because the server closed again right after a restart. This keeps your older backups from being replaced.");
                }
                else if (reason.HasEnded && metadata.BackupOnStart && !operation.Killed)
                {
                    await RunBackup(server, " | Backup on start");
                }

                // An update that waited for the next restart goes in with it
                bool waiting = metadata.UpdateWaiting;
                metadata.UpdateWaiting = false;
                if (operation.Killed) { }
                else if (reason.IsUpdate)
                {
                    SetState(server, ServerStatus.Updating);
                    await install();
                }
                else if (waiting || metadata.UpdateOnStart || metadata.Run.UpdateAgain)
                {
                    bool updated = await RunUpdate(server, waiting ? " | Auto update" : metadata.UpdateOnStart ? " | Update on start" : UPDATE_AGAIN_NOTES);
                    if (waiting && !updated) { ReportFailedUpdate(server); }
                }

                SetState(server, reason.IsUpdate ? ServerStatus.Starting : ServerStatus.Restarting);
                var gameServer = await BeginStartUnattended(server, operation);
                if (gameServer == null) { return false; }

                IsUp(server, gameServer, reason.Line);
                return true;
            }, reason.Why);

            if (answer.Done && metadata.ServerStatus == ServerStatus.Started && metadata.DiscordAlert && reason.Tells(metadata))
            {
                // One that keeps crashing would write all the time
                if (!reason.HasEnded || CheckWebhookThreshold(ref metadata.LastAutoRestartAlert))
                {
                    await ServerAlerts.Send(server, reason.Alert);
                    metadata.LatestAlert = ServerStatus.Restarted;
                }
            }

            return answer;
        }

        // It can have ended again already
        private static Answer StillUp(ServerTable server, Answer answer)
        {
            return answer.Done && Metadata(server).ServerStatus != ServerStatus.Started ? Answer.Failed : answer;
        }

        private async void OnExited(ServerTable server, Process exited)
        {
            ServerMetadata metadata = Metadata(server);

            if (Closed) { return; }

            // DayZ can return exit code -1 after a clean shutdown too, its log tells the two apart.
            // Read here, before the thread of the core does its part, so a slow disk doesn't hold up everything else.
            bool cleanLog = false;
            try
            {
                if (DayZShutdown.AppliesTo(server.Game))
                {
                    DateTime? startedAt = null;
                    bool wasRunning = Run(() =>
                    {
                        startedAt = metadata.StartedAt;
                        return metadata.ServerStatus == ServerStatus.Started && ReferenceEquals(metadata.Process, exited);
                    });
                    if (wasRunning)
                    {
                        cleanLog = DayZShutdown.EndedCleanly(ServerPath.GetServersServerFiles(server.ID), new ServerConfig(server.ID).ServerParam, startedAt);
                    }
                }
            }
            catch (Exception) { /* Without the log the exit code decides, as for every other game */ }

            // Nobody waits for this one. An error that gets out of here would end WindowsGSM.
            try
            {
                Task handled = Run(() => HandleExit(server, exited, cleanLog));
                if (handled != null) { await handled; }
            }
            catch (Exception e)
            {
                try { Run(() => Report(server, e)); }
                catch (Exception) { } // WindowsGSM is closing, or the log is what failed
            }
        }

        private async Task HandleExit(ServerTable server, Process exited, bool cleanLog)
        {
            ServerMetadata metadata = Metadata(server);

            // Closing for an update of WindowsGSM: the next version starts it again, not both
            if (Closed) { return; }

            // Whoever is working on the server right now looks at that himself, see NoticeEarlyExit
            if (metadata.Operation == null && metadata.ServerStatus == ServerStatus.Started && ReferenceEquals(metadata.Process, exited))
            {
                if (metadata.Ending) { await FinishCutOff(server); return; }

                // A server that shut itself down has not crashed, but is started again like one
                int? exitCode = metadata.ExitCodeUnknown ? null : ServerStop.GetExitCode(exited);
                CrashGuard crashGuard = metadata.CrashGuard;
                TimeSpan? ranFor = DateTime.UtcNow - metadata.StartedAt;
                bool closedItself = CrashGuard.IsCleanExit(exitCode, ranFor) || (cleanLog && CrashGuard.RanLongEnough(ranFor));
                if (closedItself) { crashGuard.ReportCleanExit(ranFor); } else { ReportCrash(metadata); }
                bool gaveUp = metadata.AutoRestart && !crashGuard.MayRestart;
                bool wanted = metadata.Run.Wanted; // Not if WindowsGSM ended while it stopped this server and that never got through, see TakeOver
                bool autoRestart = metadata.AutoRestart && !gaveUp && wanted;
                if (closedItself)
                {
                    Log(server.ID, "Server: Closed on its own");
                    Log(server.ID, exitCode != 0
                        ? $"[NOTICE] The server shut itself down{(exitCode.HasValue ? $" (exit code {exitCode})" : string.Empty)}: its log ends with \"{DayZShutdown.Marker}\". DayZ doesn't always return exit code 0 after a shutdown, so WindowsGSM goes by the log. That happens after #shutdown, a mod that restarts the server or a restart schedule. WindowsGSM does not count it as a crash."
                        : "[NOTICE] The server shut itself down (exit code 0). That happens after a shutdown command in the game, a mod that restarts the server or the game's own restart schedule. WindowsGSM does not count it as a crash.");
                }
                else
                {
                    Log(server.ID, exitCode.HasValue ? $"Server: Crashed | Exit code {exitCode}" : "Server: Crashed");
                    if (CrashGuard.Explain(exitCode) != null) { Log(server.ID, CrashGuard.Explain(exitCode)); }
                }
                if (gaveUp)
                {
                    Log(server.ID, closedItself
                        ? $"[NOTICE] The server closed on its own {crashGuard.QuickExits} times in a row and never ran longer than {CrashGuard.ShortRun.TotalMinutes} minutes. WindowsGSM won't start it again. Check the game's own log, then start it by hand."
                        : $"[NOTICE] The server crashed {crashGuard.Crashes} times in a row and never ran longer than {CrashGuard.ShortRun.TotalMinutes} minutes after a restart. WindowsGSM will not restart it again. Check the game's own log, then start it by hand.");
                }

                async Task Tell()
                {
                    if ((closedItself && !gaveUp) || !metadata.DiscordAlert || !metadata.CrashAlert) { return; }
                    if (CheckWebhookThreshold(ref metadata.LastCrashAlert) || metadata.LatestAlert != ServerStatus.Crashed || gaveUp)
                    {
                        await ServerAlerts.Send(server, gaveUp ? (closedItself ? Alert.KeepsClosing : Alert.GaveUp) : Alert.Crashed);
                        metadata.LatestAlert = ServerStatus.Crashed;
                    }
                }

                if (!autoRestart)
                {
                    if (wanted && !Closing) { SetWanted(server, false, closedItself ? Sender.Server : Sender.Crash, closedItself ? "closed itself" : "crash"); }
                    metadata.Process = null; // Before the alert, the server can be started again while that is sent
                    SetState(server, ServerStatus.Stopped, crashed: !closedItself);
                    Record(server, "end", Sender.Server, closedItself ? "closed on its own" : "crashed", exitCode.HasValue ? $"exit code {exitCode}" : null);
                    await Tell();
                    return;
                }

                RestartReason reason = closedItself ? RestartReason.ClosedItself : RestartReason.Crash;
                await Restart(server, reason.By, reason, Tell);
            }
        }

        // WindowsGSM ended while it stopped this server. Now it's down, and what was meant to come next can go on.
        private async Task FinishCutOff(ServerTable server)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.Ending = false;
            Log(server.ID, "Server: Stopped");
            bool startsAgain = metadata.Run.StartsAgain(metadata.AutoStart);
            if (startsAgain && !Closing)
            {
                await Restart(server, RestartReason.CutOff.By, RestartReason.CutOff);
                return;
            }

            if (metadata.Run.Wanted && !startsAgain) { SetWanted(server, false, Sender.Window, "no auto start"); }
            metadata.Process = null;
            metadata.Run.ComesBack = false;
            SaveProcess(server, null);
            SetState(server, ServerStatus.Stopped);
            Record(server, "end", Sender.Server, "stopped");
        }

        private static void ReportCrash(ServerMetadata metadata)
        {
            metadata.CrashGuard.ReportCrash(DateTime.UtcNow - metadata.StartedAt);
        }

        private const long _webhookThresholdTimeInMs = 6000 * 5;

        private bool CheckWebhookThreshold(ref long lastWebhookTimeInMs)
        {
            bool ret = false;
            //init counter
            if (lastWebhookTimeInMs == 0)
            {
                lastWebhookTimeInMs = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                return true;
            }
            if ((DateTimeOffset.Now.ToUnixTimeMilliseconds() - lastWebhookTimeInMs) > _webhookThresholdTimeInMs)
                ret = true;

            //reset counter
            lastWebhookTimeInMs = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            return ret;
        }
    }
}

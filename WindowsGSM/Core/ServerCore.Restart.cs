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
        public async Task<Answer> Restart(ServerTable server, Sender by)
        {
            Answer answer = await Do(server, Job.Restart, by, async operation =>
            {
                ServerMetadata metadata = Metadata(server);
                bool afterHang = by == Sender.Hang;
                Process p = metadata.Process;
                if (p == null) { return false; }

                metadata.Process = null;

                Log(server.ID, "Action: Restart");
                SetState(server, ServerStatus.Restarting);

                await BeginStop(server, p, afterHang);
                if (!afterHang) { metadata.ServerConsole.Clear(); }

                await Task.Delay(500);

                if (metadata.UpdateOnStart && !operation.Killed)
                {
                    await RunUpdate(server, " | Update on start");
                    SetState(server, ServerStatus.Restarting);
                }

                await Task.Delay(500);

                return await ComeBack(server, operation, "Server: Restarted");
            });

            return StillUp(server, answer);
        }

        // It can have ended again already
        private static Answer StillUp(ServerTable server, Answer answer)
        {
            return answer.Done && Metadata(server).ServerStatus != ServerStatus.Started ? Answer.Failed : answer;
        }

        // The end of every restart. line: what the log says once the server is up.
        private async Task<bool> ComeBack(ServerTable server, Operation operation, string line)
        {
            var gameServer = await BeginStartUnattended(server, operation);
            if (gameServer == null) { return false; }

            Log(server.ID, line);
            if (!string.IsNullOrWhiteSpace(gameServer.Notice))
            {
                Log(server.ID, "[Notice] " + gameServer.Notice);
            }
            SetState(server, ServerStatus.Started, pid: ServerCache.GetPID(server.ID));
            return true;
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

            Task handled = Run(() => HandleExit(server, exited, cleanLog));
            if (handled != null) { await handled; }
        }

        private async Task HandleExit(ServerTable server, Process exited, bool cleanLog)
        {
            ServerMetadata metadata = Metadata(server);

            // Closing for an update of WindowsGSM: the next version starts it again, not both
            if (Closed) { return; }

            // Whoever is working on the server right now looks at that himself, see NoticeEarlyExit
            if (metadata.Operation == null && metadata.ServerStatus == ServerStatus.Started && ReferenceEquals(metadata.Process, exited))
            {
                // A server that shut itself down has not crashed, but is started again like one
                int? exitCode = metadata.ExitCodeUnknown ? null : ServerStop.GetExitCode(exited);
                CrashGuard crashGuard = metadata.CrashGuard;
                TimeSpan? ranFor = DateTime.UtcNow - metadata.StartedAt;
                bool closedItself = CrashGuard.IsCleanExit(exitCode, ranFor) || (cleanLog && CrashGuard.RanLongEnough(ranFor));
                if (closedItself) { crashGuard.ReportCleanExit(ranFor); } else { ReportCrash(metadata); }
                bool gaveUp = metadata.AutoRestart && !crashGuard.MayRestart;
                bool autoRestart = metadata.AutoRestart && !gaveUp;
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
                    metadata.Process = null; // Before the alert, the server can be started again while that is sent
                    SetState(server, ServerStatus.Stopped, crashed: !closedItself);
                    await Tell();
                    return;
                }

                Answer answer = await Do(server, Job.Restart, Sender.Crash, async operation =>
                {
                    metadata.Process = null;
                    SetState(server, ServerStatus.Restarting);
                    await Tell();

                    if (metadata.BackupOnStart && !crashGuard.MayBackup)
                    {
                        Log(server.ID, "[NOTICE] Backup on start skipped because the server closed again right after a restart. This keeps your older backups from being replaced.");
                    }
                    else if (metadata.BackupOnStart && !operation.Killed)
                    {
                        await RunBackup(server, " | Backup on start");
                    }

                    if (metadata.UpdateOnStart && !operation.Killed)
                    {
                        await RunUpdate(server, " | Update on start");
                    }

                    SetState(server, ServerStatus.Restarting);

                    // After its own shutdown that's the reason. "Restart after a crash" would read like a crash that never happened.
                    return await ComeBack(server, operation, closedItself ? "Server: Started | Closed on its own" : "Server: Started | Restart after a crash");
                });

                if (answer.Done && metadata.DiscordAlert && metadata.AutoRestartAlert)
                {
                    // Webhook_Start only if there was no retry in the last X min
                    if (CheckWebhookThreshold(ref metadata.LastAutoRestartAlert))
                    {
                        await ServerAlerts.Send(server, closedItself ? Alert.ClosedAndRestarted : Alert.CrashedAndRestarted);
                        metadata.LatestAlert = metadata.ServerStatus;
                    }
                }
            }
        }

        public async Task RestartOnSchedule(ServerTable server)
        {
            ServerMetadata metadata = Metadata(server);
            Answer answer = await Do(server, Job.Restart, Sender.Schedule, async operation =>
            {
                Process p = metadata.Process;
                if (p == null) { return false; }

                Log(server.ID, "Action: Restart");
                SetState(server, ServerStatus.Restarting);

                await BeginStop(server, p);

                // an update that waited for this restart goes in with it
                bool waiting = metadata.UpdateWaiting;
                metadata.UpdateWaiting = false;
                if ((waiting || metadata.UpdateOnStart) && !operation.Killed)
                {
                    bool updated = await RunUpdate(server, waiting ? " | Auto update" : " | Update on start");
                    if (waiting && !updated) { ReportFailedUpdate(server); }
                    SetState(server, ServerStatus.Restarting);
                }

                return await ComeBack(server, operation, "Server: Restarted | Scheduled restart");
            });

            if (answer.Refused != null) { Log(server.ID, $"[NOTICE] The scheduled restart was skipped. {answer.Refused}"); }
            if (answer.Done && metadata.DiscordAlert && metadata.RestartCrontabAlert)
            {
                await ServerAlerts.Send(server, Alert.ScheduledRestart);
                metadata.LatestAlert = ServerStatus.Restarted;
            }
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

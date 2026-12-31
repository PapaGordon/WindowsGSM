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
        // {0} seconds
        private const string STOP_WAITING_TEXT = "[NOTICE] Waiting for the server to save and close (time limit: {0} seconds)";
        private const string STOP_TIMEOUT_TEXT = "[NOTICE] The server did not close within {0} seconds, so WindowsGSM ended its process. Changes since the last save may be lost.";
        private const string STOP_LEFT_OPEN_TEXT = "[NOTICE] The server finished shutting down, but its program stayed open. WindowsGSM closed it.";
        private const string STOP_ENDED_TEXT = "[NOTICE] This game has no way to shut down in order, so WindowsGSM ended its process.";
        private const string STOP_KILLED_TEXT = "[NOTICE] The server did not shut down normally. Its process was ended by force. Changes since the last save may be lost.";

        // Most games get their stop command typed into their console window, and Windows only finds visible windows.
        // If WindowsGSM was restarted while the console was hidden, the command went nowhere and the server was ended
        // after its time limit. Minimized is visible enough.
        private static void MakeWindowFindable(Process p, IntPtr window)
        {
            try
            {
                if (p.HasExited || p.MainWindowHandle != IntPtr.Zero) { return; }
                if (window == IntPtr.Zero || !IsWindow(window)) { return; }

                // The stored handle could belong to another program by now
                GetWindowThreadProcessId(window, out uint owner);
                if (owner != (uint)p.Id) { return; }

                ShowWindow(window, WindowShowStyle.ShowMinNoActivate);
                p.Refresh();
                _ = p.MainWindowHandle; // Looks for the window now and keeps the result
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        // afterHang: the server hangs. Counts like a crash, the row of crashes goes on.
        private async Task<bool> BeginStop(ServerTable server, Process p, bool afterHang = false)
        {
            // The game classes need the server's config to find their log and RCON settings.
            // First of all, because this is what can go wrong. Then the server is still as it was, see Do.
            var serverConfig = new ServerConfig(server.ID);
            object gameServer = GameServer.Data.Class.Get(server.Game, serverConfig, Plugins);
            int seconds = ServerStop.GetSeconds(serverConfig.StopTimeout, gameServer);

            ServerMetadata metadata = Metadata(server);
            if (!afterHang) { metadata.CrashGuard.Reset(); }
            metadata.Process = null;
            metadata.StoppingProcess = p;
            MakeWindowFindable(p, metadata.MainWindow);
            bool timedOut = false, leftOpen = false;
            var watch = Stopwatch.StartNew();
            DateTime stopRequested = DateTime.UtcNow;

            try
            {
                Task stop;
                try
                {
                    stop = ((dynamic)gameServer).Stop(p);
                }
                catch (Exception)
                {
                    stop = Task.Run(() => ServerStop.RequestOrKill(p)); // most likely no stop function, try a graceful Windows shutdown
                }

                bool noticeSent = false;
                long stopSentAt = -1;
                while (!ServerStop.HasExited(p))
                {
                    if (stop.IsFaulted)
                    {
                        // most likely a server WindowsGSM picked up while it was running, its console can't be used
                        stop = Task.Run(() => ServerStop.RequestOrKill(p));
                    }

                    if (stop.IsCompleted && stopSentAt < 0)
                    {
                        stopSentAt = watch.ElapsedMilliseconds;
                    }

                    if (!noticeSent && watch.ElapsedMilliseconds > 15000)
                    {
                        Log(server.ID, string.Format(STOP_WAITING_TEXT, seconds));
                        noticeSent = true;
                    }

                    // The server says in its log that it is done, but its program stays open. Seen with Outlaws of the Old West.
                    if (stopSentAt >= 0 && watch.ElapsedMilliseconds - stopSentAt >= 5000 && ServerStop.SaysItHasShutDown(gameServer, stopRequested))
                    {
                        leftOpen = true;
                        break;
                    }

                    // A save that takes long must not use up the time for closing
                    bool limitReached = stopSentAt >= 0 && watch.ElapsedMilliseconds >= Math.Max(seconds * 1000L, stopSentAt + ServerStop.MinimumAfterStopMs);

                    // A plugin whose stop function never returns must not block the server forever
                    if (limitReached || watch.ElapsedMilliseconds >= seconds * 1000L + ServerStop.HangingStopMs)
                    {
                        timedOut = true;
                        break;
                    }

                    await Task.Delay(500);
                }

                // The stop routine may still be attached to the server's console
                await Task.WhenAny(stop, Task.Delay(5000));
            }
            finally
            {
                SaveProcess(server, null);
                ServerCache.SaveWindowsIntPtr(server.ID, (IntPtr)0);
            }

            if (timedOut || leftOpen)
            {
                ServerStop.Kill(p);
            }

            bool killedByUser = metadata.StoppingProcess == null;
            metadata.StoppingProcess = null;

            if (killedByUser)
            {
                return false;
            }

            if (leftOpen)
            {
                Log(server.ID, STOP_LEFT_OPEN_TEXT);
                return true;
            }

            if (timedOut)
            {
                Log(server.ID, string.Format(STOP_TIMEOUT_TEXT, seconds));
                await SendForcedStopAlert(server);
                return false;
            }

            if (ServerStop.WasForced(p, gameServer))
            {
                // DayZ returns the exit code of a kill after a clean shutdown too, its log tells the two apart
                if (DayZShutdown.AppliesTo(server.Game) && !ServerStop.WasEndedHere(p))
                {
                    DateTime? startedAt = metadata.StartedAt;
                    if (await Task.Run(() => DayZShutdown.EndedCleanly(ServerPath.GetServersServerFiles(server.ID), serverConfig.ServerParam, startedAt))) { return true; }
                }

                if (ServerStop.EndsWithoutShutdown(gameServer))
                {
                    Log(server.ID, STOP_ENDED_TEXT);
                    return true;
                }

                Log(server.ID, STOP_KILLED_TEXT);
                return false;
            }

            return true;
        }

        private async Task SendForcedStopAlert(ServerTable server)
        {
            var metadata = Metadata(server);
            if (!metadata.DiscordAlert || !metadata.CrashAlert) { return; }

            await ServerAlerts.Send(server, Alert.StopTimedOut);
        }

        public Task<Answer> Stop(ServerTable server, Sender by)
        {
            return Do(server, Job.Stop, by, async operation =>
            {
                Process p = Metadata(server).Process;
                if (p == null) { return false; }

                // Closing WindowsGSM stops them all. Which ones run again is decided the next time, see StartupDecision.
                if (!Closing) { SetWanted(server, false, by, "stop"); }
                else
                {
                    RunState run = Metadata(server).Run;
                    run.ComesBack = run.Wanted;
                    run.Closed = true;
                }
                Log(server.ID, "Action: Stop");
                SetState(server, ServerStatus.Stopping);

                await BeginStop(server, p);

                Log(server.ID, "Server: Stopped");
                SetState(server, ServerStatus.Stopped);
                return true;
            }, Closing ? "WindowsGSM is closing" : null);
        }

        public async Task StopAll()
        {
            var stopTasks = new List<Task>();
            foreach (var server in Servers.ToList())
            {
                if (Metadata(server).ServerStatus == ServerStatus.Started)
                {
                    stopTasks.Add(Stop(server, Sender.Window));
                }
            }

            if (stopTasks.Any())
            {
                await Task.WhenAll(stopTasks);
            }
        }

        // Also in the middle of a start, a restart or a stop
        public Answer Kill(ServerTable server, Sender by)
        {
            ServerMetadata metadata = Metadata(server);
            string why = Operation.WhyNot(Job.Kill, metadata.ServerStatus, metadata.Operation);
            Record(server, "kill", by, why == null ? "done" : "refused", why);
            if (why != null) { return Answer.No(why); }

            // While the server saves and closes, the running stop or restart finishes by itself after the kill
            Process stopping = metadata.StoppingProcess;
            if (stopping != null)
            {
                Log(server.ID, "Action: Kill process");
                metadata.StoppingProcess = null;
                ServerStop.Kill(stopping);
                return Answer.Yes;
            }

            // Not up yet, or it didn't come up and gets another try in a few seconds
            if (metadata.Operation != null)
            {
                if (metadata.Operation.Killed || metadata.Operation.Job == Job.Stop) { return Answer.Yes; }

                Log(server.ID, "Action: Kill process");
                metadata.Operation.Killed = true;
                SetWanted(server, false, by, "kill");
                metadata.NextTry?.Cancel();
                return Answer.Yes;
            }

            Process p = metadata.Process;
            if (ServerStop.HasExited(p)) { return Answer.Failed; }

            Log(server.ID, "Action: Kill process");
            SetWanted(server, false, by, "kill");
            ServerStop.Kill(p);

            Log(server.ID, "Server: Killed");
            SetState(server, ServerStatus.Stopped);
            metadata.Process = null;
            return Answer.Yes;
        }
    }
}

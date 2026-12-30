using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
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
        const int UPDATE_INTERVAL_MINUTE = 30;
        const int IP_UPDATE_INTERVAL_MINUTE = 2;

        public async void StartIpCheck()
        {
            await Task.Delay(30000); // first check later, so the servers can start
            while (true)
            {
                await SendCurrentPublicIPs();
                await Task.Delay(60000 * IP_UPDATE_INTERVAL_MINUTE);
            }
        }

        private async Task SendCurrentPublicIPs()
        {
            // Only ask ipinfo.io when a server uses the alert
            if (!_serverMetadata.Values.Any(m => m.DiscordAlert && m.AutoIpUpdateAlert)) { return; }

            string currentPublicIp = await Task.Run(() => GetPublicIP());
            if (string.IsNullOrWhiteSpace(currentPublicIp)) { return; }

            foreach (ServerTable server in Servers.ToList())
            {
                try
                {
                    ServerMetadata metadata = Metadata(server);
                    if (metadata.ServerStatus == ServerStatus.Started || metadata.ServerStatus == ServerStatus.Starting)
                    {

                        if (metadata.DiscordAlert && metadata.AutoIpUpdateAlert)
                        {
                            if (metadata.CurrentPublicIp == string.Empty || metadata.CurrentPublicIp != currentPublicIp)
                            {
                                await ServerAlerts.Send(server, Alert.PublicIp, currentPublicIp);
                                metadata.CurrentPublicIp = currentPublicIp;
                            }
                        }
                    }
                }
                catch (Exception) { }
            }
        }

        public static string GetPublicIP()
        {
            try
            {
                using (var webClient = new WebClient())
                {
                    return webClient.DownloadString("https://ipinfo.io/ip").Replace("\n", string.Empty);
                }
            }
            catch
            {
                return null;
            }
        }

        private async void StartAutoUpdateCheck(ServerTable server)
        {
            ServerMetadata metadata = Metadata(server);
            Process p = metadata.Process;
            metadata.UpdateWaiting = false; // A new start looks for itself

            dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), Plugins);

            if (gameServer == null) { return; }

            string localVersion = null;
            try { localVersion = gameServer.GetLocalBuild(); } catch (Exception) { } // Tried again below

            while (!ServerStop.HasExited(p))
            {
                await Task.Delay(60000 * UPDATE_INTERVAL_MINUTE);

                if (!metadata.AutoUpdate || metadata.ServerStatus == ServerStatus.Updating)
                {
                    continue;
                }

                if (ServerStop.HasExited(p)) { break; }

                string remoteVersion = null;
                try
                {
                    // second try for the local build
                    if (string.IsNullOrWhiteSpace(localVersion)) { localVersion = gameServer.GetLocalBuild(); }
                    remoteVersion = await gameServer.GetRemoteBuild();
                }
                catch (Exception e)
                {
                    Log(server.ID, $"[NOTICE] {e.Message}");
                }

                if (!string.IsNullOrWhiteSpace(localVersion) && !string.IsNullOrWhiteSpace(remoteVersion))
                {
                    if (metadata.ServerStatus != ServerStatus.Started)
                    {
                        break;
                    }

                    Log(server.ID, $"Checking: Version ({localVersion}) => ({remoteVersion})");

                    if (localVersion != remoteVersion)
                    {
                        UpdateRetry retry = metadata.UpdateRetry;
                        if (!retry.MayTry(remoteVersion, DateTime.UtcNow)) { continue; }

                        if (!await CountDownToRestart(server, p)) { continue; }

                        Answer answer = await Do(server, Job.Restart, Sender.AutoUpdate, operation => RestartForUpdate(server, p, gameServer, remoteVersion, operation));
                        if (answer.Refused != null) { continue; } // Somebody was faster, look again next time

                        break;
                    }
                }
                else if (string.IsNullOrWhiteSpace(localVersion))
                {
                    Log(server.ID, $"[NOTICE] Failed to get local build.");
                }
                else if (string.IsNullOrWhiteSpace(remoteVersion))
                {
                    Log(server.ID, $"[NOTICE] Failed to get remote build.");
                }
            }
        }

        private async Task<bool> RestartForUpdate(ServerTable server, Process p, dynamic gameServer, string remoteVersion, Operation operation)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.Process = null;

            SetState(server, ServerStatus.Stopping);

            await BeginStop(server, p);

            if (!ServerStop.HasExited(p))
            {
                ServerStop.Kill(p);
            }

            SetState(server, ServerStatus.Updating);

            string updateError;
            try
            {
                updateError = await InstallUpdate(server, gameServer, false);
            }
            catch (Exception e)
            {
                // Whatever went wrong, the server has to come back up
                updateError = e.Message;
            }

            if (updateError == null)
            {
                remoteVersion = ServerUpdateVersion.InstalledOrReported(gameServer, remoteVersion);
                Log(server.ID, $"Server: Updated ({remoteVersion})");
                LogUpdateNotice(server.ID, gameServer);

                if (metadata.DiscordAlert && metadata.AutoUpdateAlert)
                {
                    await ServerAlerts.Send(server, Alert.AutoUpdated);
                    metadata.LatestAlert = metadata.ServerStatus;
                }
            }
            else
            {
                Log(server.ID, "Server: Failed to update");
                Log(server.ID, "[ERROR] " + updateError);
                ReportFailedUpdate(server);
                await SendUpdateFailedAlert(server);
            }

            SetState(server, ServerStatus.Starting);

            var gameServerStart = await BeginStartUnattended(server, operation);
            if (gameServerStart == null) { return false; }

            SetState(server, ServerStatus.Started, pid: ServerCache.GetPID(server.ID));
            return true;
        }

        // Before an update restarts a server: warns the players and waits. An empty server doesn't wait.
        // False when the restart is off, because the server or the switch is off by now.
        private async Task<bool> CountDownToRestart(ServerTable server, Process p)
        {
            var metadata = Metadata(server);
            var countdown = new RestartCountdown
            {
                Warns = () => metadata.WarnPlayers,
                Players = () => server.PlayersOnline,
                Running = () => !ServerStop.HasExited(p) && metadata.ServerStatus == ServerStatus.Started,
                AutoUpdate = () => metadata.AutoUpdate,
                Warn = minutes => WarnPlayers(server, minutes),
                PlannedRestart = from => NextRestart(server, from),
                Log = text => Log(server.ID, text)
            };

            // The times stay as they were when the countdown began
            RestartCountdown.Result result;
            metadata.CountingDown = true;
            try { result = await countdown.Run(metadata.WarnMinutes); }
            finally { metadata.CountingDown = false; }
            if (result != RestartCountdown.Result.WithPlannedRestart)
            {
                metadata.UpdateWaiting = false;
            }
            else if (!metadata.UpdateWaiting)
            {
                metadata.UpdateWaiting = true;
                Log(server.ID, $"[NOTICE] An update is waiting. The planned restart at {countdown.PlannedAt.Value.ToString("HH:mm", CultureInfo.InvariantCulture)} installs it, so the players are warned once and see one restart.");
            }

            return result == RestartCountdown.Result.Restart;
        }

        public static bool HasOwnRcon(object gameServer)
        {
            return gameServer?.GetType().GetMethod("SendRcon", new[] { typeof(string) }) != null;
        }

        // Writes the warning into the game's chat. False if WindowsGSM has no way to do that.
        public async Task<bool> WarnPlayers(ServerTable server, int minutes)
        {
            var config = new ServerConfig(server.ID);
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, config, Plugins);
            string template = PlayerWarning.GetTemplate(config.WarnCommand, (object)gameServer);
            if (template.Length == 0)
            {
                Log(server.ID, "[NOTICE] The players could not be warned. No command is set for this game, see \"Warning command\" in Edit config.");
                return false;
            }

            string command = PlayerWarning.Format(template, config.WarnText, minutes);
            var (sent, answer) = await SendToConsoleOrRcon(server, command, (object)gameServer);
            if (sent)
            {
                Log(server.ID, string.IsNullOrWhiteSpace(answer) ? $"Players warned: {command}" : $"Players warned: {command} | Server answered: {answer.Trim()}");
            }
            else if (!string.IsNullOrWhiteSpace(answer))
            {
                Log(server.ID, $"[NOTICE] The players could not be warned. The server answered: {answer.Trim()}");
            }
            else
            {
                Log(server.ID, HasOwnRcon((object)gameServer)
                    ? "[NOTICE] The players could not be warned. WindowsGSM has no console for this server and RCON didn't answer."
                    : "[NOTICE] The players could not be warned. WindowsGSM has no console for this server.");
            }

            return sent;
        }

        // The schedule of each running server, so an update can see a planned restart coming
        private readonly Dictionary<string, CrontabManager> _schedules = new Dictionary<string, CrontabManager>();

        // Null without a planned one
        public DateTime? NextRestart(ServerTable server, DateTime from)
        {
            return Metadata(server).RestartCrontab && _schedules.TryGetValue(server.ID, out CrontabManager schedule) ? schedule.NextRestart(from) : null;
        }

        private async void StartSchedule(ServerTable server)
        {
            CrontabManager crontabManager = null;
            try
            {
                crontabManager = new CrontabManager(this, server, Metadata(server).Process);
                _schedules[server.ID] = crontabManager;
                await crontabManager.MainLoop();
            }
            catch (Exception e)
            {
                Log(server.ID, $"[ERROR] The restart schedule won't run until the server is started again. {e.Message}");
            }
            finally
            {
                if (_schedules.TryGetValue(server.ID, out CrontabManager current) && current == crontabManager) { _schedules.Remove(server.ID); }
            }
        }

        // next: when a schedule of this server does something again
        public void ShowSchedule(string serverId, DateTime? next) => ScheduleChanged?.Invoke(serverId, next);

        // Some games decide their query port themselves, whatever Edit config says
        public string QueryPortInUse(ServerTable server)
        {
            try
            {
                object withSettings = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), Plugins);
                return QueryPorts.InUse(withSettings, server.QueryPort);
            }
            catch (Exception)
            {
                return server.QueryPort;
            }
        }

        private async void StartQuery(ServerTable server)
        {
            ServerMetadata metadata = Metadata(server);
            if (string.IsNullOrWhiteSpace(server.IP)) { return; }

            dynamic gameServer = GameServer.Data.Class.Get(server.Game, pluginList: Plugins);
            if (gameServer == null) { return; }
            if (gameServer.QueryMethod == null) { return; }

            Process p = metadata.Process;
            var hangWatch = new HangWatch();

            // Changes in Edit config only apply after a restart, so keep asking the address this start uses.
            // "bind to all" 0.0.0.0 is asked on 127.0.0.1.
            string ip = server.IP.Contains("0.0.0.0") ? "127.0.0.1" : server.IP;
            string portString = (gameServer.QueryMethod is EOS) ? server.Port : QueryPortInUse(server);

            // Query server every 5 seconds
            while (!ServerStop.HasExited(p))
            {
                if (metadata.ServerStatus == ServerStatus.Stopped)
                {
                    break;
                }

                dynamic query = gameServer.QueryMethod;

                if (!IsValidIPAddress(ip) || !IsValidPort(portString))
                {
                    await Task.Delay(5000);
                    continue;
                }

                bool answered = false;
                try
                {
                    query.SetAddressPort(ip, int.Parse(portString));

                    string players = await query.GetPlayersAndMaxPlayers();
                    answered = players != null;

                    if (players != null && !ServerStop.HasExited(p) && metadata.ServerStatus == ServerStatus.Started)
                    {
                        // Reign of Kings answers with a limit of 0. The limit from Edit config says more then.
                        if (players.EndsWith("/0"))
                        {
                            string slots = new ServerConfig(server.ID).ServerMaxPlayer;
                            if (int.TryParse(slots, out int limit) && limit > 0) { players = players.Substring(0, players.Length - 1) + limit; }
                        }

                        server.Maxplayers = players;

                        PlayersChanged?.Invoke(server);
                    }
                }
                catch
                {
                    // swallowed, as before
                }

                if (CanDetectHang(gameServer) && !ServerStop.HasExited(p) && metadata.ServerStatus == ServerStatus.Started)
                {
                    await HandleQueryResult(server, hangWatch.Report(answered, DateTime.UtcNow));
                }

                try
                {
                    if (query is QueryTemplate templateQuery)
                    {
                        var playerData = await templateQuery.GetPlayersData();
                        if (playerData != null) // Empty when the last player has left
                        {
                            server.PlayerList = playerData;
                        }
                    }
                }
                catch
                {
                    // swallowed, as before
                }

                await Task.Delay(5000);
            }
        }

        // EOS asks an Epic Games service, not the server itself, so it says nothing about a hang
        public static bool CanDetectHang(dynamic gameServer)
        {
            try
            {
                object query = gameServer.QueryMethod;
                return query != null && !(query is EOS);
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        private async Task HandleQueryResult(ServerTable server, HangWatch.Change change)
        {
            ServerMetadata metadata = Metadata(server);

            if (change == HangWatch.Change.RespondingAgain)
            {
                Log(server.ID, "[NOTICE] The server answers queries again.");
                SetState(server, ServerStatus.Started);
                await SendHangAlert(server, Alert.RespondingAgain);
            }

            if (change != HangWatch.Change.NotResponding) { return; }

            SetState(server, ServerStatus.Started, notResponding: true);
            if (!metadata.RestartOnHang)
            {
                Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes, but its process is still running. It may be hanging.");
                await SendHangAlert(server, Alert.NotResponding);
                return;
            }

            // a restart after a hang counts like a crash, so this can't go on forever either
            ReportCrash(metadata);
            if (!metadata.CrashGuard.MayRestart)
            {
                Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes. It has now crashed or hung {metadata.CrashGuard.Crashes} times in a row, so WindowsGSM leaves it running and will not restart it. Check the game's own log, then restart it by hand.");
                await SendHangAlert(server, Alert.NotResponding);
                return;
            }

            Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes. WindowsGSM is restarting it because \"Restart when it hangs\" is on.");
            await SendHangAlert(server, Alert.NotResponding);
            Answer answer = await Restart(server, Sender.Hang);

            // same switch as the message after a crash, so nobody has to wonder whether the server came back
            if (answer.Done && metadata.DiscordAlert && metadata.AutoRestartAlert)
            {
                await ServerAlerts.Send(server, Alert.HungAndRestarted);
            }
        }

        private async Task SendHangAlert(ServerTable server, Alert alert)
        {
            var metadata = Metadata(server);
            if (!metadata.DiscordAlert || !metadata.CrashAlert) { return; }

            await ServerAlerts.Send(server, alert);
        }
    }
}

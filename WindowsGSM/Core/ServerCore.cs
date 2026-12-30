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
    // Everything WindowsGSM does with its servers. It doesn't know the window: that one gives the commands and listens to the events.
    // All of it runs on one thread, the one the constructor gets.
    public partial class ServerCore
    {
        // For the parts that a game or a plugin creates itself, like ServerConsole
        public static ServerCore Current { get; private set; }

        public class ArchivedServer
        {
            public string ID, Name, Game, Since;
        }

        // In the list, by ID
        public List<ServerTable> Servers { get; } = new List<ServerTable>();
        public List<ArchivedServer> Archive { get; } = new List<ArchivedServer>();
        public List<PluginMetadata> Plugins { get; set; } = new List<PluginMetadata>();

        public bool Closing { get; set; } // The servers are being stopped, then WindowsGSM closes
        public bool Closed { get; set; }

        public event Action<string> Logged, BotLogged; // The finished line
        public event Action<ServerTable> StateChanged;
        public event Action<ServerTable> PlayersChanged;
        public event Action ListChanged;
        public event Action<string, DateTime?> ScheduleChanged; // The ID and the next time

        private readonly Action<Action> _onThread;

        // onThread: does something on the thread of the core and waits for it. When that thread is gone it does nothing.
        // session: only the tests make one up
        public ServerCore(Action<Action> onThread, string session = null)
        {
            _onThread = onThread;
            _session = session ?? WindowsSession.GetLogonTime();
            Current = this;

            for (int i = 0; i <= MAX_SERVER; i++)
            {
                _serverMetadata[i] = new ServerMetadata
                {
                    ServerStatus = ServerStatus.Stopped,
                    ServerConsole = new ServerConsole(i)
                };
            }

            ServerConfig.SaveFailed = (serverId, error) => Run(() => Log(serverId, error));
        }

        // From any thread
        public void Run(Action work) => _onThread(work);

        public T Run<T>(Func<T> work)
        {
            T result = default;
            _onThread(() => result = work());
            return result;
        }

        public static ServerMetadata Metadata(string serverId) => _serverMetadata.TryGetValue(int.Parse(serverId), out ServerMetadata metadata) ? metadata : null;
        public static ServerMetadata Metadata(ServerTable server) => Metadata(server.ID);

        // Null if it isn't in the list
        public ServerTable Find(string serverId) => Servers.FirstOrDefault(s => s.ID == serverId);

        public int RunningCount => Servers.Count(s => Metadata(s).ServerStatus == ServerStatus.Started);
        public int PlayerCount => Servers.Sum(s => s.PlayersOnline ?? 0);

        // The only place that says what a server is doing, for the program and for the list
        // crashed: stopped, but not on purpose. notResponding: runs, but hangs.
        public void SetState(ServerTable server, ServerStatus status, bool crashed = false, bool notResponding = false, int? pid = null)
        {
            ServerMetadata metadata = Metadata(server);
            metadata.ServerStatus = status;
            metadata.Crashed = crashed;
            metadata.NotResponding = notResponding;

            server.Status = StatusText(metadata);
            if (pid != null) { server.PID = pid.ToString(); }
            if (status == ServerStatus.Stopped) { server.PID = string.Empty; }

            switch (status)
            {
                case ServerStatus.Started: if (!notResponding) { ServerCache.SaveState(server.ID, ServerCache.State.Running); } break;
                case ServerStatus.Stopped: ServerCache.SaveState(server.ID, crashed ? ServerCache.State.Crashed : ServerCache.State.Stopped); break;
                case ServerStatus.Stopping: ServerCache.SaveState(server.ID, ServerCache.State.Unknown); break; // How it ends is not known yet
            }

            metadata.Run.State = crashed ? "crashed" : status.ToString().ToLowerInvariant();
            metadata.Run.StateAt = DateTime.UtcNow;
            SaveRun(server);

            if (server.Status != "Started" && server.Maxplayers != null && server.Maxplayers.Contains('/'))
            {
                // This is also called right when a server crashes. A locked WindowsGSM.cfg must not get in the way then.
                try { server.Maxplayers = new ServerConfig(server.ID).ServerMaxPlayer; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { server.Maxplayers = server.Maxplayers.Split('/').Last(); }
            }

            StateChanged?.Invoke(server);
        }

        // Every command that changes something goes through here. One at a time for each server, the next one is refused.
        // In between the server never looks stopped, so the window and Discord see one operation from start to end.
        // why and detail are for the history
        private async Task<Answer> Do(ServerTable server, Job job, Sender by, Func<Operation, Task<bool>> work, string why = null, string detail = null)
        {
            ServerMetadata metadata = Metadata(server);
            string what = job.ToString().ToLowerInvariant();
            string whyNot = Operation.WhyNot(job, metadata.ServerStatus, metadata.Operation);
            if (whyNot != null)
            {
                if (by.IsSomebody) { Record(server, what, by, "refused", whyNot, detail); }
                return Answer.No(whyNot);
            }

            Process before = metadata.Process;
            bool wanted = metadata.Run.Wanted;
            var operation = new Operation(job, by);
            metadata.Operation = operation;
            metadata.Run.Operation = what;
            metadata.Ending = false;
            bool done = false;
            try
            {
                done = await work(operation);
            }
            catch (Exception e)
            {
                // Something nobody thought of. The buttons have to work again, and a server that still runs has to look like it.
                Process p = metadata.Process ?? before;
                bool off = ServerStop.HasExited(p), stopping = metadata.StoppingProcess != null;
                metadata.StoppingProcess = null;
                if (!off)
                {
                    if (metadata.Process == null)
                    {
                        metadata.Process = p;
                        SaveProcess(server, p);
                    }
                    if (job == Job.Stop && !stopping) { SetWanted(server, wanted, by, "error"); } // It never got the stop command
                }
                if (metadata.ServerStatus != ServerStatus.Started && metadata.ServerStatus != ServerStatus.Stopped)
                {
                    if (off && !Closing) { SetWanted(server, false, by, "error"); }
                    SetState(server, off ? ServerStatus.Stopped : ServerStatus.Started);
                }
                Report(server, e);
            }
            finally
            {
                metadata.Operation = null;
                metadata.Run.Operation = null;
                metadata.Run.ComesBack = false;
                SaveRun(server);
                Record(server, what, by, done ? "done" : operation.Killed ? "killed" : "failed", why, detail, operation.Running);
            }

            NoticeEarlyExit(server);
            return done ? Answer.Yes : Answer.Failed;
        }

        private void Report(ServerTable server, Exception e) => Log(server.ID, $"[ERROR] {e.Message}{ErrorLog.Save(e)}");

        private static string StatusText(ServerMetadata metadata)
        {
            switch (metadata.ServerStatus)
            {
                case ServerStatus.Started: return metadata.NotResponding ? "Not responding" : "Started";
                case ServerStatus.Stopped: return metadata.Crashed ? "Crashed" : "Stopped";
                case ServerStatus.Backuping: return "Backing up";
                default: return metadata.ServerStatus.ToString();
            }
        }

        public void Log(string serverId, string text)
        {
            string title = int.TryParse(serverId, out int id) ? $"#{id}" : serverId;
            string line = $"[{DateTime.Now.ToString("MM/dd/yyyy-HH:mm:ss")}][{title}] {text}" + Environment.NewLine;
            AppendLog($"L{DateTime.Now.ToString("yyyyMMdd")}.log", line);
            Logged?.Invoke(line);
        }

        public void LogBot(string text)
        {
            string line = $"[{DateTime.Now.ToString("MM/dd/yyyy-HH:mm:ss")}] {text}" + Environment.NewLine;
            List<string> notices = new List<string>();
            try { notices = History.WriteBotLog(ServerPath.GetLogs(), line, DateTime.Now); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            notices.ForEach(notice => Log("System", $"[NOTICE] {notice}"));
            BotLogged?.Invoke(line);
        }

        // The log is only for reading later. A file that is open elsewhere must not end WindowsGSM.
        private static void AppendLog(string name, string text)
        {
            Directory.CreateDirectory(ServerPath.GetLogs());
            try { File.AppendAllText(ServerPath.GetLogs(name), text); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Running tasks keep the row of their server, so reloading the list must not replace it
        private readonly Dictionary<string, ServerTable> _rows = new Dictionary<string, ServerTable>();

        public void LoadServers()
        {
            Servers.Clear();
            Archive.Clear();

            for (int i = 1; i <= MAX_SERVER; i++)
            {
                string id = i.ToString();
                if (!File.Exists(ServerPath.GetServersConfigs(id, "WindowsGSM.cfg"))) { continue; }

                var serverConfig = new ServerConfig(id);
                if (GameServer.Data.Class.Get(serverConfig.ServerGame, pluginList: Plugins) == null)
                {
                    LogMissing(i, $"The plugin for {serverConfig.ServerGame} is missing or failed to load. Check it under Plugins.");
                    continue;
                }

                if (!string.IsNullOrEmpty(serverConfig.Archived))
                {
                    Archive.Add(new ArchivedServer { ID = id, Name = serverConfig.ServerName, Game = serverConfig.ServerGame, Since = serverConfig.Archived });
                    continue;
                }

                try
                {
                    ServerMetadata metadata = Metadata(id);

                    if (!_rows.TryGetValue(id, out ServerTable server) || server.Game != serverConfig.ServerGame)
                    {
                        server = new ServerTable { ID = id, Game = serverConfig.ServerGame };
                        _rows[id] = server;
                    }

                    server.PID = SavedPid(id);
                    server.Status = StatusText(metadata);
                    server.Name = serverConfig.ServerName;
                    server.IP = serverConfig.ServerIP;
                    server.Port = serverConfig.ServerPort;
                    server.QueryPort = serverConfig.ServerQueryPort;
                    server.Defaultmap = serverConfig.ServerMap;
                    if (metadata.ServerStatus != ServerStatus.Started || string.IsNullOrEmpty(server.Maxplayers) || !server.Maxplayers.Contains('/'))
                    {
                        server.Maxplayers = serverConfig.ServerMaxPlayer;
                    }

                    ReadSettings(serverConfig);
                    Servers.Add(server);
                    _missing.Remove(i);
                }
                catch (Exception e)
                {
                    LogMissing(i, $"Its settings couldn't be read. {e.Message}");
                }
            }

            ListChanged?.Invoke();
        }

        // Empty when that process is gone
        private static string SavedPid(string serverId)
        {
            try
            {
                using (Process p = Process.GetProcessById(ServerCache.GetPID(serverId))) { return p.Id.ToString(); }
            }
            catch (Exception) { return string.Empty; }
        }

        private readonly HashSet<int> _missing = new HashSet<int>();

        // Once per server, the list is loaded often
        private void LogMissing(int serverId, string reason)
        {
            if (_missing.Add(serverId)) { Log(serverId.ToString(), $"[ERROR] This server isn't in the list, so WindowsGSM isn't watching it. {reason}"); }
        }

        // Takes over what is in WindowsGSM.cfg
        public static void ReadSettings(ServerConfig serverConfig)
        {
            ServerMetadata metadata = Metadata(serverConfig.ServerID);

            foreach (ServerSwitch setting in ServerSwitch.All) { setting.Value(metadata) = setting.Saved(serverConfig); }

            metadata.WarnMinutes = PlayerWarning.GetMinutes(serverConfig.WarnMinutes);
            metadata.WarnCommand = serverConfig.WarnCommand;
            metadata.DiscordMessage = serverConfig.DiscordMessage;
            metadata.DiscordWebhook = serverConfig.DiscordWebhook;
            metadata.CrontabFormat = serverConfig.CrontabFormat;
            metadata.CPUPriority = serverConfig.CPUPriority;
            metadata.CPUAffinity = serverConfig.CPUAffinity;
        }
    }
}

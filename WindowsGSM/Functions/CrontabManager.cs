using NCrontab;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Text;
using System.Threading.Tasks;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Functions
{
    public enum CrontabType
    {
        None = 0,
        Restart = 1,
        Exec = 2,
        ServerConsoleCommand = 3,
        RconCommand = 4
    }

    public struct CrontabEntry
    {
        public CrontabSchedule Expression;
        public CrontabType Type;
        public string Command;
        public string Payload;

        public CrontabEntry(CrontabSchedule expression, CrontabType type, string command = "", string payload = "")
        {
            Expression = expression;
            Type = type;
            Command = command;
            Payload = payload;
        }
    }
    /** 
     * Manages the crontab sceduling and execution. As this method calls some Window Functions that access the GUI, you can not call this module from any other than the main thread (async is fine though).
     * It will immediatly kill that thread without exception or trace
     * To convert this into a seperatly running thread, one would need to remove all Window.Log(also check the other Window calls, they could include a log) functions and the Window.UpdateCrontabTime
     */
    public class CrontabManager
    {
        private MainWindow Window { get; }
        private ServerTable Server { get; set; }
        private Process Process { get; set; }

        private const string ConfigFolder = "Crontab";
        private List<CrontabEntry> crontabSchedules;
        private bool runLoop = true;
        private string loadedFormat;

        public CrontabManager(MainWindow window, ServerTable server, Process process)
        {
            Window = window;
            Server = server;
            Process = process;

            CreateConfigDirectory();
            LoadCrontabConfig();
        }

        private void CreateConfigDirectory()
        {
            var configFolder = ServerPath.GetServersConfigs(Server.ID, "Crontab");
            if (!Directory.Exists(configFolder))
            {
                var directory = Directory.CreateDirectory(configFolder);
                //set readOnly
                var admin = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid, null);
                var directorySecurity = directory.GetAccessControl();

                var administratorRule = new FileSystemAccessRule(admin, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow);

                directorySecurity.SetAccessRuleProtection(true, false);
                directorySecurity.AddAccessRule(administratorRule);

                directory.SetAccessControl(directorySecurity);
            }
        }

        public void LoadCrontabConfig()
        {
            string configFolder = ServerPath.GetServersConfigs(Server.ID, ConfigFolder);

            crontabSchedules = new List<CrontabEntry>();
            //add gui entry
            loadedFormat = Window.GetServerMetadata(int.Parse(Server.ID)).CrontabFormat;
            crontabSchedules.AddEntry(loadedFormat, CrontabType.Restart);

            var files = Directory.GetFiles(configFolder, "*.csv", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                string[] lines = File.ReadAllLines(file);

                foreach (string line in lines)
                {
                    if (line.Length < 10)
                    {
                        continue;
                    }
                    if (line[0] == '/' && line[1] == '/')
                    {
                        continue;
                    }
                    var tokens = line.Split(';');
                    if (tokens.Length == 2 && tokens[1].ToLower().Trim() == "restart")
                    {
                        crontabSchedules.AddEntry(tokens[0], CrontabType.Restart);
                        continue;
                    }

                    if (tokens.Length >= 3)
                    {
                        if (!Enum.TryParse(tokens[1].Trim(), true, out CrontabType type)) continue;
                        string payload = string.Empty;
                        switch (type)
                        {
                            case CrontabType.None:
                                continue;
                            case CrontabType.Restart:
                                crontabSchedules.AddEntry(tokens[0], CrontabType.Restart);
                                continue;
                            case CrontabType.ServerConsoleCommand:
                                //we want to gather everything after the xth ;, as the commands could include some themself
                                payload = line.Substring(line.GetNthIndex(';', 2) + 1);
                                crontabSchedules.AddEntry(tokens[0], type, payload);
                                continue;
                            case CrontabType.RconCommand:
                                //we want to gather everything after the xth ;, as the commands could include some themself
                                payload = line.Substring(line.GetNthIndex(';', 2) + 1);
                                crontabSchedules.AddEntry(tokens[0], type, payload);
                                continue;
                            case CrontabType.Exec:
                                string execPayload = string.Empty;
                                if (tokens.Length >= 4)
                                {
                                    //we want to gather everything after the xth ;, as the commands could include some themself
                                    execPayload = line.Substring(line.GetNthIndex(';', 3) + 1);
                                }
                                crontabSchedules.AddEntry(tokens[0], type, tokens[2], execPayload);
                                Console.WriteLine($" add exec entry with command {tokens[2]} and arguments {execPayload}");
                                continue;
                        }
                        continue;
                    }
                }
            }
            Console.WriteLine($"added a total of {crontabSchedules.Count} scedules for Server {Server.ID}");
        }

        public async Task MainLoop()
        {
            int serverId = int.Parse(Server.ID);
            runLoop = true;
            DateTime lastLook = DateTime.Now;
            while (!ServerStop.HasExited(Process) && runLoop)
            {
                //If not enable return
                if (!Window.GetServerMetadata(serverId).RestartCrontab || crontabSchedules == null)
                {
                    lastLook = DateTime.Now;
                    await Task.Delay(1000);
                    continue;
                }

                //The schedule was changed while the server is running
                if (Window.GetServerMetadata(serverId).CrontabFormat != loadedFormat)
                {
                    ReloadCrontabConfig();
                }

                //Try get next DataTime restart
                //CrontabSchedule guiCrontab = CrontabSchedule.TryParse(Window.GetServerMetadata(serverId).CrontabFormat);
                //DateTime? crontabTime = guiCrontab?.GetNextOccurrence(DateTime.Now);
                List<(int index, DateTime? nextOccurrence)> nextOccurrences = new List<(int index, DateTime? nextOccurrence)>();
                for (int i = 0; i < crontabSchedules.Count; i++)
                {
                    nextOccurrences.Add((i, crontabSchedules[i].Expression?.GetNextOccurrence(DateTime.Now)));
                }

                DateTime now = DateTime.Now;
                DateTime? restart = NextRestart(now);
                int? warning = restart == null ? null : PlayerWarning.Due(lastLook, now, restart.Value, Window.GetServerMetadata(serverId).WarnMinutes);
                lastLook = now;
                if (warning.HasValue && Window.GetServerMetadata(serverId).WarnPlayers && Window.GetServerMetadata(serverId).ServerStatus == ServerStatus.Started)
                {
                    WarnInBackground(warning.Value);
                }

                //Delay 1 second for later compare
                await Task.Delay(1000);
                //execxute in a async task that runs simply in the background, as we don't want to miss any other scedules. could cause thread buildup, if something stupid is executed.

                foreach (var next in nextOccurrences)
                {
                    //Return if crontab expression is invalid 
                    if (next.nextOccurrence == null) continue;

                    //If now >= crontab time
                    if (DateTime.Compare(DateTime.Now, next.nextOccurrence ?? DateTime.Now) >= 0)
                    {
                        try
                        {
                            await ExecuteSchedulesAsync(next);
                        }
                        catch (Exception e)
                        {
                            Window.Log(Server.ID, $"[ERROR] Scheduled task failed: {e.Message}");
                        }
                    }
                }
            }
        }

        /// <summary>The next planned restart after the given time, null when the schedule has none.</summary>
        public DateTime? NextRestart(DateTime now)
        {
            DateTime? next = null;
            foreach (CrontabEntry entry in crontabSchedules)
            {
                if (entry.Type != CrontabType.Restart) { continue; }

                DateTime? time = entry.Expression?.GetNextOccurrence(now);
                if (next == null || time < next) { next = time; }
            }

            return next;
        }

        // Not awaited, so a server that doesn't take the command can't hold up the restart
        private async void WarnInBackground(int minutes)
        {
            try
            {
                await Window.WarnPlayers(Server, minutes);
            }
            catch (Exception e)
            {
                Window.Log(Server.ID, $"[ERROR] {e.Message}");
            }
        }

        private void ReloadCrontabConfig()
        {
            try
            {
                LoadCrontabConfig();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Window.Log(Server.ID, $"[ERROR] {e.Message}");
            }
        }

        private async Task ExecuteSchedulesAsync((int index, DateTime? nextOccurrence) next)
        {
            //Update the next crontab
            if (ServerStop.HasExited(Process))
            {
                return;
            }

            //add switch for type
            CrontabEntry entry = crontabSchedules[next.index];
#if DEBUG
            Console.WriteLine($"Schedule: {entry.Expression}, {entry.Command}, {entry.Payload}");
#endif 
            switch (entry.Type)
            {
                case CrontabType.None:
                    return;
                case CrontabType.Restart:
                    runLoop = false; //the restarted server gets its own crontab instance
                    await RestartServer();
                    Window.UpdateCrontabTime(Server.ID, entry.Expression?.GetNextOccurrence(DateTime.Now));
                    return;
                case CrontabType.Exec:
                    Window.Log(Server.ID, $"Scheduled program: {entry.Command} {entry.Payload}".TrimEnd());
                    RunInBackground(entry);
                    return;
                case CrontabType.ServerConsoleCommand:
                    Window.Log(Server.ID, $"Scheduled command: {entry.Command}");
                    ExecuteServerConsoleCommand(entry.Command);
                    return;
                case CrontabType.RconCommand:
                    Window.Log(Server.ID, $"Scheduled RCON command: {entry.Command}");
                    if (!int.TryParse(ServerConfig.GetSetting(Server.ID, ServerConfig.SettingName.RconPort), out int rconPort) || rconPort <= 0)
                    {
                        Window.Log(Server.ID, "[ERROR] The scheduled RCON command was not sent, because this server has no RCON port set. Enter the RCON settings in its WindowsGSM.cfg (Browse > Server configs).");
                        return;
                    }

                    var response = await RconClient.SendCommandAsync(
                        ServerConfig.GetSetting(Server.ID, ServerConfig.SettingName.RconIp),
                        rconPort,
                        ServerConfig.GetSetting(Server.ID, ServerConfig.SettingName.RconPassword),
                        entry.Command);
                    Window.Log(Server.ID, $"RCON answer: {response}");
                    return;
            }
        }

        // Not awaited, so a program that runs for long doesn't hold up the next schedule
        private async void RunInBackground(CrontabEntry entry)
        {
            try
            {
                await ExecuteWindowsCommand(entry.Command, entry.Payload);
            }
            catch (Exception e)
            {
                Window.Log(Server.ID, $"[ERROR] {entry.Command}: {e.Message}");
            }
        }

        /**
         * Runs the given Program in the background, piping the output to a file in the log-folder
         * The User/Programm is responsible to not run continous, the task will not stop by itself besides the server is restarting
         */
        private Task ExecuteWindowsCommand(string command, string arguments = "")
        {
            return Task.Run(() =>
            {
                Process p = new Process
                {
                    StartInfo =
                    {
                        FileName = command,
                        Arguments = arguments,
                        WindowStyle = ProcessWindowStyle.Minimized,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        StandardOutputEncoding = Encoding.UTF8,
                    },
                    EnableRaisingEvents = true
                };

                StringBuilder sb = new StringBuilder();
                p.Start();
                while (!p.StandardOutput.EndOfStream)
                {
                    sb.AppendLine(p.StandardOutput.ReadLine());
                    // do something with line
                }
                var file = ServerPath.GetLogs($"Server_{Server.ID}_{Path.GetFileName(command.Trim(' ', '"'))}_execLog.log");
                File.AppendAllText(file, sb.ToString());
#if DEBUG
                Console.WriteLine($"Executed Exec, consoleData: {sb.ToString()}");
#endif
            });
        }

        /**
         * Sends the given command to the ServerConsole of the current server
         */
        private void ExecuteServerConsoleCommand(string command)
        {
            IntPtr window = Window.GetServerMetadata(Server.ID).MainWindow;
            Functions.ServerConsole.SendToProcess(Process, command, window != IntPtr.Zero ? window : ServerStop.FindWindow(Process));
        }

        private async Task RestartServer()
        {
            int serverId = int.Parse(Server.ID);

            //Restart the server
            if (Window.GetServerMetadata(Server.ID).ServerStatus == ServerStatus.Started)
            {
                //Begin Restart
                _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Restarting;
                Window.Log(Server.ID, "Action: Restart");
                Window.SetServerStatus(Server, "Restarting");

                await Window.Server_BeginStop(Server, Process);

                // An update that waited for this restart is installed with it
                bool waiting = Window.GetServerMetadata(Server.ID).UpdateWaiting;
                Window.GetServerMetadata(Server.ID).UpdateWaiting = false;
                if (waiting || Window.GetServerMetadata(Server.ID).UpdateOnStart)
                {
                    //GameServer_Update only runs on a stopped server
                    _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Stopped;
                    await Window.GameServer_Update(Server, waiting ? " | Auto update" : " | Update on start");
                    _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Restarting;
                    Window.SetServerStatus(Server, "Restarting");
                }

                var gameServer = await Window.Server_BeginStart(Server);
                if (gameServer == null) { return; }

                _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Started;
                Window.Log(Server.ID, "Server: Restarted | Scheduled restart");
                if (!string.IsNullOrWhiteSpace(gameServer.Notice))
                {
                    Window.Log(Server.ID, "[Notice] " + gameServer.Notice);
                }
                Window.SetServerStatus(Server, "Started", ServerCache.GetPID(Server.ID).ToString());
                Window.NoticeEarlyExit(Server);

                if (Window.GetServerMetadata(serverId).DiscordAlert && Window.GetServerMetadata(serverId).RestartCrontabAlert)
                {
                    var webhook = new DiscordWebhook(Window.GetServerMetadata(serverId).DiscordWebhook, Window.GetServerMetadata(serverId).DiscordMessage, Window.GetServerMetadata(serverId).SkipUserSetup);
                    await webhook.Send(Server.ID, Server.Game, "Restarted | Scheduled restart", Server.Name, Server.IP, Server.Port);
                    Window.GetServerMetadata(serverId).LatestAlert = ServerStatus.Restarted;
                }
            }
        }
    }

    public static class CrontabExtensions
    {
        public static int GetNthIndex(this string s, char t, int n)
        {
            int count = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == t)
                {
                    count++;
                    if (count == n)
                    {
                        return i;
                    }
                }
            }
            return -1;
        }
        public static bool AddEntry(this List<CrontabEntry> entries, string expression, CrontabType type, string command = "", string payload = "")
        {
            var scedule = CrontabSchedule.TryParse(expression);

            if (scedule != null)
            {
                entries.Add(new CrontabEntry(scedule, type, command, payload));
                return true;
            }
            return false;
        }
    }
}

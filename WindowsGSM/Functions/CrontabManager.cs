using NCrontab;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    // Crontab scheduling. Main thread only (async is fine): it calls Window functions that touch the GUI,
    // from any other thread that thread just dies, no exception, no trace.
    // As a thread of its own, all Window.Log calls and Window.UpdateCrontabTime would have to go
    // (check the other Window calls too, they can log).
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
                string[] lines;
                try
                {
                    // Excel keeps a file it has open
                    using (var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                    {
                        lines = reader.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Window.Log(Server.ID, $"[ERROR] The schedule {Path.GetFileName(file)} couldn't be read. {e.Message}");
                    continue;
                }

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
                                // everything after that ; because commands can contain ; themselves
                                payload = line.Substring(line.GetNthIndex(';', 2) + 1);
                                crontabSchedules.AddEntry(tokens[0], type, payload);
                                continue;
                            case CrontabType.RconCommand:
                                payload = line.Substring(line.GetNthIndex(';', 2) + 1);
                                crontabSchedules.AddEntry(tokens[0], type, payload);
                                continue;
                            case CrontabType.Exec:
                                string execPayload = string.Empty;
                                if (tokens.Length >= 4)
                                {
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

                await Task.Delay(1000);
                // each in a background task so no other schedule is missed. Threads can pile up if something stupid runs.

                foreach (var next in nextOccurrences)
                {
                    // invalid crontab expression
                    if (next.nextOccurrence == null) continue;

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

        // next planned restart after this time, null if the schedule has none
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

        // not awaited, so a server that doesn't take the command can't hold up the restart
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
                    Window.Log(Server.ID, $"Scheduled program: {entry.Command}"); // Without its arguments, they can hold a password
                    RunInBackground(entry);
                    return;
                case CrontabType.ServerConsoleCommand:
                    Window.Log(Server.ID, $"Scheduled command: {WithoutPassword(entry.Command)}");
                    if (MainWindow.OutOfReach(Window.GetServerMetadata(Server.ID)))
                    {
                        Window.Log(Server.ID, "[ERROR] The scheduled command wasn't sent. This server was already running when WindowsGSM started. Restart the server and commands work again.");
                        return;
                    }
                    ExecuteServerConsoleCommand(entry.Command);
                    return;
                case CrontabType.RconCommand:
                    Window.Log(Server.ID, $"Scheduled RCON command: {WithoutPassword(entry.Command)}");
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

        // not awaited, so a long running program doesn't hold up the next schedule
        // rcon_password secret, --token=secret
        private static string WithoutPassword(string command)
        {
            return System.Text.RegularExpressions.Regex.Replace(command ?? string.Empty, @"(?i)((?:password|passwd|token|secret)\w*[""']?[\s=:]+)\S+", "$1***");
        }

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

        // Runs the program in the background, output goes to a file in the log folder.
        // It has to end by itself. Only a server restart stops it.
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
                }
                var file = ServerPath.GetLogs($"Server_{Server.ID}_{Path.GetFileName(command.Trim(' ', '"'))}_execLog.log");
                File.AppendAllText(file, sb.ToString());
#if DEBUG
                Console.WriteLine($"Executed Exec, consoleData: {sb.ToString()}");
#endif
            });
        }

        private void ExecuteServerConsoleCommand(string command)
        {
            IntPtr window = Window.GetServerMetadata(Server.ID).MainWindow;
            Functions.ServerConsole.SendToProcess(Process, command, window != IntPtr.Zero ? window : ServerStop.FindWindow(Process));
        }

        private async Task RestartServer()
        {
            int serverId = int.Parse(Server.ID);

            if (Window.GetServerMetadata(Server.ID).ServerStatus == ServerStatus.Started)
            {
                _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Restarting;
                Window.Log(Server.ID, "Action: Restart");
                Window.SetServerStatus(Server, "Restarting");

                await Window.Server_BeginStop(Server, Process);

                // an update that waited for this restart goes in with it
                bool waiting = Window.GetServerMetadata(Server.ID).UpdateWaiting;
                Window.GetServerMetadata(Server.ID).UpdateWaiting = false;
                if (waiting || Window.GetServerMetadata(Server.ID).UpdateOnStart)
                {
                    //GameServer_Update only runs on a stopped server
                    _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Stopped;
                    bool updated = await Window.GameServer_Update(Server, waiting ? " | Auto update" : " | Update on start");
                    if (waiting && !updated) { Window.ReportFailedUpdate(Server); }
                    _serverMetadata[int.Parse(Server.ID)].ServerStatus = ServerStatus.Restarting;
                    Window.SetServerStatus(Server, "Restarting");
                }

                var gameServer = await Window.Server_BeginStartUnattended(Server);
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

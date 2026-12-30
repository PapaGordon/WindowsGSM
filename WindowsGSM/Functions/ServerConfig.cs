using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace WindowsGSM.Functions
{
    public class ServerConfig
    {
        public static class SettingName
        {
            public const string ServerGame = "servergame";
            public const string ServerName = "servername";
            public const string ServerIP = "serverip";
            public const string ServerPort = "serverport";
            public const string ServerQueryPort = "serverqueryport";
            public const string ServerMap = "servermap";
            public const string ServerMaxPlayer = "servermaxplayer";
            public const string ServerGSLT = "servergslt";
            public const string ServerParam = "serverparam";
            public const string AutoRestart = "autorestart";
            public const string AutoStart = "autostart";
            public const string AutoUpdate = "autoupdate";
            public const string UpdateOnStart = "updateonstart";
            public const string BackupOnStart = "backuponstart";
            public const string RestartOnHang = "restartonhang";
            public const string WarnPlayers = "warnplayers";
            public const string WarnCommand = "warncommand";
            public const string WarnMinutes = "warnminutes";
            public const string WarnText = "warntext";
            public const string AutoFirewall = "autofirewall";
            public const string DiscordAlert = "discordalert";
            public const string DiscordMessage = "discordmessage";
            public const string DiscordWebhook = "discordwebhook";
            public const string RestartCrontab = "restartcrontab";
            public const string CrontabFormat = "crontabformat";
            public const string EmbedConsole = "embedconsole";
            public const string ShowConsole = "showconsole";
            public const string AutoStartAlert = "autostartalert";
            public const string AutoRestartAlert = "autorestartalert";
            public const string AutoUpdateAlert = "autoupdatealert";
            public const string AutoIpUpdateAlert = "autoipupdatealert";
            public const string SkipUserSetup = "skipusersetup";
            public const string RconIp = "rconip";
            public const string RconPort = "rconport";
            public const string RconPassword = "rconpassword";

            public const string RestartCrontabAlert = "restartcrontabalert";
            public const string CrashAlert = "crashalert";
            public const string SendJoinCodeAlert = "sendjoincodealert";
            public const string CPUPriority = "cpupriority";
            public const string CPUAffinity = "cpuaffinity";
            public const string AutoScroll = "autoscroll";
            public const string ConsoleDebug = "consoledebug";
            public const string Archived = "archived";
            public const string StopTimeout = "stoptimeout";
        }

        public string ServerID;
        public string ServerGame;
        public string ServerName;
        public string ServerIP;
        public string ServerPort;
        public string ServerQueryPort;
        public string ServerMap;
        public string ServerMaxPlayer;
        public string ServerGSLT;
        public string ServerParam;
        public bool AutoRestart;
        public bool AutoStart;
        public bool AutoUpdate;
        public bool UpdateOnStart;
        public bool BackupOnStart;
        public bool RestartOnHang;
        public bool WarnPlayers;
        public string WarnCommand; // Empty = default of the game
        public string WarnMinutes; // Like "15, 5, 1". Empty = default
        public string WarnText; // What the players read, {minutes} is the number. Empty = default
        public bool AutoFirewall = true;
        public bool DiscordAlert;
        public string DiscordMessage;
        public string DiscordWebhook;
        public bool RestartCrontab;
        public string CrontabFormat;
        public bool EmbedConsole;
        public bool ShowConsole;
        public bool AutoStartAlert;
        public bool AutoRestartAlert;
        public bool AutoUpdateAlert;
        public bool RestartCrontabAlert;
        public bool CrashAlert;
        public bool AutoIpUpdate;
        public bool SkipUserSetup;
        public bool SendJoinCodeAlert;
        public string CPUPriority;
        public string CPUAffinity;
        public bool AutoScroll;
        public bool ConsoleDebug;
        public string Archived; // the day it went into the archive, empty = in the server list
        public string StopTimeout; // Seconds, empty = default of the game
        public string RconPort;
        public string RconIp;
        public string RconPassword;

        public ServerConfig(string serverid)
        {
            if (string.IsNullOrEmpty(serverid))
            {
                int free = ServerIds.FindFree(MainWindow.WGSM_PATH, MainWindow.MAX_SERVER);
                if (free != 0) { ServerID = free.ToString(); }

                return;
            }

            ServerID = serverid;

            string configpath = ServerPath.GetServersConfigs(serverid, "WindowsGSM.cfg");
            if (File.Exists(configpath))
            {
                foreach (string line in ReadConfig(configpath))
                {
                    string[] keyvalue = SplitLine(line);
                    if (keyvalue.Length == 2)
                    {
                        keyvalue[0] = keyvalue[0].ToLowerInvariant();
                        keyvalue[1] = Unquote(keyvalue[1]);

                        switch (keyvalue[0])
                        {
                            case SettingName.ServerGame: ServerGame = keyvalue[1]; break;
                            case SettingName.ServerName: ServerName = keyvalue[1]; break;
                            case SettingName.ServerIP: ServerIP = keyvalue[1]; break;
                            case SettingName.ServerPort: ServerPort = keyvalue[1]; break;
                            case SettingName.ServerQueryPort: ServerQueryPort = keyvalue[1]; break;
                            case SettingName.ServerMap: ServerMap = keyvalue[1]; break;
                            case SettingName.ServerMaxPlayer: ServerMaxPlayer = keyvalue[1]; break;
                            case SettingName.ServerGSLT: ServerGSLT = keyvalue[1]; break;
                            case SettingName.ServerParam: ServerParam = keyvalue[1]; break;
                            case SettingName.AutoRestart: AutoRestart = keyvalue[1] == "1"; break;
                            case SettingName.AutoStart: AutoStart = keyvalue[1] == "1"; break;
                            case SettingName.AutoUpdate: AutoUpdate = keyvalue[1] == "1"; break;
                            case SettingName.UpdateOnStart: UpdateOnStart = keyvalue[1] == "1"; break;
                            case SettingName.BackupOnStart: BackupOnStart = keyvalue[1] == "1"; break;
                            case SettingName.RestartOnHang: RestartOnHang = keyvalue[1] == "1"; break;
                            case SettingName.WarnPlayers: WarnPlayers = keyvalue[1] == "1"; break;
                            case SettingName.WarnCommand: WarnCommand = keyvalue[1]; break;
                            case SettingName.WarnMinutes: WarnMinutes = keyvalue[1]; break;
                            case SettingName.WarnText: WarnText = keyvalue[1]; break;
                            case SettingName.AutoFirewall: AutoFirewall = keyvalue[1] == "1"; break;
                            case SettingName.DiscordAlert: DiscordAlert = keyvalue[1] == "1"; break;
                            case SettingName.DiscordMessage: DiscordMessage = keyvalue[1]; break;
                            case SettingName.DiscordWebhook: DiscordWebhook = keyvalue[1]; break;
                            case SettingName.RestartCrontab: RestartCrontab = keyvalue[1] == "1"; break;
                            case SettingName.CrontabFormat: CrontabFormat = keyvalue[1]; break;
                            case SettingName.EmbedConsole: EmbedConsole = keyvalue[1] == "1"; break;
                            case SettingName.ShowConsole: ShowConsole = keyvalue[1] == "1"; break;
                            case SettingName.AutoStartAlert: AutoStartAlert = keyvalue[1] == "1"; break;
                            case SettingName.AutoRestartAlert: AutoRestartAlert = keyvalue[1] == "1"; break;
                            case SettingName.AutoUpdateAlert: AutoUpdateAlert = keyvalue[1] == "1"; break;
                            case SettingName.RestartCrontabAlert: RestartCrontabAlert = keyvalue[1] == "1"; break;
                            case SettingName.CrashAlert: CrashAlert = keyvalue[1] == "1"; break;
                            case SettingName.AutoIpUpdateAlert: AutoIpUpdate = keyvalue[1] == "1"; break;
                            case SettingName.SkipUserSetup: SkipUserSetup = keyvalue[1] == "1"; break;
                            case SettingName.SendJoinCodeAlert: SendJoinCodeAlert = keyvalue[1] == "1"; break;
                            case SettingName.CPUPriority: CPUPriority = keyvalue[1]; break;
                            case SettingName.CPUAffinity: CPUAffinity = keyvalue[1]; break;
                            case SettingName.AutoScroll: AutoScroll = keyvalue[1] == "1"; break;
                            case SettingName.ConsoleDebug: ConsoleDebug = keyvalue[1] == "1"; break;
                            case SettingName.Archived: Archived = keyvalue[1]; break;
                            case SettingName.StopTimeout: StopTimeout = keyvalue[1]; break;
                            case SettingName.RconIp: RconIp = keyvalue[1]; break;
                            case SettingName.RconPort: RconPort = keyvalue[1]; break;
                            case SettingName.RconPassword: RconPassword = keyvalue[1]; break;
                        }
                    }
                }
            }
        }

        public void SetData(string serverGame, string serverName, dynamic gameServer)
        {
            ServerGame = serverGame;
            ServerName = serverName;
            ServerIP = GetIPAddress();
            ServerPort = GetAvailablePort(gameServer.Port, gameServer.PortIncrements, gameServer.QueryPort);
            ServerQueryPort = (int.Parse(ServerPort) - int.Parse(gameServer.Port) + int.Parse(gameServer.QueryPort)).ToString(); // Magic
            ServerMap = gameServer.Defaultmap;
            ServerMaxPlayer = gameServer.Maxplayers;
            ServerGSLT = string.Empty;
            ServerParam = gameServer.Additional;
            SetDefaultSwitches();
        }

        // every 8 hours: 00:00, 08:00, 16:00
        public const string DefaultCrontabFormat = "0 */8 * * *";

        // what a new server starts with
        public void SetDefaultSwitches()
        {
            EmbedConsole = false;
            ShowConsole = false;

            AutoRestart = false;
            AutoStart = false;
            AutoUpdate = false;
            UpdateOnStart = false;
            BackupOnStart = false;
            RestartOnHang = false;
            WarnPlayers = false;
            AutoFirewall = true;
            DiscordAlert = false;
            DiscordMessage = string.Empty;
            DiscordWebhook = string.Empty;
            RestartCrontab = false;
            CrontabFormat = DefaultCrontabFormat;
            AutoStartAlert = true;
            AutoRestartAlert = true;
            AutoUpdateAlert = true;
            RestartCrontabAlert = true;
            CrashAlert = true;
            AutoIpUpdate = true;
            SkipUserSetup = false;
            SendJoinCodeAlert = true;
            CPUPriority = "2";
            CPUAffinity = string.Concat(System.Linq.Enumerable.Repeat("1", Environment.ProcessorCount));
            AutoScroll = true;
            ConsoleDebug = false;
            RconIp = GetIPAddress();
            RconPort = "0";
            RconPassword = "";
        }

        public bool CreateWindowsGSMConfig()
        {
            CreateServerDirectory();

            string configpath = ServerPath.GetServersConfigs(ServerID, "WindowsGSM.cfg");
            if (!File.Exists(configpath))
            {
                File.Create(configpath).Dispose();

                using (TextWriter textwriter = new StreamWriter(configpath))
                {
                    textwriter.WriteLine($"{SettingName.ServerGame}=\"{ServerGame}\"");
                    textwriter.WriteLine($"{SettingName.ServerName}=\"{ServerName}\"");
                    textwriter.WriteLine($"{SettingName.ServerIP}=\"{ServerIP}\"");
                    textwriter.WriteLine($"{SettingName.ServerPort}=\"{ServerPort}\"");
                    textwriter.WriteLine($"{SettingName.ServerQueryPort}=\"{ServerQueryPort}\"");
                    textwriter.WriteLine($"{SettingName.ServerMap}=\"{ServerMap}\"");
                    textwriter.WriteLine($"{SettingName.ServerMaxPlayer}=\"{ServerMaxPlayer}\"");
                    textwriter.WriteLine($"{SettingName.ServerGSLT}=\"{ServerGSLT}\"");
                    textwriter.WriteLine($"{SettingName.ServerParam}=\"{ServerParam}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.CPUPriority}=\"{CPUPriority}\"");
                    textwriter.WriteLine($"{SettingName.CPUAffinity}=\"{CPUAffinity}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.AutoRestart}=\"0\"");
                    textwriter.WriteLine($"{SettingName.AutoStart}=\"0\"");
                    textwriter.WriteLine($"{SettingName.AutoUpdate}=\"0\"");
                    textwriter.WriteLine($"{SettingName.StopTimeout}=\"{StopTimeout}\"");
                    textwriter.WriteLine($"{SettingName.UpdateOnStart}=\"0\"");
                    textwriter.WriteLine($"{SettingName.BackupOnStart}=\"0\"");
                    textwriter.WriteLine($"{SettingName.RestartOnHang}=\"0\"");
                    textwriter.WriteLine($"{SettingName.WarnPlayers}=\"0\"");
                    textwriter.WriteLine($"{SettingName.WarnCommand}=\"\"");
                    textwriter.WriteLine($"{SettingName.WarnMinutes}=\"\"");
                    textwriter.WriteLine($"{SettingName.WarnText}=\"\"");
                    textwriter.WriteLine($"{SettingName.AutoFirewall}=\"{(AutoFirewall ? "1" : "0")}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.DiscordAlert}=\"0\"");
                    textwriter.WriteLine($"{SettingName.DiscordMessage}=\"{DiscordMessage}\"");
                    textwriter.WriteLine($"{SettingName.DiscordWebhook}=\"{DiscordWebhook}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.RestartCrontab}=\"0\"");
                    textwriter.WriteLine($"{SettingName.CrontabFormat}=\"{CrontabFormat}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.EmbedConsole}=\"{(EmbedConsole ? "1" : "0")}\"");
                    textwriter.WriteLine($"{SettingName.ShowConsole}=\"{(ShowConsole ? "1" : "0")}\"");
                    textwriter.WriteLine($"{SettingName.AutoScroll}=\"{(AutoScroll ? "1" : "0")}\"");
                    textwriter.WriteLine($"{SettingName.ConsoleDebug}=\"{(ConsoleDebug ? "1" : "0")}\"");
                    textwriter.WriteLine(string.Empty);
                    textwriter.WriteLine($"{SettingName.AutoStartAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.AutoRestartAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.AutoUpdateAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.RestartCrontabAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.CrashAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.AutoIpUpdateAlert}=\"0\"");
                    textwriter.WriteLine($"{SettingName.SkipUserSetup}=\"0\"");
                    textwriter.WriteLine($"{SettingName.SendJoinCodeAlert}=\"1\"");
                    textwriter.WriteLine($"{SettingName.RconIp}=\"{ServerIP}\"");
                    textwriter.WriteLine($"{SettingName.RconPort}=\"0\"");
                    textwriter.WriteLine($"{SettingName.RconPassword}=\"\"");
                }

                return true;
            }

            return false;
        }

        public void CreateServerDirectory()
        {
            Directory.CreateDirectory(ServerPath.GetServers(ServerID));
            Directory.CreateDirectory(ServerPath.GetServersConfigs(ServerID));
            Directory.CreateDirectory(ServerPath.GetServersServerFiles(ServerID));
            PrivateFiles.ProtectServer(ServerPath.GetServers(ServerID)); // If this fails, the next start says so
        }

        public bool DeleteServerDirectory()
        {
            string serverid_dir = ServerPath.GetServers(ServerID);
            if (Directory.Exists(serverid_dir) && ServerID != null && ServerID != string.Empty)
            {
                try
                {
                    Directory.Delete(serverid_dir, true);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        public string GetIPAddress()
        {
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530);
                    IPEndPoint endPoint = socket.LocalEndPoint as IPEndPoint;
                    return endPoint.Address.ToString();
                }
            }
            catch (SocketException)
            {
                return "0.0.0.0"; // No network right now: listen on every address
            }
        }

        /// <summary>Kept for plugins that ask with two values. The query port counts as the game port then.</summary>
        public string GetAvailablePort(string defaultport, int increment)
        {
            return GetAvailablePort(defaultport, increment, defaultport);
        }

        public string GetAvailablePort(string defaultport, int increment, string defaultQueryPort)
        {
            var used = new System.Collections.Generic.HashSet<int> { 27020 }; // SourceTV
            foreach (ServerTable row in ((MainWindow)System.Windows.Application.Current.MainWindow).ServerGrid.Items)
            {
                if (int.TryParse(row.Port, out int port)) { used.Add(port); }
                if (int.TryParse(row.QueryPort, out int queryPort)) { used.Add(queryPort); }
            }

            return FindPort(int.Parse(defaultport), int.Parse(defaultQueryPort), increment, used).ToString();
        }

        // first port no other server uses, for the game or its query port
        internal static int FindPort(int port, int queryPort, int increment, System.Collections.Generic.ICollection<int> used)
        {
            int distance = queryPort - port, start = port;
            while (used.Contains(port) || used.Contains(port + distance))
            {
                port += Math.Max(1, increment);
                if (Math.Max(port, port + distance) > 65535) { return start; }
            }

            return port;
        }

        public string GetRCONPassword()
        {
            string allowedChars = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNOPQRSTUVWXYZ0123456789!@$?_-";
            char[] chars = new char[12];

            for (int i = 0; i < 12; i++)
            {
                chars[i] = allowedChars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(allowedChars.Length)];
            }
            RconPassword = new string(chars);
            SetSetting(ServerID, SettingName.RconPassword, RconPassword);
            return RconPassword;
        }

        // The file can be edited by hand: name indented, spaces around the =, capitals
        private static string[] SplitLine(string line)
        {
            if (line.TrimStart().StartsWith("//")) { return new string[0]; }

            string[] keyvalue = line.Split(new[] { '=' }, 2);
            if (keyvalue.Length == 2) { keyvalue[0] = keyvalue[0].Trim(); }
            return keyvalue;
        }

        // edited by hand, so the quotes can be missing
        private static string Unquote(string value)
        {
            value = value.Trim();
            return value.Length >= 2 && value.StartsWith("\"") && value.EndsWith("\"") ? value.Substring(1, value.Length - 2) : value.Trim('"');
        }

        public static string GetSetting(string serverId, string settingName)
        {
            string configFile = ServerPath.GetServersConfigs(serverId, "WindowsGSM.cfg");

            if (File.Exists(configFile))
            {
                string[] lines = ReadConfig(configFile);

                foreach (string line in lines)
                {
                    string[] keyvalue = SplitLine(line);
                    if (keyvalue.Length == 2)
                    {
                        if (string.Equals(settingName, keyvalue[0], StringComparison.OrdinalIgnoreCase))
                        {
                            return Unquote(keyvalue[1]);
                        }
                    }
                }
            }

            return string.Empty;
        }

        // An editor or a backup program can hold the file for a moment
        private const int LockedAttempts = 10;
        private const int LockedWaitMs = 100;

        private static T WhileLocked<T>(Func<T> action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return action(); }
                catch (Exception e) when (attempt < LockedAttempts && (e is IOException || e is UnauthorizedAccessException) && !(e is FileNotFoundException))
                {
                    System.Threading.Thread.Sleep(LockedWaitMs);
                }
            }
        }

        private static string[] ReadConfig(string configFile)
        {
            return WhileLocked(() =>
            {
                using (var reader = new StreamReader(new FileStream(configFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                {
                    var lines = new List<string>();
                    while (reader.ReadLine() is string line) { lines.Add(line); }
                    return lines.ToArray();
                }
            });
        }

        // called with the server ID when a setting couldn't be saved
        public static Action<string, string> SaveFailed;

        // false if another program doesn't let go of the file, the file is unchanged then
        public static bool SetSetting(string serverId, string settingName, string data)
        {
            try
            {
                WhileLocked(() => { WriteSetting(serverId, settingName, data); return true; });
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SaveFailed?.Invoke(serverId, $"[ERROR] The setting \"{settingName}\" was not saved, because WindowsGSM.cfg can't be written. Close programs that have the file open and change the setting again. Details: {e.Message}");
                return false;
            }
        }

        private static void WriteSetting(string serverId, string settingName, string data)
        {
            string configFile = ServerPath.GetServersConfigs(serverId, "WindowsGSM.cfg");

            if (File.Exists(configFile))
            {
                bool saved = false;

                string[] lines = ReadConfig(configFile);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] keyvalue = SplitLine(lines[i]);
                    if (keyvalue.Length == 2 && string.Equals(settingName, keyvalue[0], StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = $"{settingName}=\"{data}\"";
                        saved = true;
                    }
                }

                // write a second file first, so a full disk or a crash can't leave an empty config
                string newFile = configFile + ".new";
                File.WriteAllLines(newFile, saved ? lines : lines.Append($"{settingName}=\"{data}\""));
                File.Move(newFile, configFile, true);
            }
        }
    }
}

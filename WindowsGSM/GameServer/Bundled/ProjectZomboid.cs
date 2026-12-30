// Made by PapaGordon
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Engine;
using WindowsGSM.GameServer.Query;

namespace WindowsGSM.GameServer.Bundled
{
    // MeFriendos build based on WindowsGSM.ProjectZomboid by Richard Beard.
	public class ProjectZomboid : SteamCMDAgent
    {
        public Plugin Plugin = new Plugin
		{
			name = "WindowsGSM.ProjectZomboid",
			author = "MeFriendos",
			description = "WindowsGSM plugin for Project Zomboid Dedicated Server (MeFriendos build)",
			version = "0.1.4",
			url = "https://github.com/PapaGordon/WindowsGSM.ProjectZomboid",
			color = "#38CDD4"
		};

		public ProjectZomboid(ServerConfig serverData) : base(serverData) => base.serverData = serverData;

		public override bool loginAnonymous => true; // no Steam account needed to install the server
		public override string AppId => "380870";

		public override string StartPath => "jre64\\bin\\java.exe"; // the bundled Java runtime starts the server directly
		public string FullName = "Project Zomboid Dedicated Server";
		public bool AllowsEmbedConsole = true;
		public int PortIncrements = 2; // one for the game, one for direct connections (UDPPort). WindowsGSM skips this many ports after an install
		public object QueryMethod = new A2S(); // null, new A2S(), new FIVEM() or new UT3()

		public string Port = "16261";
		public string QueryPort = "16261";
		public string Defaultmap = "Muldraugh, KY";
		public string Maxplayers = "64";
		public string Additional = "";

		public void CreateServerCFG()
		{
			// The game writes its own config at the first start. The second port is decided at every start, see GetUdpPort.
		}

		// The game writes 16262 as second port into every new INI, so a second server on the same machine needs another one.
		// Worked out at every start, so it follows when the server's port changes later.
		// Returns the port for -udpport, null to leave it to the start parameters or the INI.
		internal static string GetUdpPort(string port, string parameters, string settings)
		{
			if (GetParameter(parameters, "udpport") != null || port == "16261" || !int.TryParse(port, out int number)) { return null; }

			// A value the admin wrote into the INI counts. Only the one every INI starts with is replaced.
			var match = Regex.Match(settings ?? string.Empty, @"^[ \t]*UDPPort[ \t]*=[ \t]*(\d+)[ \t]*\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
			if (match.Success && match.Groups[1].Value != "16262") { return null; }
			return (number + 1).ToString();
		}

        private string GetParameters()
        {
            var param = new StringBuilder();
            DirectoryInfo homePath = new DirectoryInfo(ServerPath.GetServersServerFiles(serverData.ServerID));
            string gameParameters;
            string memory = SplitMemory(serverData.ServerParam, out gameParameters);
            param.Append($"\"-Djava.awt.headless=true\" \"-Dzomboid.steam=1\" \"-Dzomboid.znetlog=1\" \"-Duser.home={homePath.Parent.FullName}\"");
            param.Append(" \"-XX:+UseZGC\" \"-XX:-CreateCoredumpOnCrash\" \"-XX:-OmitStackTraceInFastThrow\"");
            param.Append(" " + memory + " \"-Djava.library.path=natives/;natives/win64/;.\" \"-Dstatistic=0\"");
            // java classpath copied from the start script
            param.Append(" -cp \"java/;java/projectzomboid.jar/\"");
            //actual start class
            param.Append(" zombie.network.GameServer");
            param.Append($" -port {serverData.ServerPort} {gameParameters} ");

            string settingsFile = GetSettingsFile(ServerPath.GetServers(serverData.ServerID), serverData.ServerParam);
            string settings = null;
            try { if (File.Exists(settingsFile)) { settings = File.ReadAllText(settingsFile); } } catch (IOException) { }
            string udpPort = GetUdpPort(serverData.ServerPort, serverData.ServerParam, settings);
            if (udpPort != null) { param.Append($"-udpport {udpPort} "); }
            return param.ToString();
        }

        // RAM comes from -Xms/-Xmx in the start parameters, else 16 GB as before.
        // If only one is given it's used for both. Everything else goes to the game.
        internal static string SplitMemory(string parameters, out string gameParameters)
        {
            const string pattern = @"(?:^|\s+)-Xm([sx])([1-9][0-9]*[kKmMgG]?)(?=\s|$)";
            string text = parameters ?? string.Empty;
            string xms = null, xmx = null;
            foreach (Match match in Regex.Matches(text, pattern))
            {
                if (match.Groups[1].Value == "s") xms = match.Groups[2].Value;
                else xmx = match.Groups[2].Value;
            }
            gameParameters = Regex.Replace(text, pattern, string.Empty).Trim();
            if (xms == null && xmx == null) return "-Xms16g -Xmx16g";
            return "-Xms" + (xms ?? xmx) + " -Xmx" + (xmx ?? xms);
        }

		public async Task<Process> Start()
		{
            var p = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = ServerPath.GetServersServerFiles(serverData.ServerID),
                    FileName = ServerPath.GetServersServerFiles(serverData.ServerID, StartPath),
                    Arguments = GetParameters(),
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false,
                },
                EnableRaisingEvents = true,
            };

            if (serverData.EmbedConsole)
            {
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardInput = true;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                var serverConsole = new ServerConsole(serverData.ServerID);
                p.OutputDataReceived += serverConsole.AddOutput;
                p.ErrorDataReceived += serverConsole.AddOutput;

                try
                {
                    p.Start();
                }
                catch (Exception e)
                {
                    Error = e.Message;
                    return null;
                }

                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                return p;
            }

            try
            {
                p.Start();
                return p;
            }
            catch (Exception e)
            {
                Error = e.Message;
                return null;
            }
        }

        // big modded worlds need longer to save and close than other games
        public int StopSeconds = 120;

        // tells the players about a planned restart
        public string WarnCommand = "servermsg \"{message}\"";

        // save, then quit. CTRL+C only when neither console nor RCON is available.
        public async Task Stop(Process p)
        {
            await Task.Run(() =>
            {
                if (p == null || ServerStop.HasExited(p))
                    return;

                if (SendToConsole(p, "save", "quit"))
                    return;

                if (SendRcon("save"))
                {
                    SendRcon("quit");
                    return;
                }

                ServerStop.RequestOrKill(p);
            });
        }

        // The server reads commands from the embedded console
        private static bool SendToConsole(Process p, params string[] commands)
        {
            try
            {
                if (!p.StartInfo.RedirectStandardInput)
                    return false;

                foreach (string command in commands)
                    p.StandardInput.WriteLine(command);
                p.StandardInput.Flush();
                return true;
            }
            catch (InvalidOperationException) { return false; } // Picked up while running, without its console
            catch (IOException) { return false; }
        }

        // for a running server WindowsGSM picked up without its console
        public bool SendRcon(string command)
        {
            string answer;
            return SendRcon(command, out answer);
        }

        // With the server's answer. A message to the players only counts as sent when the server confirms it.
        public bool SendRcon(string command, out string answer)
        {
            answer = string.Empty;
            var settings = SourceRcon.ReadSettings(GetSettingsFile(ServerPath.GetServers(serverData.ServerID), serverData.ServerParam));
            string password, portText;
            int port;
            if (!settings.TryGetValue("RCONPassword", out password) || password.Length == 0)
                return false;
            if (!settings.TryGetValue("RCONPort", out portText) || !int.TryParse(portText, out port))
                port = 27015;

            if (!SourceRcon.Send("127.0.0.1", port, password, command, out answer))
                return false;

            return !command.StartsWith("servermsg ", StringComparison.OrdinalIgnoreCase) || IsMessageConfirmed(answer);
        }

        // the server answers "Message sent." when it has put a servermsg into the chat
        public static bool IsMessageConfirmed(string answer)
        {
            return (answer ?? string.Empty).IndexOf("Message sent", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Worlds and settings are in the Zomboid folder next to the server files, or where -cachedir points
        public string[] GetSaveFolders()
        {
            return new[] { GetParameter(serverData.ServerParam, "cachedir") ?? Path.Combine(ServerPath.GetServers(serverData.ServerID), "Zomboid") };
        }

        // <Zomboid folder>\Server\<server name>.ini, both can be changed in the start parameters
        internal static string GetSettingsFile(string serverFolder, string parameters)
        {
            string name = GetParameter(parameters, "servername") ?? "servertest";
            string folder = GetParameter(parameters, "cachedir") ?? Path.Combine(serverFolder, "Zomboid");
            return Path.Combine(folder, "Server", name + ".ini");
        }

        private static string GetParameter(string parameters, string name)
        {
            var match = Regex.Match(parameters ?? string.Empty,
                "(?:^|\\s)\"?-" + name + "(?:=|\\s+)(?:\"([^\"]+)\"|([^\\s\"]+))", RegexOptions.IgnoreCase);
            if (!match.Success) return null;
            return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        }
    }
}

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
	public class ProjectZomboid : SteamCMDAgent // Project Zomboid is installed and updated through SteamCMD.
    {
		// - Plugin details
        public Plugin Plugin = new Plugin
		{
			name = "WindowsGSM.ProjectZomboid",
			author = "MeFriendos",
			description = "WindowsGSM plugin for Project Zomboid Dedicated Server (MeFriendos build)",
			version = "0.1.4",
			url = "https://github.com/PapaGordon/WindowsGSM.ProjectZomboid",
			color = "#38CDD4"
		};

		// - Standard Constructor and properties
		public ProjectZomboid(ServerConfig serverData) : base(serverData) => base.serverData = serverData;

		// - Settings properties for SteamCMD installer
		public override bool loginAnonymous => true; // Project Zomboid does not require a steam account to install the server, so loginAnonymous = true
		public override string AppId => "380870"; // Game server appId, Project Zomboid is 380870

		// - Game server Fixed variables
		public override string StartPath => "jre64\\bin\\java.exe"; // Bundled Java runtime used to start GameServer directly.
		public string FullName = "Project Zomboid Dedicated Server"; // Game server FullName
		public bool AllowsEmbedConsole = true;  // Does this server support output redirect?
		public int PortIncrements = 2; // One for the game, one for direct connections (UDPPort). This tells WindowsGSM how many ports should skip after installation
		public object QueryMethod = new A2S(); // Query method should be use on current server type. Accepted value: null or new A2S() or new FIVEM() or new UT3()

		// - Game server default values
		public string Port = "16261"; // Default port
		public string QueryPort = "16261"; // Default query port
		public string Defaultmap = "Muldraugh, KY"; // Default map name
		public string Maxplayers = "64"; // Default maxplayers
		public string Additional = ""; // Additional server start parameter

		// - Create a default cfg for the game server after installation
		public void CreateServerCFG()
		{
			// The game writes its own config at the first start. The second port is decided at every start, see GetUdpPort.
		}

		/// <summary>
		/// The game writes 16262 as the second port into every new INI, so a second server on the same machine needs another one.
		/// It is worked out at every start, so it follows when the port of the server is changed later.
		/// </summary>
		/// <returns>The port to pass with -udpport, null to leave it to the start parameters or the INI</returns>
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
            //java classpath copied from startScript
            param.Append(" -cp \"java/;java/projectzomboid.jar/\"");
            //actual start class
            param.Append(" zombie.network.GameServer");
            //add custom parameters and ports
            param.Append($" -port {serverData.ServerPort} {gameParameters} ");

            string settingsFile = GetSettingsFile(ServerPath.GetServers(serverData.ServerID), serverData.ServerParam);
            string settings = null;
            try { if (File.Exists(settingsFile)) { settings = File.ReadAllText(settingsFile); } } catch (IOException) { }
            string udpPort = GetUdpPort(serverData.ServerPort, serverData.ServerParam, settings);
            if (udpPort != null) { param.Append($"-udpport {udpPort} "); }
            return param.ToString();
        }

        // RAM comes from -Xms/-Xmx in the start parameters, otherwise it stays at 16 GB as before.
        // If only one of the two is given, it is used for both. Everything else is passed to the game.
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

		// - Start server function, return its Process to WindowsGSM
		public async Task<Process> Start()
		{
			// Prepare Process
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

            // Set up Redirect Input and Output to WindowsGSM Console if EmbedConsole is on
            if (serverData.EmbedConsole)
            {
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardInput = true;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                var serverConsole = new ServerConsole(serverData.ServerID);
                p.OutputDataReceived += serverConsole.AddOutput;
                p.ErrorDataReceived += serverConsole.AddOutput;

                // Start Process
                try
                {
                    p.Start();
                }
                catch (Exception e)
                {
                    Error = e.Message;
                    return null; // return null if fail to start
                }

                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                return p;
            }

            // Start Process
            try
            {
                p.Start();
                return p;
            }
            catch (Exception e)
            {
                Error = e.Message;
                return null; // return null if fail to start
            }
        }

        // - Time to save and close, big modded worlds need longer than other games
        public int StopSeconds = 120;

        // - Tells the players about a planned restart
        public string WarnCommand = "servermsg \"{message}\"";

        // - Stop server function: save, then quit. CTRL+C only when neither the console nor RCON is available.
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

        // For a running server that WindowsGSM picked up without its console
        public bool SendRcon(string command)
        {
            string answer;
            return SendRcon(command, out answer);
        }

        /// <summary>
        /// The answer of the server comes along. A message to the players only counts as sent when the server confirms it.
        /// </summary>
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

        /// <summary>The server answers "Message sent." when it has put a servermsg into the chat.</summary>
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

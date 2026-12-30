using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Engine;

namespace WindowsGSM.Plugins
{
    // The class name has to be the same as the file name and the folder name, just without .cs.
    // SteamCMDAgent does the install and the updates for games that are on Steam.
    public class Necesse : SteamCMDAgent
    {
        // This is what shows up in the Plugins panel. Put your own name, text and link in.
        public Plugin Plugin = new Plugin
        {
            name = "WindowsGSM.Necesse",
            author = "PapaGordon",
            description = "Template for your own plugin, runs a Necesse server",
            version = "1.0.0",
            url = "https://github.com/PapaGordon/WindowsGSM.Template",
            color = "#4f8f3a"
        };

        // WindowsGSM hands over the settings of the server here. Keep it like this, only the name changes.
        public Necesse(ServerConfig serverData) : base(serverData) { }

        // The number of the dedicated server on SteamDB. Not the one of the game itself, that's a different number.
        public override string AppId => "1169370";

        // Most servers don't need a Steam account. With false WindowsGSM asks for a login.
        public override bool loginAnonymous => true;

        // A file that has to be there after the install. WindowsGSM checks with it if the install worked.
        public override string StartPath => "Server.jar";

        // The name in the install list. Don't change it later, servers are saved with it.
        public string FullName = "Necesse Dedicated Server";

        // What a new server starts with. The user can change all of it under Edit config.
        public string Port = "14159";
        public string QueryPort = "14159";
        public string Defaultmap = "world";
        public string Maxplayers = "10";
        public string Additional = "";

        // How far apart the ports of two servers of this game are.
        public int PortIncrements = 1;

        // How WindowsGSM asks the server for the number of players.
        // For most Steam games it's new WindowsGSM.GameServer.Query.A2S(). Necesse has no such query, so null.
        public object QueryMethod = null;

        // true if WindowsGSM may show the console of the server inside its own window.
        // Before Start, WindowsGSM sets this to the switch "Console inside WindowsGSM".
        // Careful with true: after a restart of WindowsGSM the input of the server is gone, then it only gets CTRL+C.
        // So first check that your game saves on CTRL+C. Necesse just quits, that's why it's false here.
        public bool AllowsEmbedConsole = false;

        // Optional and only in WindowsGSM Evolved. How many seconds the server gets to save and close.
        public int StopSeconds = 60;

        // Optional, Evolved only too. The chat command behind "Warn players", {message} is the warning.
        public string WarnCommand = "say {message}";

        // Runs once after the install. If the game needs a config file, write it here.
        // Necesse makes its own, so this stays empty.
        public void CreateServerCFG()
        {
        }

        // Starts the server and gives the process back to WindowsGSM.
        // If it doesn't work, return null and put the reason in Error. That text ends up in the log.
        public async Task<Process> Start()
        {
            string folder = ServerPath.GetServersServerFiles(serverData.ServerID);
            // Necesse brings its own Java. For most games this is just the EXE of the server.
            string java = Path.Combine(folder, "jre", "bin", "java.exe");
            if (!File.Exists(java))
            {
                Error = $"{java} is missing. Try Check and repair files.";
                return null;
            }

            // The start parameters, built from the settings of the server.
            // -localdir keeps the world in the server folder, so the backup gets it.
            // ServerParam comes last so the user's own parameters win.
            string param = $"-jar {StartPath} -nogui -localdir";
            param += $" -world \"{serverData.ServerMap}\"";
            param += $" -port {serverData.ServerPort}";
            param += $" -slots {serverData.ServerMaxPlayer}";
            param += $" {serverData.ServerParam}";

            var p = new Process
            {
                StartInfo =
                {
                    FileName = java,
                    Arguments = param,
                    WorkingDirectory = folder,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };

            // For the console inside WindowsGSM, hand over the output and the input of the server.
            // Not used for Necesse, see AllowsEmbedConsole. Your game most likely wants it.
            if (AllowsEmbedConsole)
            {
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardInput = true;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                var console = new ServerConsole(serverData.ServerID);
                p.OutputDataReceived += console.AddOutput;
                p.ErrorDataReceived += console.AddOutput;
            }

            try
            {
                p.Start();
                if (AllowsEmbedConsole)
                {
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                }
                return p;
            }
            catch (Exception e)
            {
                Error = e.Message;
                return null;
            }
        }

        // Only ask the server to close here, WindowsGSM does the waiting.
        // SendCommand is only in WindowsGSM Evolved.
        // Game has no stop command? Then use ServerStop.RequestOrKill(p), that's CTRL+C and Evolved only too.
        public async Task Stop(Process p)
        {
            await Task.Run(() => ServerStop.SendCommand(p, "stop"));
        }
    }
}

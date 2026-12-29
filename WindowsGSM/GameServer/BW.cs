using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace WindowsGSM.GameServer
{
    class BW
    {
        private readonly Functions.ServerConfig _serverData;

        public string Error;
        public string Notice;

        public const string FullName = "BlackWake Dedicated Server";
        public string StartPath = "BlackwakeServer.exe";
        public bool AllowsEmbedConsole = false;
        public bool EndsWithoutShutdown = true; // See Stop
        public int PortIncrements = 3;
        public dynamic QueryMethod = new Query.A2S();

        public string Port = "25001";
        public string QueryPort = "27015";
        public string Defaultmap = "Island";
        public string Maxplayers = "54";
        public string Additional = string.Empty;

        public string AppId = "423410";

        public BW(Functions.ServerConfig serverData)
        {
            _serverData = serverData;
        }

        public async void CreateServerCFG()
        {
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Server.cfg");
            if (await Functions.Github.DownloadGameServerConfig(configPath, _serverData.ServerGame))
            {
                string configText = File.ReadAllText(configPath);
                configText = configText.Replace("{{serverName}}", _serverData.ServerName);
                configText = configText.Replace("{{serverIP}}", _serverData.ServerIP);
                configText = configText.Replace("{{serverPort}}", _serverData.ServerPort);
                configText = configText.Replace("{{steamPort}}", (int.Parse(_serverData.ServerPort) + 2014).ToString());
                File.WriteAllText(configPath, configText);
            }
        }

        // The server answers on the port its Server.cfg names for Steam, whatever Edit config says
        public string GetQueryPort()
        {
            if (_serverData == null) { return null; }
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Server.cfg");
            return File.Exists(configPath) ? Functions.QueryPorts.FromSetting(File.ReadAllText(configPath), "sport") : null;
        }

        public async Task<Process> Start()
        {
            string exePath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            if (!File.Exists(exePath))
            {
                Error = $"{Path.GetFileName(exePath)} not found ({exePath})";
                return null;
            }

            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Server.cfg");
            if (!File.Exists(configPath))
            {
                Notice = $"{Path.GetFileName(configPath)} not found ({configPath})";
            }

            // At its first start the game creates Admin.txt and Mod.txt and reads them while it still has them open.
            // It then stays in its menu, plays the menu music and opens no port. With the files in place it starts as a server.
            foreach (string name in new[] { "Admin.txt", "Mod.txt" })
            {
                string listPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, name);
                try { if (!File.Exists(listPath)) { File.WriteAllText(listPath, string.Empty); } }
                catch (IOException) { } // The game then creates them itself, as before
            }

            string param = "-batchmode -nographics " + _serverData.ServerParam;

            Process p = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID),
                    FileName = exePath,
                    Arguments = param,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    CreateNoWindow = true,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true,
            };
            p.Start();

            return p;
        }

        public async Task Stop(Process p)
        {
            // Blackwake has no console and no command to shut down. Asking its hidden window to close makes the server
            // crash and hang, so it is ended at once, as it always was. It keeps no world that could be lost.
            await Task.Run(() => Functions.ServerStop.Kill(p));
        }

        public async Task<Process> Install()
        {
            var steamCMD = new Installer.SteamCMD();
            Process p = await steamCMD.Install(_serverData.ServerID, string.Empty, AppId);
            Error = steamCMD.Error;

            return p;
        }

        public async Task<Process> Update(bool validate = false, string custom = null)
        {
            var (p, error) = await Installer.SteamCMD.UpdateEx(_serverData.ServerID, AppId, validate, custom: custom);
            Error = error;
            return p;
        }

        public bool IsInstallValid()
        {
            return File.Exists(Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath));
        }

        public bool IsImportValid(string path)
        {
            Error = $"The folder is missing {Path.GetFileName(StartPath)}";
            return File.Exists(Path.Combine(path, StartPath));
        }

        public string GetLocalBuild()
        {
            var steamCMD = new Installer.SteamCMD();
            return steamCMD.GetLocalBuild(_serverData.ServerID, AppId);
        }

        public async Task<string> GetRemoteBuild()
        {
            var steamCMD = new Installer.SteamCMD();
            return await steamCMD.GetRemoteBuild(AppId);
        }
    }
}

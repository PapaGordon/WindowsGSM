using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace WindowsGSM.GameServer
{
    class HEAT : Engine.Unity
    {
        private readonly Functions.ServerConfig _serverData;

        public string Error;
        public string Notice;

        public const string FullName = "Heat Dedicated Server";
        public string StartPath = "Heat.exe";
        public bool AllowsEmbedConsole = false;
        public int PortIncrements = 1;
        public dynamic QueryMethod = new Query.A2S();

        public string Port = "7450";
        public string QueryPort = "27015";
        public string Defaultmap = "America";
        public string Maxplayers = "40";
        public string Additional = string.Empty;

        public string AppId = "996600";

        public HEAT(Functions.ServerConfig serverData)
        {
            _serverData = serverData;
        }

        public async void CreateServerCFG()
        {
            //Download ServerSettings.cfg
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Configuration", "ServerSettings.cfg");
            if (await Functions.Github.DownloadGameServerConfig(configPath, FullName))
            {
                string configText = File.ReadAllText(configPath);
                configText = configText.Replace("{{ServerName}}", _serverData.ServerName);
                configText = configText.Replace("{{Maxplayers}}", Maxplayers);
                configText = configText.Replace("{{ServerIP}}", _serverData.ServerIP);
                configText = configText.Replace("{{ServerPort}}", _serverData.ServerPort);
                // The file names the port for Steam as a fixed number. That is the port the server answers on.
                configText = System.Text.RegularExpressions.Regex.Replace(configText, @"(?m)^(\s*steamAuthPort\s*=\s*)'\d+'", "${1}'" + _serverData.ServerQueryPort + "'");
                File.WriteAllText(configPath, configText);
            }
        }

        // After /shutdown the game saves and ends, but the console program that started it stays open
        public bool HasShutDown(System.DateTime stopRequested)
        {
            return !Functions.ServerStop.RunsFrom(Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Heat.exe"));
        }

        // The server answers on the port its settings file names for Steam, whatever Edit config says
        public string GetQueryPort()
        {
            if (_serverData == null) { return null; }
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Configuration", "ServerSettings.cfg");
            return File.Exists(configPath) ? Functions.QueryPorts.FromSetting(File.ReadAllText(configPath), "steamAuthPort") : null;
        }

        public async Task<Process> Start()
        {
            string exePath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            if (!File.Exists(exePath))
            {
                Error = $"{Path.GetFileName(exePath)} not found ({exePath})";
                return null;
            }

            string serverPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "Server.exe");
            if (!File.Exists(serverPath))
            {
                Error = $"{Path.GetFileName(serverPath)} not found ({serverPath})";
                return null;
            }

            string param = $"-batchmode -nographics -silent-crashes {_serverData.ServerParam}";

            Process p = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID),
                    FileName = serverPath,
                    Arguments = param,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };
            p.Start();

            return p;
        }

        public async Task Stop(Process p)
        {
            await Task.Run(() =>
            {
                // The console of Heat reads the keyboard itself. Text posted to its window never arrived there.
                if (!Functions.ServerStop.TypeIntoConsole(p, "/shutdown"))
                    Functions.ServerStop.SendToWindow(p, "/shutdown");
            });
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

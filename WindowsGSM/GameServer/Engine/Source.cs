using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

// Made by PapaGordon

namespace WindowsGSM.GameServer.Engine
{
    public class Source : Functions.IConsoleResume
    {
        public Functions.ServerConfig serverData;

        public string Error;
        public string Notice;

        public string StartPath = "srcds.exe";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public dynamic QueryMethod = new Query.A2S();

        public virtual string Port { get { return "27015"; } }
        public virtual string QueryPort { get { return "27015"; } }
        public virtual string Defaultmap { get { return string.Empty; } }
        public virtual string Maxplayers { get { return "24"; } }
        public virtual string Additional { get { return "-nocrashdialog +clientport {{clientport}}"; } }

        /// <summary>True for a game whose server comes without the files it signs in to Steam with, or with a set that does not fit together</summary>
        protected virtual bool NeedsSteamClientFiles { get { return false; } }

        public virtual string Game { get { return string.Empty; } }
        public virtual string AppId { get { return string.Empty; } }

        public Source(Functions.ServerConfig serverData) => this.serverData = serverData;

        public async Task<Process> Start()
        {
            string srcdsPath = Functions.ServerPath.GetServersServerFiles(serverData.ServerID, StartPath);
            if (!File.Exists(srcdsPath))
            {
                Error = $"{StartPath} not found ({srcdsPath})";
                return null;
            }

            string configPath = Functions.ServerPath.GetServersServerFiles(serverData.ServerID, Game, "cfg/server.cfg");
            if (!File.Exists(configPath))
            {
                Notice = $"server.cfg not found ({configPath})";
            }

            StringBuilder sb = new StringBuilder();
            sb.Append($"-console");
            sb.Append(string.IsNullOrWhiteSpace(Game) ? string.Empty : $" -game {Game}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerIP) ? string.Empty : $" -ip {serverData.ServerIP}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerPort) ? string.Empty : $" -port {serverData.ServerPort}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerMaxPlayer) ? string.Empty : $" -maxplayers{(AppId == "740" ? "_override" : "")} {serverData.ServerMaxPlayer}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerGSLT) ? string.Empty : $" +sv_setsteamaccount {serverData.ServerGSLT}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerParam) ? string.Empty : $" {serverData.ServerParam}");
            sb.Append(string.IsNullOrWhiteSpace(serverData.ServerMap) ? string.Empty : $" +map {serverData.ServerMap}");
            string param = sb.ToString();

            // Redirecting even stdout passes WGSM's input handle to SRCDS.
            // A GUI process has no console input buffer, so SRCDS fails after loading.
            string root = Functions.ServerPath.GetServersServerFiles(serverData.ServerID);
            if (NeedsSteamClientFiles) Functions.SteamClientFiles.Refresh(Functions.ServerPath.GetBin("steamcmd"), root);
            if (AllowsEmbedConsole) SourceConsoleLog.Rotate(Path.Combine(root, Game));
            var consoleLog = AllowsEmbedConsole ? new SourceConsoleLog(Path.Combine(root, Game)) : null;
            if (AllowsEmbedConsole) param += " -condebug";
            var p = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = root,
                    FileName = srcdsPath,
                    Arguments = param,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };
            p.Start();
            if (consoleLog != null)
            {
                var serverConsole = new Functions.ServerConsole(serverData.ServerID);
                _ = Task.Run(() => consoleLog.Follow(p, serverConsole.AddOutputLine));
            }

            return p;
        }

        public bool ResumeConsole(Process p)
        {
            var log = SourceConsoleLog.Resume(Path.Combine(Functions.ServerPath.GetServersServerFiles(serverData.ServerID), Game), p.StartTime.ToUniversalTime());
            if (log == null) { return false; }

            var serverConsole = new Functions.ServerConsole(serverData.ServerID);
            _ = Task.Run(() =>
            {
                serverConsole.KnowPlayers(log.EarlierPlayers());
                return log.Follow(p, serverConsole.AddOutputLine);
            });
            return true;
        }

        public async Task Stop(Process p)
        {
            await Task.Run(() =>
            {
                Functions.ServerStop.SendToWindow(p, "quit");
            });
        }

        public async void CreateServerCFG()
        {
            //Download server.cfg
            string configPath = Functions.ServerPath.GetServersServerFiles(serverData.ServerID, Game, "cfg/server.cfg");
            if (await Functions.Github.DownloadGameServerConfig(configPath, serverData.ServerGame))
            {
                string configText = File.ReadAllText(configPath);
                configText = configText.Replace("{{hostname}}", serverData.ServerName);
                configText = configText.Replace("{{rcon_password}}", serverData.GetRCONPassword());
                File.WriteAllText(configPath, configText);
            }

            //Edit WindowsGSM.cfg
            string configFile = Functions.ServerPath.GetServersConfigs(serverData.ServerID, "WindowsGSM.cfg");
            if (File.Exists(configFile))
            {
                string configText = File.ReadAllText(configFile);
                configText = configText.Replace("{{clientport}}", (int.Parse(serverData.ServerPort) - 10).ToString());
                File.WriteAllText(configFile, configText);
            }
        }

        public async Task<Process> Install()
        {
            var steamCMD = new Installer.SteamCMD();
            Process p = await steamCMD.Install(serverData.ServerID, string.Empty, AppId, true);
            Error = steamCMD.Error;

            return p;
        }

        public async Task<Process> Update(bool validate = false, string custom = null)
        {
            var (p, error) = await Installer.SteamCMD.UpdateEx(serverData.ServerID, AppId, validate, custom: custom);
            Error = error;
            return p;
        }

        public bool IsInstallValid()
        {
            return File.Exists(Functions.ServerPath.GetServersServerFiles(serverData.ServerID, StartPath));
        }

        public bool IsImportValid(string path)
        {
            Error = $"The folder is missing {StartPath}";
            return File.Exists(Path.Combine(path, StartPath));
        }

        public string GetLocalBuild()
        {
            var steamCMD = new Installer.SteamCMD();
            return steamCMD.GetLocalBuild(serverData.ServerID, AppId);
        }

        public async Task<string> GetRemoteBuild()
        {
            var steamCMD = new Installer.SteamCMD();
            return await steamCMD.GetRemoteBuild(AppId);
        }
    }
}

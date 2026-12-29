// Made by PapaGordon
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Engine;

namespace WindowsGSM.GameServer.Bundled
{
    public class FarmingSimulator22 : SteamCMDAgent
    {
        public Plugin Plugin = new Plugin
        {
            name = "WindowsGSM.FarmingSimulator22",
            author = "MeFriendos",
            description = "WindowsGSM plugin for Farming Simulator 22 Dedicated Server",
            version = "0.1.2",
            url = "https://github.com/PapaGordon/WindowsGSM.FarmingSimulator22",
            color = "#80B918"
        };

        public override bool loginAnonymous => false;
        public override string AppId => "1248130";
        public override string StartPath => @"dedicatedServer.exe";

        public FarmingSimulator22(ServerConfig serverData) : base(serverData)
        {
            base.serverData = _serverData = serverData;
        }

        private readonly ServerConfig _serverData;

        // Savegames and the settings of the web interface are in the documents of the Windows user. Mods are not saves.
        public string[] GetSaveFolders()
        {
            string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "FarmingSimulator2022");
            if (!Directory.Exists(profile)) { return new string[0]; }

            var folders = new System.Collections.Generic.List<string>(Directory.GetDirectories(profile, "savegame*"));
            folders.Add(Path.Combine(profile, "dedicated_server"));
            return folders.ToArray();
        }

        public string FullName = "Farming Simulator 22 Dedicated Server";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public object QueryMethod = null;

        public string Port = "10823";
        public string QueryPort = "10823";
        public string Defaultmap = "";
        public string Maxplayers = "16";
        public string Additional = "";

        public async void CreateServerCFG()
        {
            await Task.Run(() => EnsureSteamAppIdFile());
        }

        // Raziel's fork uses the same SteamCMD agent, but its base Update()
        // assumes SteamCMD always returned a process. Keep a missing account
        // or failed SteamCMD start as a normal WindowsGSM error instead.
        public new async Task<Process> Update(bool validate = false, string custom = null)
        {
            var result = await WindowsGSM.Installer.SteamCMD.UpdateEx(
                _serverData.ServerID,
                AppId,
                validate,
                custom: custom,
                loginAnonymous: loginAnonymous
            );

            Process process = result.Item1;
            Error = result.Item2;

            if (process == null)
                return null;

            await Task.Run(() => process.WaitForExit());
            return process;
        }

        public Task<Process> Start()
        {
            string serverFiles = ServerPath.GetServersServerFiles(_serverData.ServerID);
            string serverManager = ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            string gameExecutable = ServerPath.GetServersServerFiles(_serverData.ServerID, @"x64\FarmingSimulator2022Game.exe");
            string serverConfig = ServerPath.GetServersServerFiles(_serverData.ServerID, "dedicatedServer.xml");

            if (!File.Exists(serverManager))
            {
                Error = $"File not found: {serverManager}";
                return Task.FromResult<Process>(null);
            }

            if (!File.Exists(gameExecutable))
            {
                Error = $"File not found: {gameExecutable}";
                return Task.FromResult<Process>(null);
            }

            if (!File.Exists(serverConfig))
            {
                Error = "dedicatedServer.xml is missing. Validate the Farming Simulator 22 installation in WindowsGSM.";
                return Task.FromResult<Process>(null);
            }

            if (!EnsureSteamAppIdFile())
            {
                Error = "steam_appid.txt could not be created. Check the server folder permissions.";
                return Task.FromResult<Process>(null);
            }

            // Raziel writes the current Embed Console state into this field
            // immediately before Start(), so use that live value here.
            bool embedConsole = AllowsEmbedConsole;

            var process = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = serverFiles,
                    FileName = serverManager,
                    WindowStyle = embedConsole ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };

            if (embedConsole)
            {
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;

                var serverConsole = new ServerConsole(_serverData.ServerID);
                process.OutputDataReceived += serverConsole.AddOutput;
                process.ErrorDataReceived += serverConsole.AddOutput;
            }

            try
            {
                process.Start();

                if (embedConsole)
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                }

                return Task.FromResult(process);
            }
            catch (FileNotFoundException e)
            {
                Error = $"File not found: {e.Message}";
            }
            catch (UnauthorizedAccessException e)
            {
                Error = $"Access denied: {e.Message}";
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            process.Dispose();
            return Task.FromResult<Process>(null);
        }

        public async Task Stop(Process process)
        {
            if (process == null)
                return;

            // CTRL+C lets the server save. WindowsGSM waits for it and only ends it after the time limit.
            await Task.Run(() => ServerStop.RequestOrKill(process));
        }

        private bool EnsureSteamAppIdFile()
        {
            try
            {
                string path = ServerPath.GetServersServerFiles(_serverData.ServerID, "steam_appid.txt");
                const string expected = "1248130";

                if (File.Exists(path) && string.Equals(File.ReadAllText(path).Trim(), expected, StringComparison.Ordinal))
                    return true;

                File.WriteAllText(path, expected + Environment.NewLine);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}

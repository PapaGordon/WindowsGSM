using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace WindowsGSM.GameServer
{
    class VTS
    {
        private readonly ServerConfig _serverData;

        public string Error;
        public string Notice;

        public const string FullName = "Vintage Story Dedicated Server";
        public string WarnCommand = "/announce {message}"; // Tells the players about a planned restart. Tested with a real server.
        public string StartPath = "VintageStoryServer.exe";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public dynamic QueryMethod = null;

        public string Port = "42420";
        public string QueryPort = "42420";
        public string Defaultmap = "default";
        public string Maxplayers = "16";
        public string Additional = "--dataPath ./data";

        public VTS(ServerConfig serverData)
        {
            _serverData = serverData;
        }

        public async void CreateServerCFG()
        {
            //Download serverconfig.json
            var replaceValues = new List<(string, string)>()
            {
                ("{{ServerName}}", _serverData.ServerName),
                ("{{Port}}", _serverData.ServerPort),
                ("{{MaxClients}}", _serverData.ServerMaxPlayer)
            };

            await Github.DownloadGameServerConfig(ServerPath.GetServersServerFiles(_serverData.ServerID, "data", "serverconfig.json"), FullName, replaceValues);
        }

        public async Task<Process> Start()
        {
            string exePath = ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            if (!File.Exists(exePath))
            {
                Error = $"{Path.GetFileName(exePath)} not found ({exePath})";
                return null;
            }

            Process p = new Process
            {
                StartInfo =
                {
                    WorkingDirectory = Directory.GetParent(exePath).FullName,
                    FileName = exePath,
                    Arguments = _serverData.ServerParam,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };

            if (AllowsEmbedConsole)
            {
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardInput = true;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                var serverConsole = new ServerConsole(_serverData.ServerID);
                p.OutputDataReceived += serverConsole.AddOutput;
                p.ErrorDataReceived += serverConsole.AddOutput;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                return p;
            }

            p.Start();
            return p;
        }

        public async Task Stop(Process p)
        {
            await Task.Run(() => Functions.ServerStop.SendCommand(p, "/stop"));
        }

        public async Task<Process> Install()
        {
            await Download(ServerPath.GetServersServerFiles(_serverData.ServerID));
            return null;
        }

        // Download the latest server from https://cdn.vintagestory.at/gamefiles/stable/ and extract it
        private async Task<bool> Download(string folder)
        {
            string version = await GetRemoteBuild();
            if (string.IsNullOrWhiteSpace(version))
            {
                Error = "Failed to find the latest Vintage Story server version.";
                return false;
            }

            string zipName = $"vs_server_win-x64_{version}.zip";
            string zipPath = Path.Combine(folder, zipName);
            try { await Functions.Download.ToFile($"https://cdn.vintagestory.at/gamefiles/stable/{zipName}", zipPath); }
            catch (Exception e)
            {
                Error = $"Failed to download {zipName}. {e.Message}";
                return false;
            }

            if (!await FileManagement.ExtractZip(zipPath, folder))
            {
                Error = $"Failed to extract {zipName}";
                return false;
            }

            // Leave it if it can't be deleted
            await FileManagement.DeleteAsync(zipPath);
            return true;
        }

        public async Task<Process> Update()
        {
            // Everything goes to a second folder first, so a failed download never costs the installed server.
            // Only what the download contains is replaced. Worlds stay where they are, also with another --dataPath.
            string updatePath = ServerPath.GetServers(_serverData.ServerID, "__update");
            try
            {
                if (Directory.Exists(updatePath)) { Directory.Delete(updatePath, true); }
                Directory.CreateDirectory(updatePath);
                if (!await Download(updatePath)) { return null; }

                if (!File.Exists(Path.Combine(updatePath, StartPath)))
                {
                    Error = $"The download contains no {StartPath}. The installed server was not changed.";
                    return null;
                }

                await Task.Run(() => DirectoryManagement.ReplaceContent(updatePath, ServerPath.GetServersServerFiles(_serverData.ServerID), "Mods"));
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            return null;
        }

        public bool IsInstallValid()
        {
            string exePath = ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            return File.Exists(exePath);
        }

        public bool IsImportValid(string path)
        {
            string exePath = Path.Combine(path, StartPath);
            Error = $"The folder is missing {StartPath}";
            return File.Exists(exePath);
        }

        public string GetLocalBuild()
        {
            // Get local version in VintageStoryServer.exe
            string exePath = ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath);
            if (!File.Exists(exePath))
            {
                Error = $"{StartPath} is missing.";
                return string.Empty;
            }

            return FileVersionInfo.GetVersionInfo(exePath).ProductVersion; // return "1.12.14"
        }

        public async Task<string> GetRemoteBuild()
        {
            try
            {
                string version = (await Functions.Download.GetText("https://api.vintagestory.at/lateststable.txt")).Trim();
                if (Regex.IsMatch(version, @"^\d+\.\d+\.\d+$")) { return version; }
                Error = "The version list of Vintage Story has changed.";
                return string.Empty;
            }
            catch
            {
                Error = "Failed to get remote build";
                return string.Empty;
            }
        }
    }
}

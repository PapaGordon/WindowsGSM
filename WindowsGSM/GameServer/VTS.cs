using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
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
            await Task.Run(() =>
            {
                if (p.StartInfo.RedirectStandardInput)
                {
                    p.StandardInput.WriteLine("/stop");
                }
                else
                {
                    ServerConsole.SendMessageToMainWindow(p.MainWindowHandle, "/stop");
                }
            });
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
            using (WebClient webClient = new WebClient())
            {
                try { await webClient.DownloadFileTaskAsync($"https://cdn.vintagestory.at/gamefiles/stable/{zipName}", zipPath); }
                catch
                {
                    Error = $"Fail to download {zipName}";
                    return false;
                }
            }

            if (!await FileManagement.ExtractZip(zipPath, folder))
            {
                Error = $"Fail to extract {zipName}";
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

                await Task.Run(() => DirectoryManagement.ReplaceContent(updatePath, ServerPath.GetServersServerFiles(_serverData.ServerID)));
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
            Error = $"Invalid Path! Fail to find {StartPath}";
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
            // Get latest build in https://aur.archlinux.org/cgit/aur.git/log/?h=vintagestory with regex
            try
            {
                using (WebClient webClient = new WebClient())
                {
                    string html = await webClient.DownloadStringTaskAsync("https://aur.archlinux.org/cgit/aur.git/log/?h=vintagestory");
                    Regex regex = new Regex(@"(\d{1,}\.\d{1,}\.\d{1,})<\/a>"); // Match "1.12.14</a>"
                    return regex.Match(html).Groups[1].Value; // Get first group -> "1.12.14"
                }
            }
            catch
            {
                Error = "Fail to get remote build";
                return string.Empty;
            }
        }
    }
}

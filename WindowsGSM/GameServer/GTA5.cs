using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace WindowsGSM.GameServer
{
    class GTA5
    {
        private const string VersionList = "https://changelogs-live.fivem.net/api/changelog/versions/win32/server";

        private readonly Functions.ServerConfig _serverData;

        public string Error;
        public string Notice;

        public const string FullName = "Grand Theft Auto V Dedicated Server (FiveM)";
        public string StartPath = @"server\FXServer.exe";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public dynamic QueryMethod = new Query.FIVEM();

        public string Port = "30120";
        public string QueryPort = "30120";
        public string Defaultmap = "fivem-map-skater";
        public string Maxplayers = "32";
        public string Additional = "+exec server.cfg";

        public GTA5(Functions.ServerConfig serverData)
        {
            _serverData = serverData;
        }

        public async void CreateServerCFG()
        {
            //Download server.cfg
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, @"cfx-server-data-master\server.cfg");
            if (await Functions.Github.DownloadGameServerConfig(configPath, FullName))
            {
                string configText = File.ReadAllText(configPath);
                configText = configText.Replace("{{hostname}}", _serverData.ServerName);
                configText = configText.Replace("{{rcon_password}}", _serverData.GetRCONPassword());
                configText = configText.Replace("{{ip}}", _serverData.GetIPAddress());
                configText = configText.Replace("{{port}}", _serverData.ServerPort);
                configText = configText.Replace("{{maxplayers}}", Maxplayers);
                File.WriteAllText(configPath, configText);
            }

            //Download sample logo
            string logoPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, @"cfx-server-data-master\myLogo.png");
            await Functions.Github.DownloadGameServerConfig(logoPath, FullName);
        }

        public async Task<Process> Start()
        {
            string fxServerPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, @"server\FXServer.exe");
            if (!File.Exists(fxServerPath))
            {
                Error = $"FXServer.exe not found ({fxServerPath})";
                return null;
            }

            string citizenPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, @"server\citizen");
            if (!Directory.Exists(citizenPath))
            {
                Error = $"Directory citizen not found ({citizenPath})";
                return null;
            }

            string serverDataPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "cfx-server-data-master");
            if (!Directory.Exists(serverDataPath))
            {
                Error = $"Directory cfx-server-data-master not found ({serverDataPath})";
                return null;
            }

            string configPath = Path.Combine(serverDataPath, "server.cfg");
            if (!File.Exists(configPath))
            {
                Notice = $"server.cfg not found ({configPath})";
            }

            Process p;
            if (!AllowsEmbedConsole)
            {
                p = new Process
                {
                    StartInfo =
                    {
                        WorkingDirectory = serverDataPath,
                        FileName = fxServerPath,
                        Arguments = $"+set citizen_dir \"{citizenPath}\" {_serverData.ServerParam}",
                        WindowStyle = ProcessWindowStyle.Minimized,
                        UseShellExecute = false
                    },
                    EnableRaisingEvents = true
                };
                p.Start();
            }
            else
            {
                p = new Process
                {
                    StartInfo =
                    {
                        WorkingDirectory = serverDataPath,
                        FileName = fxServerPath,
                        Arguments = $"+set citizen_dir \"{citizenPath}\" {_serverData.ServerParam}",
                        WindowStyle = ProcessWindowStyle.Minimized,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    },
                    EnableRaisingEvents = true
                };
                var serverConsole = new Functions.ServerConsole(_serverData.ServerID);
                p.OutputDataReceived += serverConsole.AddOutput;
                p.ErrorDataReceived += serverConsole.AddOutput;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }

            return p;
        }

        public async Task Stop(Process p)
        {
            await Task.Run(() => Functions.ServerStop.SendCommand(p, "quit"));
        }

        public async Task<Process> Install()
        {
            try
            {
                string serverFiles = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID);
                await InstallServer(await GetRecommended());

                //Download cfx-server-data-master and extract to folder cfx-server-data-master then delete cfx-server-data-master.zip
                string zipPath = Path.Combine(serverFiles, "cfx-server-data-master.zip");
                try
                {
                    await Functions.Download.ToFile("https://github.com/citizenfx/cfx-server-data/archive/master.zip", zipPath);
                    await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, serverFiles, true));
                }
                finally
                {
                    File.Delete(zipPath);
                }
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            return null;
        }

        public async Task<Process> Update()
        {
            try
            {
                var release = await GetRecommended();
                if (GetBuildNumber(GetLocalBuild()) < release.Build)
                {
                    await InstallServer(release);
                }
                Error = null;
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            return null;
        }

        private sealed class Release
        {
            internal int Build;
            internal string Url;
        }

        /// <summary>The build that Cfx.re recommends, from the list its own changelog uses</summary>
        private static async Task<Release> GetRecommended()
        {
            var versions = JObject.Parse(await Functions.Download.GetText(VersionList));
            int build = GetBuildNumber((string)versions["recommended"]);
            string url = (string)versions["recommended_download"];
            if (build == 0 || url == null || !url.StartsWith("https://", StringComparison.Ordinal) || !url.EndsWith(".zip", StringComparison.Ordinal))
            {
                throw new InvalidDataException("The FiveM version list has changed. No server build found.");
            }

            return new Release { Build = build, Url = url };
        }

        /// <summary>Downloads and extracts to a second folder first, so a failed download never costs the installed server</summary>
        private async Task InstallServer(Release release)
        {
            string updatePath = Functions.ServerPath.GetServers(_serverData.ServerID, "__update");
            string newServer = Path.Combine(updatePath, "server");
            string zipPath = Functions.ServerPath.GetServers(_serverData.ServerID, "__update.zip");
            try
            {
                if (Directory.Exists(updatePath)) { Directory.Delete(updatePath, true); }
                Directory.CreateDirectory(newServer);
                await Functions.Download.ToFile(release.Url, zipPath);
                await Task.Run(() =>
                {
                    ZipFile.ExtractToDirectory(zipPath, newServer);
                    if (!File.Exists(Path.Combine(newServer, "FXServer.exe"))) { throw new IOException("The download contains no FXServer.exe. Nothing was changed."); }
                    Functions.DirectoryManagement.ReplaceContent(updatePath, Functions.ServerPath.GetServersServerFiles(_serverData.ServerID));
                });
            }
            finally
            {
                File.Delete(zipPath);
            }

            File.WriteAllText(Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "FiveM-version.txt"), release.Build.ToString());
        }

        /// <summary>Up to 1.25.5.0 the version file held the build number and a hash, like 7290-a654bcc2adfa27c4e020fc915a1a6343c3b4f921</summary>
        internal static int GetBuildNumber(string version)
        {
            return int.TryParse((version ?? string.Empty).Split('-')[0].Trim(), out int build) ? build : 0;
        }

        public bool IsInstallValid()
        {
            string exeFile = @"server\FXServer.exe";
            string exePath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, exeFile);

            return File.Exists(exePath);
        }

        public bool IsImportValid(string path)
        {
            string exeFile = @"server\FXServer.exe";
            string exePath = Path.Combine(path, exeFile);

            Error = $"The folder is missing {exeFile}";
            return File.Exists(exePath);
        }

        public string GetLocalBuild()
        {
            string versionPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "FiveM-version.txt");
            int build = File.Exists(versionPath) ? GetBuildNumber(File.ReadAllText(versionPath)) : 0;
            if (build > 0) { return build.ToString(); }

            Error = "Failed to get local build";
            return string.Empty;
        }

        public async Task<string> GetRemoteBuild()
        {
            try
            {
                // A newer build that was installed by hand is not replaced by the older recommended one
                return Math.Max((await GetRecommended()).Build, GetBuildNumber(GetLocalBuild())).ToString();
            }
            catch (Exception e)
            {
                Error = $"Failed to get remote build. {e.Message}";
                return string.Empty;
            }
        }
    }
}

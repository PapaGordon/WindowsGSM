using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.IO.Compression;
using Newtonsoft.Json.Linq;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Query;
using System;

namespace WindowsGSM.Plugins
{
    public class REDM
    {
        // - Plugin Details
        public Plugin Plugin = new Plugin
        {
            name = "WindowsGSM.RedM", // WindowsGSM.XXXX
            author = "ByBlackDeath",
            description = "WindowsGSM plugin for supporting Red Dead Redemption 2 Dedicated Server",
            version = "1.0.3",
            url = "https://github.com/IOxee/WindowsGSM.RedM", // Github repository link (Best practice)
            color = "#fa010c" // Color Hex
        };

        public static string GenerateShortUUID()
        {
            Guid guid = Guid.NewGuid();
            string shortUUID = guid.ToString("N").Substring(0, 8); 
            return shortUUID;
        }

        private string GetTxAdminPort(int serverId)
        {
            /*
                30120 + 10000 + 1 (serverId) = 40121
                30120 + 10000 + 2 (serverId) = 40122
            */
            return (int.Parse(Port) + txAdminPortIncrement + serverId).ToString(); 
        }


        // - Standard Constructor and properties
        public REDM(ServerConfig serverData)
        {
            _serverData = serverData;
            Additional = $"+set serverProfile \"{GenerateShortUUID()}\" +set txAdminVerbose true "; // I DO NOT ADD ANYTHING HERE OR DELETE THIS LINE
        }
        private readonly ServerConfig _serverData;
        public string Error, Notice;

        // - Game server Fixed variables
        public string StartPath => @"server\FXServer.exe"; // Game server start path
        public string FullName = "Red Dead Redemption 2 Server"; // Game server FullName
        public bool AllowsEmbedConsole = true;  // Does this server support output redirect?
        public int PortIncrements = 1; // This tells WindowsGSM how many ports should skip after installation
        public object QueryMethod = new FIVEM(); // Query method should be use on current server type. Accepted value: null or new A2S() or new FIVEM() or new UT3()


        // - Game server default values
        public string Port = "30120"; // Default port
        public int txAdminPortIncrement = 10000;
        public string QueryPort = "30120"; // Default query port
        public string Defaultmap = "redm-map-one"; // Default map name
        public string Maxplayers = "32"; // Default maxplayers
        public string Additional = "";
        ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


        public async void CreateServerCFG() {}

        public async Task<string> GetCacheDirectory()
        {
            string serverDataPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID);
            string[] directories = Directory.GetDirectories(serverDataPath);
            foreach (string directory in directories)
            {
                if (Directory.Exists(Path.Combine(directory, "cache")))
                {
                    return Path.Combine(directory, "cache");
                }
            }
            return null;
        }
        
        public async Task<Process> Start()
        {
            string cachePath = await GetCacheDirectory();
            if (cachePath != null) 
                if (Directory.Exists(cachePath))
                    Directory.Delete(cachePath, true);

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

            string serverDataPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID);
            if (!Directory.Exists(serverDataPath))
            {
                Error = $"Directory not found ({serverDataPath})";
                return null;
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
            await Task.Run(() =>
            {
                if (p.StartInfo.RedirectStandardInput)
                {
                    p.StandardInput.WriteLine("quit");
                }
                else
                {
                    Functions.ServerConsole.SendMessageToMainWindow(p.MainWindowHandle, "quit");
                }
            });
        }

        public async Task<Process> Install()
        {
            try
            {
                await InstallServer(await GetRecommended());
                Additional += $"+set txAdminPort {GetTxAdminPort(int.Parse(_serverData.ServerID))} +set txDataPath \"{Functions.ServerPath.GetServersServerFiles(_serverData.ServerID)}\"";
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
                await InstallServer(await GetRecommended());
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            return null;
        }

        // The list that the changelog of Cfx.re uses. RedM and FiveM share the same server.
        private const string VersionList = "https://changelogs-live.fivem.net/api/changelog/versions/win32/server";

        private static async Task<(int Build, string Url)> GetRecommended()
        {
            using (WebClient webClient = new WebClient())
            {
                var versions = JObject.Parse(await webClient.DownloadStringTaskAsync(VersionList));
                int build = GetBuildNumber((string)versions["recommended"]);
                string url = (string)versions["recommended_download"];
                if (build == 0 || url == null || !url.StartsWith("https://") || !url.EndsWith(".zip"))
                {
                    throw new InvalidDataException("The version list of Cfx.re has changed. No server build found.");
                }

                return (build, url);
            }
        }

        // Extracts to a second folder first, so a failed download never costs the installed server
        private async Task InstallServer((int Build, string Url) release)
        {
            string serverPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "server");
            string newPath = serverPath + "_new", oldPath = serverPath + "_old", zipPath = serverPath + "_new.zip";
            try
            {
                if (Directory.Exists(newPath)) { Directory.Delete(newPath, true); }
                using (WebClient webClient = new WebClient())
                {
                    await webClient.DownloadFileTaskAsync(release.Url, zipPath);
                }

                await Task.Run(() =>
                {
                    ZipFile.ExtractToDirectory(zipPath, newPath);
                    if (!File.Exists(Path.Combine(newPath, "FXServer.exe"))) { throw new IOException("The download contains no FXServer.exe. Nothing was changed."); }

                    if (Directory.Exists(serverPath))
                    {
                        if (Directory.Exists(oldPath)) { Directory.Delete(oldPath, true); }
                        Directory.Move(serverPath, oldPath);
                    }

                    try { Directory.Move(newPath, serverPath); }
                    catch
                    {
                        if (Directory.Exists(oldPath)) { Directory.Move(oldPath, serverPath); }
                        throw;
                    }

                    if (Directory.Exists(oldPath)) { Directory.Delete(oldPath, true); }
                });
            }
            finally
            {
                File.Delete(zipPath);
            }

            File.WriteAllText(Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "RedM-version.txt"), release.Build.ToString());
        }

        // Older versions of this plugin wrote the build number and a hash, like 7290-a654bcc2adfa27c4e020fc915a1a6343c3b4f921
        private static int GetBuildNumber(string version)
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
            string versionPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "RedM-version.txt");
            int build = File.Exists(versionPath) ? GetBuildNumber(File.ReadAllText(versionPath)) : 0;
            return build > 0 ? build.ToString() : string.Empty;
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

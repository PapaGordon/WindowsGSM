using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace WindowsGSM.GameServer
{
    class MCPE
    {
        private const string PharName = "PocketMine-MP.phar";

        private readonly Functions.ServerConfig _serverData;

        public string Error;
        public string Notice;
        public string WarnCommand = "say {message}"; // Tells the players about a planned restart

        public const string FullName = "Minecraft: Pocket Edition Server (PocketMine-MP)";
        public string StartPath = @"bin\php\php.exe";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public dynamic QueryMethod = new Query.UT3();

        public string Port = "19132";
        public string QueryPort = "19132";
        public string Defaultmap = "world";
        public string Maxplayers = "20";
        public string Additional = string.Empty;

        public MCPE(Functions.ServerConfig serverData)
        {
            _serverData = serverData;
        }

        public async void CreateServerCFG()
        {
            //Download server.properties
            string configPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "server.properties");
            if (await Functions.Github.DownloadGameServerConfig(configPath, FullName))
            {
                string configText = File.ReadAllText(configPath);
                configText = configText.Replace("{{hostname}}", _serverData.ServerName);
                configText = configText.Replace("{{rcon_password}}", _serverData.GetRCONPassword());
                configText = configText.Replace("{{port}}", _serverData.ServerPort);
                configText = configText.Replace("{{maxplayers}}", Maxplayers);
                File.WriteAllText(configPath, configText);
            }
        }

        public async Task<Process> Start()
        {
            string workingDir = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID);

            string phpPath = Path.Combine(workingDir, @"bin\php\php.exe");
            if (!File.Exists(phpPath))
            {
                Error = $"php.exe not found ({phpPath})";
                return null;
            }

            string PMMPPath = Path.Combine(workingDir, "PocketMine-MP.phar");
            if (!File.Exists(PMMPPath))
            {
                Error = $"PocketMine-MP.phar not found ({PMMPPath})";
                return null;
            }

            string serverConfigPath = Path.Combine(workingDir, "server.properties");
            if (!File.Exists(serverConfigPath))
            {
                Error = $"server.properties not found ({serverConfigPath})";
                return null;
            }

            Process p;
            if (!AllowsEmbedConsole)
            {
                p = new Process
                {
                    StartInfo =
                    {
                        WorkingDirectory = workingDir,
                        FileName = phpPath,
                        Arguments = $@"-c bin\php {PharName} --no-wizard {_serverData.ServerParam}".TrimEnd(),
                        WindowStyle = ProcessWindowStyle.Minimized,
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
                        WorkingDirectory = workingDir,
                        FileName = phpPath,
                        Arguments = $@"-c bin\php {PharName} --no-wizard --disable-ansi {_serverData.ServerParam}".TrimEnd(),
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
            await Task.Run(() => Functions.ServerStop.SendCommand(p, "stop"));
        }

        public async Task<Process> Install()
        {
            try
            {
                var release = await GetRelease();
                await InstallPhp(release);
                await Functions.Download.ToFile(release.Url, Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, PharName), IsPhar);
            }
            catch (Exception e)
            {
                Error = $"Failed to download PocketMine-MP. {e.Message}";
            }

            return null;
        }

        public async Task<Process> Update()
        {
            try
            {
                var release = await GetRelease();
                // The new version may need a newer PHP, and the old one runs with that as well
                if (await Task.Run(() => GetPhpVersion()) != release.Php) { await InstallPhp(release); }
                await Functions.Download.ToFile(release.Url, Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, PharName), IsPhar);
            }
            catch (Exception e)
            {
                Error = $"Failed to update {PharName}. The installed file was kept. {e.Message}";
            }

            return null;
        }

        // Every .phar file carries this PHP instruction in front of its content. A web page in place of the file does not.
        private static readonly Func<string, string> IsPhar = Functions.Download.StartsLike("__HALT_COMPILER();", $"The download is not a {PharName} program file.");

        private sealed class Release
        {
            internal string Build, Url, Php, PhpUrl;
        }

        private static async Task<Release> GetRelease()
        {
            return ReadRelease(await Functions.Download.GetText("https://github.com/pmmp/PocketMine-MP/releases/latest/download/build_info.json"));
        }

        /// <summary>Every release of PocketMine-MP comes with a build_info.json that names its files and the PHP version it needs</summary>
        private static Release ReadRelease(string buildInfo)
        {
            var info = JObject.Parse(buildInfo);
            string php = (string)info["php_version"], url = (string)info["download_url"], phpPage = (string)info["php_download_url"];
            string major = ((string)info["base_version"] ?? string.Empty).Split('.')[0];
            if (string.IsNullOrEmpty(php) || !IsFromPocketMine(url) || !IsFromPocketMine(phpPage) || !phpPage.Contains("/releases/tag/"))
            {
                throw new InvalidDataException("The release information of PocketMine-MP has changed.");
            }

            return new Release
            {
                Build = (string)info["build"],
                Url = url,
                Php = php,
                PhpUrl = $"{phpPage.Replace("/releases/tag/", "/releases/download/")}/PHP-{php}-Windows-x64-PM{major}.zip"
            };
        }

        private static bool IsFromPocketMine(string url) => url != null && url.StartsWith("https://github.com/pmmp/", StringComparison.Ordinal);

        private async Task InstallPhp(Release release)
        {
            string updatePath = Functions.ServerPath.GetServers(_serverData.ServerID, "__update");
            string zipPath = Functions.ServerPath.GetServers(_serverData.ServerID, "__update.zip");
            try
            {
                if (Directory.Exists(updatePath)) { Directory.Delete(updatePath, true); }
                await Functions.Download.ToFile(release.PhpUrl, zipPath);
                bool iniSetAside = await Task.Run(() =>
                {
                    ZipFile.ExtractToDirectory(zipPath, updatePath);
                    if (!File.Exists(Path.Combine(updatePath, StartPath))) { throw new IOException("The download contains no php.exe. Nothing was changed."); }

                    // PHP comes as a whole folder with its own php.ini. One that was edited by hand must not be lost with it.
                    string iniPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, Path.Combine(Path.GetDirectoryName(StartPath), "php.ini"));
                    byte[] previousIni = File.Exists(iniPath) ? File.ReadAllBytes(iniPath) : null;
                    Functions.DirectoryManagement.ReplaceContent(updatePath, Functions.ServerPath.GetServersServerFiles(_serverData.ServerID));
                    return Functions.DirectoryManagement.KeepPrevious(iniPath, previousIni);
                });
                if (iniSetAside)
                {
                    Notice = "The new PHP came with its own php.ini. Your previous one lies next to it as php.ini.before-wgsm.";
                }
            }
            finally
            {
                File.Delete(zipPath);
            }
        }

        /// <summary>Major and minor version of the installed PHP, like 8.2</summary>
        private string GetPhpVersion()
        {
            try
            {
                using (var php = Process.Start(new ProcessStartInfo(Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, StartPath), "-n -r \"echo PHP_MAJOR_VERSION.'.'.PHP_MINOR_VERSION;\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                }))
                {
                    return php.StandardOutput.ReadToEnd().Trim();
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        public bool IsInstallValid()
        {
            string PHPPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, @"bin\php\php.exe");
            string PMMPPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, "PocketMine-MP.phar");
            return File.Exists(PHPPath) && File.Exists(PMMPPath);
        }

        public bool IsImportValid(string path)
        {
            string PMMPFile = "PocketMine-MP.phar";
            string PMMPPath = Path.Combine(path, PMMPFile);

            Error = $"The folder is missing {PMMPFile}";
            return File.Exists(PMMPPath);
        }

        public string GetLocalBuild()
        {
            string PMMPFile = "PocketMine-MP.phar";
            string PMMPPath = Functions.ServerPath.GetServersServerFiles(_serverData.ServerID, PMMPFile);

            if (!File.Exists(PMMPPath))
            {
                Error = $"{PMMPFile} is missing.";
                return string.Empty;
            }

            string build = ReadBuild(PMMPPath);
            if (build == string.Empty) { Error = $"Failed to get local build"; }
            return build;
        }

        /// <summary>The build number stands in the information that PHP keeps at the beginning of a .phar file</summary>
        internal static string ReadBuild(string pharPath)
        {
            var bytes = new byte[1024 * 1024];
            using (var stream = new FileStream(pharPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int length = stream.ReadAtLeast(bytes, bytes.Length, false);
                return Regex.Match(Encoding.Latin1.GetString(bytes, 0, length), "s:5:\"build\";i:(\\d+);").Groups[1].Value;
            }
        }

        public async Task<string> GetRemoteBuild()
        {
            try
            {
                return (await GetRelease()).Build;
            }
            catch (Exception e)
            {
                Error = $"Failed to get remote build. {e.Message}";
                return string.Empty;
            }
        }
    }
}

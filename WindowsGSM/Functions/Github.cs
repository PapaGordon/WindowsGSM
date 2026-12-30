using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    //Link: https://github.com/WindowsGSM/Game-Server-Configs

    public static class Github
    {
        // Where the templates come from. The tests point this at their own server.
        public static string TemplateSource = "https://github.com/WindowsGSM/Game-Server-Configs/raw/master";

        public static async Task<bool> DownloadGameServerConfig(string filePath, string gameFullName)
        {
            return await DownloadGameServerConfig(filePath, gameFullName, new List<(string, string)>());
        }

        // config from https://github.com/WindowsGSM/Game-Server-Configs/, serverGame is the FullName
        public static async Task<bool> DownloadGameServerConfig(string configPath, string serverGame, List<(string, string)> replaceValues)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(configPath));

            try
            {
                // an existing file stays if the download fails
                await Download.ToFile($"{TemplateSource}/{serverGame.Replace(":", "")}/{Path.GetFileName(configPath)}", configPath);

                // Without replace values the file stays as loaded: some games load a ZIP this way,
                // and reading that as text and writing it back breaks it.
                if (replaceValues != null && replaceValues.Count > 0)
                {
                    string configText = File.ReadAllText(configPath);
                    replaceValues.ForEach(x => configText = configText.Replace(x.Item1, x.Item2));
                    File.WriteAllText(configPath, configText);
                }
            }
            catch
            {
                return false;
            }

            return File.Exists(configPath);
        }
    }
}

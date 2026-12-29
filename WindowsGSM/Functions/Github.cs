using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    //Link: https://github.com/WindowsGSM/Game-Server-Configs

    public static class Github
    {
        // Old function
        // Where the templates come from. The tests point this at a server of their own.
        public static string TemplateSource = "https://github.com/WindowsGSM/Game-Server-Configs/raw/master";

        public static async Task<bool> DownloadGameServerConfig(string filePath, string gameFullName)
        {
            return await DownloadGameServerConfig(filePath, gameFullName, new List<(string, string)>());
        }

        // New function
        /// <summary>
        /// Download the config from https://github.com/WindowsGSM/Game-Server-Configs/
        /// </summary>
        /// <param name="configPath">Local config location</param>
        /// <param name="serverGame">Server Game FullName</param>
        /// <param name="replaceValues">Replace Values</param>
        /// <returns></returns>
        public static async Task<bool> DownloadGameServerConfig(string configPath, string serverGame, List<(string, string)> replaceValues)
        {
            // Create Directory for the config file
            Directory.CreateDirectory(Path.GetDirectoryName(configPath));

            try
            {
                // Download config file from github. An existing file stays if that fails.
                await Download.ToFile($"{TemplateSource}/{serverGame.Replace(":", "")}/{Path.GetFileName(configPath)}", configPath);

                // Replace values. Without any the file stays as it was loaded: some games load a ZIP this way,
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

using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace WindowsGSM.GameServer.Addon
{
    class SourceMod
    {
        // The current stable branches, see https://www.sourcemod.net/downloads.php?branch=stable
        private const string Version = "1.12";

        public static async Task Install(string serverId, string modFolder)
        {
            string path = ServerPath.GetServersServerFiles(serverId, modFolder);

            // MetaMod first: with SourceMod alone in the folder the addon would count as installed
            await InstallLatest($"https://mms.alliedmods.net/mmsdrop/{Version}/", "mmsource-latest-windows", path);
            await InstallLatest($"https://sm.alliedmods.net/smdrop/{Version}/", "sourcemod-latest-windows", path);
        }

        /// <summary>The "latest" file holds the name of the newest ZIP file</summary>
        internal static async Task InstallLatest(string folderUrl, string latest, string path)
        {
            string fileName = (await Download.GetText(folderUrl + latest)).Trim();
            await InstallAddons.DownloadAndExtract(folderUrl + fileName, path);
        }
    }
}

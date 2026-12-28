using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    class InstallAddons
    {
        public static bool? IsAMXModXAndMetaModPExists(Functions.ServerTable server)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game);
            if (!(gameServer is GameServer.Engine.GoldSource))
            {
                // Game Type not supported
                return null;
            }

            string MMPath = Functions.ServerPath.GetServersServerFiles(server.ID, gameServer.Game, "addons\\metamod\\dlls\\metamod.dll");
            return File.Exists(MMPath);
        }

        public static async Task AMXModXAndMetaModP(Functions.ServerTable server)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game);
            await GameServer.Addon.AMXModX.Install(server.ID, (string)gameServer.Game);
        }

        public static bool? IsSourceModAndMetaModExists(Functions.ServerTable server)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game);
            if (!(gameServer is GameServer.Engine.Source))
            {
                // Game Type not supported
                return null;
            }

            string SMPath = Functions.ServerPath.GetServersServerFiles(server.ID, gameServer.Game, "addons\\sourcemod");
            return Directory.Exists(SMPath);
        }

        public static async Task SourceModAndMetaMod(Functions.ServerTable server)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game);
            await GameServer.Addon.SourceMod.Install(server.ID, (string)gameServer.Game);
        }

        public static bool? IsOxideModExists(Functions.ServerTable server)
        {
            if (server.Game != GameServer.RUST.FullName)
            {
                // Game Type not supported
                return null;
            }

            return File.Exists(Functions.ServerPath.GetServersServerFiles(server.ID, "RustDedicated_Data", "Managed", "Oxide.Core.dll"));
        }

        public static async Task OxideMod(Functions.ServerTable server)
        {
            await DownloadAndExtract("https://github.com/OxideMod/Oxide.Rust/releases/latest/download/Oxide.Rust.zip", Functions.ServerPath.GetServersServerFiles(server.ID));
        }

        /// <summary>Existing files are replaced. Everything that goes wrong is reported, nothing is called installed that isn't.</summary>
        internal static async Task DownloadAndExtract(string url, string folder)
        {
            string zipPath = Path.Combine(folder, "__addon.zip");
            try
            {
                await Download.ToFile(url, zipPath);
                await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, folder, true));
            }
            finally
            {
                File.Delete(zipPath);
            }
        }
    }
}

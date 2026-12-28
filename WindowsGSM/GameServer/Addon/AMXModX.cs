using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace WindowsGSM.GameServer.Addon
{
    class AMXModX
    {
        public static async Task Install(string serverId, string modFolder)
        {
            string path = Functions.ServerPath.GetServersServerFiles(serverId, modFolder);

            // Install AMX MOD X
            await SourceMod.InstallLatest("https://www.amxmodx.org/amxxdrop/1.10/", "amxmodx-latest-base-windows", path);

            // Install MetaMod-P
            string MMDllPath = Path.Combine(path, "addons", "metamod", "dlls");
            Directory.CreateDirectory(MMDllPath);
            const string version = "1.21p37";
            await Functions.InstallAddons.DownloadAndExtract($"https://downloads.sourceforge.net/project/metamod-p/Metamod-P%20Binaries/{version}/metamod-p-{version}-windows.zip", MMDllPath);

            // Edit liblist.gam
            string liblistPath = Path.Combine(path, "liblist.gam");
            File.WriteAllText(liblistPath, Regex.Replace(File.ReadAllText(liblistPath), "gamedll.\".*?\"", @"gamedll ""addons\metamod\dlls\metamod.dll"""));

            // Create plugins.ini
            File.WriteAllText(Path.Combine(path, "addons", "metamod", "plugins.ini"), "win32 addons/amxmodx/dlls/amxmodx_mm.dll");
        }
    }
}

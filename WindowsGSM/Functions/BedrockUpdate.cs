// Made by PapaGordon
using System.IO;

namespace WindowsGSM.Functions
{
    /// <summary>Puts a downloaded Minecraft: Bedrock Edition server over an installed one</summary>
    public static class BedrockUpdate
    {
        // What belongs to the admin. An update leaves these as they are and only adds what is missing.
        public static readonly string[] Kept =
        {
            "server.properties", "allowlist.json", "whitelist.json", "permissions.json", "config", "worlds", "world_templates",
            "development_behavior_packs", "development_resource_packs", "development_skin_packs"
        };

        // The packs of the game are replaced one by one. Packs the admin added are not in the download and stay.
        public static readonly string[] PackFolders = { "behavior_packs", "resource_packs" };

        /// <summary>
        /// Everything else comes from the download, so a file that a later version of the game adds arrives as well.
        /// All at once or nothing: if a file can't be replaced, the server is put back as it was.
        /// </summary>
        public static void Apply(string downloaded, string serverFiles)
        {
            if (!File.Exists(Path.Combine(downloaded, "bedrock_server.exe")))
            {
                throw new IOException("The download contains no bedrock_server.exe. The installed server was not changed.");
            }

            DirectoryManagement.ReplaceContent(downloaded, serverFiles, null, PackFolders, Kept);
        }
    }
}

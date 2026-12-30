// Made by PapaGordon
using System.IO;

namespace WindowsGSM.Functions
{
    // puts a downloaded Bedrock server over an installed one
    public static class BedrockUpdate
    {
        // The admin's files. An update leaves them alone and only adds what's missing.
        public static readonly string[] Kept =
        {
            "server.properties", "allowlist.json", "whitelist.json", "permissions.json", "config", "worlds", "world_templates",
            "development_behavior_packs", "development_resource_packs", "development_skin_packs"
        };

        // Game packs are replaced one by one. Packs the admin added aren't in the download and stay.
        public static readonly string[] PackFolders = { "behavior_packs", "resource_packs" };

        // Everything else comes from the download, so files a later game version adds arrive too.
        // All or nothing: if a file can't be replaced the server is put back as it was.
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

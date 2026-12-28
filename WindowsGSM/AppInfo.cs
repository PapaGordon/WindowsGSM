// Made by PapaGordon
namespace WindowsGSM
{
    /// <summary>
    /// Name and links shown in the app. A new name only has to be entered here.
    /// The EXE name, folders, registry path, scheduled task and plugin namespace stay "WindowsGSM",
    /// because running servers, saved settings and plugins depend on them.
    /// </summary>
    public static class AppInfo
    {
        // Full name: title bar, About, file properties, Discord messages
        public const string Name = "WindowsGSM Evolved";

        // Short name inside sentences, for example "Start WindowsGSM on Login"
        public const string ShortName = "WindowsGSM";

        public const string Website = "https://mefriendos.de/windowsgsm/";
        public const string Discord = "https://discord.gg/vNJPTWY3UW";
        public const string Repository = "https://github.com/PapaGordon/WindowsGSM-Evolved";
        public const string Documentation = Repository + "/blob/main/docs/README.md";
        public const string Issues = Repository + "/issues";
        public const string Releases = Repository + "/releases";

        // Where this program comes from
        public const string OriginalRepository = "https://github.com/WindowsGSM/WindowsGSM";
        public const string ParentRepository = "https://github.com/Raziel7893/WindowsGSM";

        // Pictures for Discord messages are loaded by Discord, so they need a public address
        public const string ImageBaseUrl = "https://raw.githubusercontent.com/PapaGordon/WindowsGSM-Evolved/main/WindowsGSM/";
        public const string LogoUrl = ImageBaseUrl + "Images/WindowsGSM.png";
    }
}

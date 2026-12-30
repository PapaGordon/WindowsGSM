// Made by PapaGordon
namespace WindowsGSM
{
    // Name and links shown in the app. New name? Only here.
    // EXE, folders, registry path, scheduled task and plugin namespace stay "WindowsGSM",
    // running servers, saved settings and plugins depend on that.
    public static class AppInfo
    {
        // title bar, About, file properties, Discord messages
        public const string Name = "WindowsGSM Evolved";

        // inside sentences, e.g. "Start WindowsGSM on Login"
        public const string ShortName = "WindowsGSM";

        public const string Website = "https://mefriendos.de/windowsgsm/";
        public const string Discord = "https://discord.gg/vNJPTWY3UW";
        public const string Repository = "https://github.com/PapaGordon/WindowsGSM-Evolved";
        public const string Documentation = Repository + "/blob/main/docs/README.md";
        public const string Issues = Repository + "/issues";
        public const string Releases = Repository + "/releases";

        // the original
        public const string OriginalRepository = "https://github.com/WindowsGSM/WindowsGSM";
        public const string ParentRepository = "https://github.com/Raziel7893/WindowsGSM";

        // Discord loads the pictures itself, so they need a public address
        public const string ImageBaseUrl = "https://raw.githubusercontent.com/PapaGordon/WindowsGSM-Evolved/main/WindowsGSM/";
        public const string LogoUrl = ImageBaseUrl + "Images/WindowsGSM.png";
    }
}

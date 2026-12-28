// Made by PapaGordon
// Checks small helpers with real files and a local query server: settings file, plugin import, game updates, processor selection, player list.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using WindowsGSM;
using WindowsGSM.Functions;
using WindowsGSM.Functions.CPU;
using WindowsGSM.GameServer.Query;

namespace System.Windows
{
    // Only what ServerConfig needs to compile
    class Application { public static Application Current; public object MainWindow; }
}

namespace WindowsGSM
{
    class MainWindow
    {
        public const int MAX_SERVER = 100;
        public static readonly string WGSM_PATH = Path.Combine(Path.GetTempPath(), "wgsm-helper-checks-" + Guid.NewGuid().ToString("N"));
        public Grid ServerGrid = new Grid();
        public class Grid { public List<object> Items = new List<object>(); }
    }
}

static class HelperChecks
{
    static readonly string Root = MainWindow.WGSM_PATH;
    static int failed;

    static int Main()
    {
        Directory.CreateDirectory(Root);
        try
        {
            Run("Settings: with, without and with half quotes", SettingsQuotes);
            Run("Settings: saving changes one line and keeps the rest", SettingsSave);
            Run("Settings: a new setting is added", SettingsAdd);
            Run("Plugin ZIP from a release page", PluginRelease);
            Run("Plugin ZIP with only the plugin folder", PluginPlain);
            Run("ZIP without a plugin", PluginNone);
            Run("Plugin ZIP can't write outside its folder", PluginOutside);
            Run("Game update replaces the program and keeps worlds", UpdateKeeps);
            Run("Game update that fails halfway changes nothing", UpdateFails);
            Run("Players column: running, stopped, no answer", PlayersColumn);
            Run("Processor selection keeps the last bits", Processors);
            Run("Player list with challenge", () => Players(1));
            Run("Player list without challenge", () => Players(0));
            Run("Player list from a server that only sends challenges", () => Players(9));
        }
        finally
        {
            Directory.Delete(Root, true);
        }

        Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
        return failed == 0 ? 0 : 1;
    }

    static void Run(string name, Action check)
    {
        try { check(); Console.WriteLine("PASS " + name); }
        catch (Exception e) { failed++; Console.WriteLine($"FAIL {name}: {e.Message}"); }
    }

    // ---- Settings ----
    static string Config(int id, params string[] lines)
    {
        string file = ServerPath.GetServersConfigs(id.ToString(), "WindowsGSM.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllLines(file, lines);
        return file;
    }

    static void SettingsQuotes()
    {
        Config(1, "servergame=\"Valheim\"", "servername=My \"best\" server", "serverip=", "serverport=\"", "serverparam=\"-name \"A B\"\"", "nonsense");
        Equal("Valheim", ServerConfig.GetSetting("1", "servergame"));
        Equal("", ServerConfig.GetSetting("1", "serverip"));
        Equal("", ServerConfig.GetSetting("1", "serverport"));
        Equal("-name \"A B\"", ServerConfig.GetSetting("1", "serverparam"));
        var config = new ServerConfig("1");
        Equal("Valheim", config.ServerGame);
        Equal("My \"best\" server", config.ServerName);
        Equal("-name \"A B\"", config.ServerParam);
    }

    static void SettingsSave()
    {
        string file = Config(2, "// note", "servergame=\"Valheim\"", "servername=\"Old\"", "serverparam=\"a=b\"");
        ServerConfig.SetSetting("2", "servername", "New = \"x\"");
        Equal("// note|servergame=\"Valheim\"|servername=\"New = \"x\"\"|serverparam=\"a=b\"", string.Join("|", File.ReadAllLines(file)));
        Equal("New = \"x\"", ServerConfig.GetSetting("2", "servername"));
        Equal(1, Directory.GetFiles(Path.GetDirectoryName(file)).Length);
    }

    static void SettingsAdd()
    {
        string file = Config(3, "servergame=\"Valheim\"");
        ServerConfig.SetSetting("3", "stoptimeout", "60");
        Equal("servergame=\"Valheim\"|stoptimeout=\"60\"", string.Join("|", File.ReadAllLines(file)));
    }

    // ---- Plugins ----
    static string Unpack(string name, int expected, params string[] entries)
    {
        string zip = Path.Combine(Root, name + ".zip"), folder = Path.Combine(Root, name, "plugins");
        Directory.CreateDirectory(folder);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (string entry in entries)
            {
                var created = archive.CreateEntry(entry);
                if (!entry.EndsWith("/")) { using (var writer = new StreamWriter(created.Open())) writer.Write(entry); }
            }
        }

        Equal(expected, PluginPackage.Unpack(zip, folder));
        return string.Join("|", Directory.GetFiles(Path.Combine(Root, name), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal));
    }

    static void PluginRelease() => Equal("Game.cs/Game.cs|Game.cs/Game.png",
        Unpack("release", 2, "WindowsGSM.Game-1.0/", "WindowsGSM.Game-1.0/README.md", "WindowsGSM.Game-1.0/Game.cs/", "WindowsGSM.Game-1.0/Game.cs/Game.cs", "WindowsGSM.Game-1.0/Game.cs/Game.png"));

    static void PluginPlain() => Equal("Game.cs/Game.cs", Unpack("plain", 1, "Game.cs/Game.cs"));

    static void PluginNone() => Equal("", Unpack("none", 0, "Game.cs", "docs/README.md"));

    static void PluginOutside() => Equal("Game.cs/evil.txt", Unpack("outside", 1, "Game.cs/../../evil.txt"));

    // ---- Game updates ----
    static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, text);
    }

    static string Tree(string folder) => string.Join("|", Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/') + ":" + File.ReadAllText(f)).OrderBy(f => f, StringComparer.Ordinal));

    static (string Prepared, string Target) Update(string name)
    {
        string prepared = Path.Combine(Root, name, "__update"), target = Path.Combine(Root, name, "serverfiles");
        Write(Path.Combine(target, "Server.exe"), "1"); Write(Path.Combine(target, "Lib", "old.dll"), "1"); Write(Path.Combine(target, "data", "world.db"), "world");
        Write(Path.Combine(prepared, "Server.exe"), "2"); Write(Path.Combine(prepared, "Lib", "new.dll"), "2"); Write(Path.Combine(prepared, "added.txt"), "2");
        return (prepared, target);
    }

    static void UpdateKeeps()
    {
        var (prepared, target) = Update("update");
        DirectoryManagement.ReplaceContent(prepared, target);
        Equal("Lib/new.dll:2|Server.exe:2|added.txt:2|data/world.db:world", Tree(target));
        Equal(1, Directory.GetFileSystemEntries(Path.Combine(Root, "update")).Length);
    }

    static void UpdateFails()
    {
        var (prepared, target) = Update("fails");
        string before = Tree(target);
        // An open file on Windows, a folder that can't be moved elsewhere
        FileStream open = OperatingSystem.IsWindows() ? File.Open(Path.Combine(target, "Server.exe"), FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        if (open == null) File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        bool refused = false;
        try { DirectoryManagement.ReplaceContent(prepared, target); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { refused = true; }
        open?.Dispose();
        if (open == null) File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (!refused && !OperatingSystem.IsWindows() && Environment.UserName == "root") { Console.WriteLine("     (as root nothing is refused, checked on Windows)"); return; }
        Equal(true, refused);
        Equal(before, Tree(target));
    }

    // ---- Server list ----
    static void PlayersColumn()
    {
        var row = new ServerTable { Status = "Started", Maxplayers = "2/40" };
        Equal("2 / 40", row.PlayersText);
        row.Maxplayers = "40";
        Equal("– / 40", row.PlayersText);
        row.Status = "Not responding"; row.Maxplayers = "3/40";
        Equal("– / 40", row.PlayersText);
        row.Status = "Stopped";
        Equal("0 / 40", row.PlayersText);
        row.Status = "Crashed"; row.Maxplayers = "3/40";
        Equal("0 / 40", row.PlayersText);
        row.Maxplayers = "";
        Equal("", row.PlayersText);
    }

    // ---- Processors ----
    static void Processors()
    {
        int count = Environment.ProcessorCount;
        string last = new string('0', count - 1) + "1";
        Equal(last, Affinity.GetAffinityValidatedString("111" + last));
        Equal((IntPtr)1, Affinity.GetAffinityIntPtr("111" + last));
        Equal(new string('1', count), Affinity.GetAffinityValidatedString(""));
        Equal(new string('1', count), Affinity.GetAffinityValidatedString(new string('0', count)));
    }

    // ---- Player list ----
    static void Players(int challenges)
    {
        using (var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        {
            byte[] token = { 1, 2, 3, 4 };
            var asked = new List<string>();
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    var request = await server.ReceiveAsync();
                    asked.Add(Convert.ToHexString(request.Buffer));
                    byte[] answer = asked.Count <= challenges
                        ? new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x41 }.Concat(token).ToArray()
                        : new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x44, 1, 0 }.Concat(Encoding.UTF8.GetBytes("Alex\0")).Concat(BitConverter.GetBytes(7)).Concat(BitConverter.GetBytes(61.5f)).ToArray();
                    await server.SendAsync(answer, answer.Length, request.RemoteEndPoint);
                }
            });

            var query = new A2S();
            query.SetAddressPort("127.0.0.1", ((IPEndPoint)server.Client.LocalEndPoint).Port, 2);
            var players = query.GetPlayersData().Result;
            Equal("FFFFFFFF55FFFFFFFF", asked[0]);
            if (challenges > 1) { Equal(true, players == null); return; }
            if (challenges == 1) Equal("FFFFFFFF5501020304", asked[1]);
            Equal(1, players.Count);
            Equal("Alex", players[0].Name);
        }
    }

    static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}");
    }
}

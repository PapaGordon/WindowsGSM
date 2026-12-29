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

    static int Main(string[] args)
    {
        // "raknet <address> <port>" asks a server that really runs. The real server tests call it with PocketMine-MP.
        if (args.Length == 3 && args[0] == "raknet")
        {
            var live = new RakNet();
            live.SetAddressPort(args[1], int.Parse(args[2]), 5);
            string players = live.GetPlayersAndMaxPlayers().Result;
            Console.WriteLine("RakNet answer: " + (players ?? "none"));
            return players == null ? 1 : 0;
        }

        Directory.CreateDirectory(Root);
        try
        {
            Run("Settings: with, without and with half quotes", SettingsQuotes);
            Run("Settings: saving changes one line and keeps the rest", SettingsSave);
            Run("Settings: a new setting is added", SettingsAdd);
            Run("Settings: spaces around the equals sign and capitals, as after editing by hand", SettingsSpaces);
            Run("New server: an ID with leftover files or backups is not given out again", FreeIds);
            Run("Settings: a locked file is read, not damaged and written after a moment", SettingsLocked);
            Run("Delete: completely or not at all", DeleteAll);
            Run("Download: complete, cut off, refused", Downloads);
            Run("Log: last lines, only from this start", LogLines);
            // Would replace the task of a real installation
            if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") Run("Start with Windows: task without a time limit", StartWithWindows);
            Run("Java: newest version first", JavaVersions);
            Run("Players column: Minecraft Bedrock", Bedrock);
            Run("Ports: a new server gets free ones", Ports);
            Run("New server: scheduled restart is off and prefilled with every eight hours, an existing server keeps its own", () =>
            {
                var fresh = new ServerConfig("71");
                fresh.SetDefaultSwitches();
                Equal(false, fresh.RestartCrontab);
                Equal("0 */8 * * *", fresh.CrontabFormat);
                Config(72, "servergame=\"Valheim\"", "restartcrontab=\"1\"", "crontabformat=\"0 6 * * *\"");
                var existing = new ServerConfig("72");
                Equal(true, existing.RestartCrontab);
                Equal("0 6 * * *", existing.CrontabFormat);
                Config(73, "servergame=\"Valheim\"", "restartcrontab=\"1\"");
                Equal(null, new ServerConfig("73").CrontabFormat);
            });
            Run("Players column: the number in the keywords counts for Mordhau", Keywords);
            Run("Plugin ZIP from a release page", PluginRelease);
            Run("Plugin ZIP with only the plugin folder", PluginPlain);
            Run("ZIP without a plugin", PluginNone);
            Run("Plugin ZIP keeps the folders inside the plugin", PluginFolders);
            Run("Plugin ZIP can't write outside its folder", PluginOutside);
            Run("Game update replaces the program and keeps worlds", UpdateKeeps);
            Run("Game update keeps own files in a folder that the game shares with the admin", UpdateMerges);
            Run("Game update that fails halfway changes nothing", UpdateFails);
            Run("Bedrock update keeps packs, settings and worlds of the admin and takes everything else", BedrockKeeps);
            Run("Bedrock update that fails halfway changes nothing", BedrockFails);
            Run("Import keeps port, slots, map and name of the server", ImportKeeps);
            Run("Query port of games that decide it themselves", QueryPortOfTheGame);
            Run("Players column: running, stopped, no answer", PlayersColumn);
            Run("Steam files for a server that comes without them or with a set that does not fit", SteamFiles);
            Run("A game whose server is no longer delivered is not offered for a new server", () =>
            {
                Equal(true, RetiredGames.Contains("Risk of Rain 2 Dedicated Server"));
                Equal(true, RetiredGames.Contains(" Risk of Rain 2 Dedicated Server "));
                Equal(false, RetiredGames.Contains("Rust Dedicated Server"));
                Equal(false, RetiredGames.Contains(null));
            });
            Run("Warnings: 15, 5 and 1 minute before a restart, each once", WarningTimes);
            Run("Warnings: a late start leaves out what is over", WarningLate);
            Run("Warnings: own times, and what is refused", WarningOwnTimes);
            Run("Warnings: text, own text and own command", WarningText);
            Run("Players online: known, empty, unknown", PlayersOnline);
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

    static void SettingsSpaces()
    {
        string file = Config(4, "  // servername = \"Comment\"", "ServerGame = \"Valheim\"", "  servername =  \" My server \"", "serverport= 2456", "stoptimeout =");
        var config = new ServerConfig("4");
        Equal("Valheim", config.ServerGame);
        Equal(" My server ", config.ServerName);
        Equal("2456", config.ServerPort);
        Equal("2456", ServerConfig.GetSetting("4", "serverport"));
        ServerConfig.SetSetting("4", "servername", "New");
        ServerConfig.SetSetting("4", "stoptimeout", "90");
        // The line is replaced, no second one with the same name is added
        Equal("  // servername = \"Comment\"|ServerGame = \"Valheim\"|servername=\"New\"|serverport= 2456|stoptimeout=\"90\"", string.Join("|", File.ReadAllLines(file)));
    }

    class NamesPort { public string GetQueryPort() { return " 27015 "; } }
    class NamesNothing { public string GetQueryPort() { return null; } }
    class Throws { public string GetQueryPort() { throw new InvalidOperationException(); } }

    static void QueryPortOfTheGame()
    {
        // A game class or plugin without the method keeps the port from Edit config
        Equal("27016", QueryPorts.InUse(new object(), "27016"));
        Equal("27016", QueryPorts.InUse(null, "27016"));
        Equal("27015", QueryPorts.InUse(new NamesPort(), "27016"));
        Equal("27016", QueryPorts.InUse(new NamesNothing(), "27016"));
        Equal("27016", QueryPorts.InUse(new Throws(), "27016"));

        // Rust: never the game port
        Equal("28016", QueryPorts.Rust("28015", "28015", "+rcon.port \"28015\" +server.seed 1"));
        Equal("28016", QueryPorts.Rust("28015", "", ""));
        Equal("28020", QueryPorts.Rust("28015", "28020", null));
        Equal("28099", QueryPorts.Rust("28015", "28016", "+server.tickrate 10 +server.queryport 28099"));
        Equal("28099", QueryPorts.Rust("28015", "28015", "-server.queryport \"28099\""));
        Equal("abc", QueryPorts.Rust("x", "abc", ""));

        // Reign of Kings: the port for Steam from its settings file
        Equal("27030", QueryPorts.FromSetting("# -- Server --\r\nportNumber = '7350'\r\n  steamAuthPort = '27030'   # The port\r\n", "steamAuthPort"));
        Equal(null, QueryPorts.FromSetting("#steamAuthPort = '27030'\r\nsteamAuthPort = ''\r\n", "steamAuthPort"));
        Equal(null, QueryPorts.FromSetting(null, "steamAuthPort"));

        // Blackwake: "sport" is the port for Steam, "port" the game port
        Equal("27015", QueryPorts.FromSetting("serverName=Test\nuseIp=\nport=25001\nsport=27015\n//restart hour\nrestartHour=00\n", "sport"));
        Equal("25001", QueryPorts.FromSetting("serverName=Test\nsport=27015\nport=25001\n", "port"));
    }

    static void ImportKeeps()
    {
        string file = Path.Combine(Root, "import", "server.properties");
        Write(file, "#Minecraft server properties\r\nserver-port=25570\r\nenable-query=false\r\nquery.port=25565\r\n max-players : 50 \r\nmotd=A = B\r\nlevel-name=\r\n");
        var found = ImportedSettings.FromProperties(file, "server-port", "query.port", "max-players", "enable-query");
        Equal("25570|50|False", found[ImportedSettings.Port] + "|" + found[ImportedSettings.MaxPlayers] + "|" + found.ContainsKey(ImportedSettings.QueryPort));
        Equal(0, ImportedSettings.FromProperties(Path.Combine(Root, "import", "missing.properties"), "server-port", "query.port", "max-players").Count);

        Func<ImportedSettings.Result> fresh = () => new ImportedSettings.Result { Name = "Evolved - Server #3", Port = "25566", QueryPort = "25566", MaxPlayers = "20", Map = "world" };
        Func<ImportedSettings.Result, string> text = r => $"{r.Name}|{r.Port}|{r.QueryPort}|{r.MaxPlayers}|{r.Map}|{string.Join(" / ", r.Notes)}";
        var used = new HashSet<int> { 25565 };

        // A query port that was switched off does not count: the server keeps the distance of a new one
        Equal("Evolved - Server #3|25570|25570|50|world|Taken from the files of this server: port 25570, 50 slots.",
            text(ImportedSettings.Combine(found, fresh(), false, used)));

        // A query port that was switched on is taken along
        Write(file, "server-port=25570\r\nenable-query=true\r\nquery.port=25580\r\nmax-players=1\r\n");
        Equal("Evolved - Server #3|25570|25580|1|world|Taken from the files of this server: port 25570, query port 25580, 1 slot.",
            text(ImportedSettings.Combine(ImportedSettings.FromProperties(file, "server-port", "query.port", "max-players", "enable-query"), fresh(), false, used)));

        // A port another server here already uses stays with that server
        var taken = new Dictionary<string, string> { { ImportedSettings.Port, "25565" }, { ImportedSettings.MaxPlayers, "12" } };
        Equal("Evolved - Server #3|25566|25566|12|world|Taken from the files of this server: 12 slots. / Port 25565 from the files of this server is already taken by another server here. "
            + "This one gets port 25566 and writes it into its files at the first start.", text(ImportedSettings.Combine(taken, fresh(), false, used)));

        // DayZ: name, slots, query port and mission, no game port
        var dayz = new Dictionary<string, string> { { ImportedSettings.Name, "Chernarus | PvE" }, { ImportedSettings.MaxPlayers, "40" }, { ImportedSettings.QueryPort, "27016" }, { ImportedSettings.Map, "empty.enoch" } };
        Equal("Chernarus | PvE|25566|27016|40|empty.enoch|Taken from the files of this server: query port 27016, 40 slots, map empty.enoch, name \"Chernarus | PvE\".",
            text(ImportedSettings.Combine(dayz, fresh(), false, used)));

        // A name the user typed stays, and the log says what happens to the old one
        var typed = fresh(); typed.Name = "My server";
        Equal("My server|25566|27016|40|empty.enoch|Taken from the files of this server: query port 27016, 40 slots, map empty.enoch. / "
            + "The files of this server call it \"Chernarus | PvE\". At the first start they get the name entered here: \"My server\".", text(ImportedSettings.Combine(dayz, typed, true, used)));

        // Values that are no numbers, and a game that names nothing, change nothing
        var wrong = new Dictionary<string, string> { { ImportedSettings.Port, "abc" }, { ImportedSettings.MaxPlayers, "-5" }, { ImportedSettings.QueryPort, "70000" } };
        Equal("Evolved - Server #3|25566|25566|20|world|", text(ImportedSettings.Combine(wrong, fresh(), false, used)));
        Equal("Evolved - Server #3|25566|25566|20|world|", text(ImportedSettings.Combine(ImportedSettings.Get(new object(), Root), fresh(), false, used)));
        Equal("25570", ImportedSettings.Get(new ImportSource(), file)[ImportedSettings.Port]);
    }

    class ImportSource
    {
        public Dictionary<string, string> GetImportedSettings(string serverFiles) => ImportedSettings.FromProperties(serverFiles, "server-port", "query.port", "max-players");
    }

    static void FreeIds()
    {
        string root = Path.Combine(Root, "ids");
        var skipped = new List<string>();
        Action<int, ServerIds.Use> note = (id, use) => skipped.Add(id + " " + use);
        Write(Path.Combine(root, "servers", "1", "configs", "WindowsGSM.cfg"), "servergame=\"x\"");
        Directory.CreateDirectory(Path.Combine(root, "servers", "2", "serverfiles"));
        Directory.CreateDirectory(Path.Combine(root, "backups", "2"));
        Equal(2, ServerIds.FindFree(root, 100, note)); // Empty folders are no leftovers
        Equal("", string.Join(",", skipped));

        Write(Path.Combine(root, "servers", "2", "Zomboid", "Saves", "world.db"), "world"); // A world next to serverfiles
        Write(Path.Combine(root, "backups", "3", "WGSM-Backup-Server-3.zip"), "backup"); // Backups of a deleted server
        Equal(4, ServerIds.FindFree(root, 100, note));
        Equal("2 HoldsFiles,3 HoldsBackups", string.Join(",", skipped));
        Equal(0, ServerIds.FindFree(root, 3));
        Equal(ServerIds.Use.Listed, ServerIds.Check(root, 1));
    }

    static void SettingsAdd()
    {
        string file = Config(3, "servergame=\"Valheim\"");
        ServerConfig.SetSetting("3", "stoptimeout", "60");
        Equal("servergame=\"Valheim\"|stoptimeout=\"60\"", string.Join("|", File.ReadAllLines(file)));
    }

    static void SettingsLocked()
    {
        string file = Config(4, "servername=\"Old\"");
        string failed = null;
        ServerConfig.SaveFailed = (id, text) => failed = id + text;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Equal("Old", ServerConfig.GetSetting("4", "servername"));
            if (OperatingSystem.IsWindows())
            {
                Equal(false, ServerConfig.SetSetting("4", "servername", "New"));
                Equal(true, failed.StartsWith("4[ERROR]") && failed.Contains("servername"));
            }
        }

        Equal(true, !OperatingSystem.IsWindows() || ServerConfig.GetSetting("4", "servername") == "Old");
        var open = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        _ = Task.Run(async () => { await Task.Delay(300); open.Dispose(); });
        failed = null;
        Equal(true, ServerConfig.SetSetting("4", "servername", "Newer"));
        Equal("Newer", ServerConfig.GetSetting("4", "servername"));
        Equal(true, failed == null);
    }

    // ---- Files ----
    static void DeleteAll()
    {
        string parent = Path.Combine(Root, "delete"), server = Path.Combine(parent, "5");
        Write(Path.Combine(server, "serverfiles", "world.db"), "world"); Write(Path.Combine(server, "configs", "WindowsGSM.cfg"), "x"); Write(Path.Combine(parent, "6", "a"), "a");
        if (OperatingSystem.IsWindows())
        {
            string before = Tree(server);
            using (File.Open(Path.Combine(server, "serverfiles", "world.db"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Equal(true, DirectoryManagement.DeleteCompletely(server) != null);
            Equal(before, Tree(server));
        }
        Equal(true, DirectoryManagement.DeleteCompletely(server) == null);
        Write(Path.Combine(parent, "7.deleted-12345678", "rest"), "rest");
        DirectoryManagement.DeleteLeftovers(parent);
        Equal("6", string.Join("|", Directory.GetDirectories(parent).Select(Path.GetFileName)));
    }

    static void SteamFiles()
    {
        string steamCmd = Path.Combine(Root, "steamfiles", "steamcmd"), server = Path.Combine(Root, "steamfiles", "server");
        Write(Path.Combine(steamCmd, "steamclient.dll"), "new");
        Write(Path.Combine(steamCmd, "tier0_s.dll"), "new");
        Write(Path.Combine(steamCmd, "steamcmd.exe"), "program");
        Write(Path.Combine(server, "bin", "tier0_s.dll"), "old one");
        Write(Path.Combine(server, "bin", "vstdlib_s.dll"), "own");

        // The set goes into bin. A file that differs is replaced and kept, what SteamCMD does not have stays, nothing else is copied
        Equal(2, SteamClientFiles.Refresh(steamCmd, server));
        Equal("new", File.ReadAllText(Path.Combine(server, "bin", "steamclient.dll")));
        Equal("new", File.ReadAllText(Path.Combine(server, "bin", "tier0_s.dll")));
        Equal("old one", File.ReadAllText(Path.Combine(server, "bin", "tier0_s.dll.before-wgsm")));
        Equal("own", File.ReadAllText(Path.Combine(server, "bin", "vstdlib_s.dll")));
        Equal(false, File.Exists(Path.Combine(server, "bin", "steamcmd.exe")));
        Equal(false, File.Exists(Path.Combine(server, "steamclient.dll")));
        Equal(0, SteamClientFiles.Refresh(steamCmd, server));
        Equal(0, SteamClientFiles.Refresh(Path.Combine(Root, "steamfiles", "missing"), server));

        // A server without a bin folder gets them next to its program
        string flat = Path.Combine(Root, "steamfiles", "flat");
        Directory.CreateDirectory(flat);
        Equal(2, SteamClientFiles.Refresh(steamCmd, flat));
        Equal(true, File.Exists(Path.Combine(flat, "steamclient.dll")));
    }

    static readonly byte[] NoText = { 0x50, 0x4B, 0x03, 0x04, 0xFF, 0xFE, 0x00, 0x80, 0xC3, 0x28, 0xEF, 0xBB, 0xBF, 0x0D, 0x0A, 0x0A };

    static void Downloads()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using (var client = await listener.AcceptTcpClientAsync())
                using (var stream = client.GetStream())
                {
                    var request = new byte[2000];
                    string path = Encoding.ASCII.GetString(request, 0, await stream.ReadAsync(request)).Split(' ')[1];
                    if (path.StartsWith("/templates/"))
                    {
                        // A ZIP is no text: these bytes do not survive being read as text and written back
                        byte[] body = path.EndsWith(".zip") ? NoText : Encoding.ASCII.GetBytes("name={{name}}");
                        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));
                        await stream.WriteAsync(body);
                        continue;
                    }

                    string head = path == "/missing" ? "404 Not Found\r\nContent-Length: 2" : path == "/cut" ? "200 OK\r\nContent-Length: 10" : "200 OK\r\nContent-Length: 2";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {head}\r\nConnection: close\r\n\r\nok"));
                }
            }
        });

        string url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/", file = Path.Combine(Root, "download.bin");
        Equal("ok", Download.GetText(url).Result);
        File.WriteAllText(file, "old");
        foreach (string broken in new[] { "missing", "cut" })
        {
            bool refused = false;
            try { Download.ToFile(url + broken, file).Wait(); } catch (AggregateException) { refused = true; }
            Equal(true, refused);
            Equal("old", File.ReadAllText(file));
        }
        Download.ToFile(url, file).Wait();
        Equal("ok", File.ReadAllText(file));
        Equal(false, File.Exists(file + ".part"));

        // A web page in place of the file is thrown away
        File.WriteAllText(file, "old");
        string wrong = null;
        try { Download.ToFile(url, file, Download.StartsLike("__HALT_COMPILER();", "not the program file")).Wait(); } catch (AggregateException e) { wrong = e.InnerException.Message; }
        Equal("not the program file", wrong);
        Equal("old", File.ReadAllText(file));
        Equal(false, File.Exists(file + ".part"));
        Download.ToFile(url, file, Download.StartsLike("ok", "wrong")).Wait();
        Equal("ok", File.ReadAllText(file));

        // Templates of a game: a file without values to fill in arrives byte for byte, as the start world of Space Engineers has to
        string source = Github.TemplateSource;
        Github.TemplateSource = url + "templates";
        try
        {
            string world = Path.Combine(Root, "templates", "world.zip"), config = Path.Combine(Root, "templates", "server.cfg");
            Equal(true, Github.DownloadGameServerConfig(world, "Some Game: Server").Result);
            Equal(Convert.ToHexString(NoText), Convert.ToHexString(File.ReadAllBytes(world)));
            Equal(true, Github.DownloadGameServerConfig(config, "Some Game: Server", new List<(string, string)> { ("{{name}}", "Test") }).Result);
            Equal("name=Test", File.ReadAllText(config));
        }
        finally { Github.TemplateSource = source; }
        listener.Stop();
    }

    static string TaskXml()
    {
        var info = new System.Diagnostics.ProcessStartInfo("schtasks", "/query /tn WindowsGSM /xml") { RedirectStandardOutput = true, RedirectStandardError = true };
        using (var process = System.Diagnostics.Process.Start(info)) { return process.StandardOutput.ReadToEnd(); }
    }

    static void StartWithWindows()
    {
        // An existing installation has a task from schtasks, which Windows ends after 72 hours
        System.Diagnostics.Process.Start("schtasks", "/create /tn WindowsGSM /tr \"C:\\old.exe\" /sc onlogon /rl HIGHEST /f").WaitForExit();
        Console.WriteLine("     before: " + System.Text.RegularExpressions.Regex.Match(TaskXml(), "<ExecutionTimeLimit>.*?<").Value);
        Autostart.Set(true, @"C:\Program Files\A & B\WindowsGSM.exe");
        string xml = TaskXml();
        Equal(true, xml.Contains("<ExecutionTimeLimit>PT0S<") && xml.Contains(@"<Command>C:\Program Files\A &amp; B\WindowsGSM.exe<") && xml.Contains("HighestAvailable") && xml.Contains("LogonTrigger"));
        Autostart.Set(false, null);
        Equal("", TaskXml().Trim());
        Autostart.Set(false, null); // Nothing there is fine as well
    }

    static void JavaVersions()
    {
        Equal("25.0.1|21.0.11|21.0.2|17|9.0.4|1.8.0_402|1.8.0_51|", string.Join("|", new[] { "9.0.4", "21.0.2", "1.8.0_51", "25.0.1", "", "17", "1.8.0_402", "21.0.11" }.OrderByDescending(v => v, JavaHelper.VersionOrder)));
    }

    static void LogLines()
    {
        string file = Path.Combine(Root, "console.log");
        File.WriteAllText(file, "short\n");
        using (var stream = File.OpenRead(file)) Equal(0L, LogTail.GetStart(stream));
        File.WriteAllLines(file, Enumerable.Range(1, 20000).Select(i => "line " + i));
        using (var stream = File.OpenRead(file))
        {
            stream.Position = LogTail.GetStart(stream);
            string text = new StreamReader(stream).ReadToEnd();
            Equal(true, text.StartsWith("line ") && text.TrimEnd().EndsWith("line 20000") && text.Length > 30000 && text.Length < 33000);
        }
        Equal(true, LogTail.WasWrittenSince(file, DateTime.UtcNow.AddMinutes(-1)));
        Equal(false, LogTail.WasWrittenSince(file, DateTime.UtcNow.AddMinutes(1)));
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

    static void PluginFolders() => Equal("Game.cs/Game.cs|Game.cs/de/text.json|Game.cs/en/text.json",
        Unpack("folders", 3, "Repo-main/Game.cs/Game.cs", "Repo-main/Game.cs/de/text.json", "Repo-main/Game.cs/en/text.json", "Repo-main/README.md"));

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

    static void UpdateMerges()
    {
        var (prepared, target) = Update("merges");
        Write(Path.Combine(target, "Mods", "game.dll"), "1"); Write(Path.Combine(target, "Mods", "mine.zip"), "mine"); Write(Path.Combine(target, "Mods", "pack", "own.json"), "mine");
        Write(Path.Combine(prepared, "Mods", "game.dll"), "2"); Write(Path.Combine(prepared, "Mods", "pack", "base.json"), "2");
        DirectoryManagement.ReplaceContent(prepared, target, "mods");
        Equal("Lib/new.dll:2|Mods/game.dll:2|Mods/mine.zip:mine|Mods/pack/base.json:2|Mods/pack/own.json:mine|Server.exe:2|added.txt:2|data/world.db:world", Tree(target));
        Equal(1, Directory.GetFileSystemEntries(Path.Combine(Root, "merges")).Length);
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
        Equal(false, Directory.Exists(prepared + ".old"));
    }

    static (string Download, string Server) Bedrock(string name)
    {
        string download = Path.Combine(Root, name, "serverfiles", "__temp"), server = Path.Combine(Root, name, "serverfiles");
        foreach (string file in new[] { "bedrock_server.exe", "server.properties", "allowlist.json", "permissions.json", "release-notes.txt" })
        {
            Write(Path.Combine(server, file), "mine"); Write(Path.Combine(download, file), "2");
        }
        // Packs of the game, one of them is gone in the new version of this pack
        Write(Path.Combine(server, "behavior_packs", "vanilla", "manifest.json"), "1"); Write(Path.Combine(server, "behavior_packs", "vanilla", "gone.json"), "1");
        Write(Path.Combine(download, "behavior_packs", "vanilla", "manifest.json"), "2"); Write(Path.Combine(download, "behavior_packs", "vanilla_2", "manifest.json"), "2");
        Write(Path.Combine(server, "resource_packs", "vanilla", "manifest.json"), "1"); Write(Path.Combine(download, "resource_packs", "vanilla", "manifest.json"), "2");
        Write(Path.Combine(server, "definitions", "old.json"), "1"); Write(Path.Combine(download, "definitions", "new.json"), "2");
        // What the admin added
        Write(Path.Combine(server, "behavior_packs", "MyAddon", "manifest.json"), "mine"); Write(Path.Combine(server, "resource_packs", "MyTextures", "pack.png"), "mine");
        Write(Path.Combine(server, "resource_packs", "mine.mcpack"), "mine");
        Write(Path.Combine(server, "worlds", "Bedrock level", "level.dat"), "mine"); Write(Path.Combine(server, "worlds", "Bedrock level", "world_behavior_packs.json"), "mine");
        Write(Path.Combine(server, "config", "default", "permissions.json"), "mine"); Write(Path.Combine(server, "config", "my-pack", "variables.json"), "mine");
        Write(Path.Combine(download, "config", "default", "permissions.json"), "2"); Write(Path.Combine(download, "config", "default", "added.json"), "2");
        Write(Path.Combine(server, "MCBE-version.txt"), "1");
        // A file and a folder that only a later version of the game brings
        Write(Path.Combine(download, "new_part.dll"), "2"); Write(Path.Combine(download, "new_folder", "data.bin"), "2");
        return (download, server);
    }

    static void BedrockKeeps()
    {
        var (download, server) = Bedrock("bedrock");
        BedrockUpdate.Apply(download, server);
        Equal(string.Join("|",
            "MCBE-version.txt:1", "allowlist.json:mine", "bedrock_server.exe:2",
            "behavior_packs/MyAddon/manifest.json:mine", "behavior_packs/vanilla/manifest.json:2", "behavior_packs/vanilla_2/manifest.json:2",
            "config/default/added.json:2", "config/default/permissions.json:mine", "config/my-pack/variables.json:mine",
            "definitions/new.json:2", "new_folder/data.bin:2", "new_part.dll:2", "permissions.json:mine", "release-notes.txt:2",
            "resource_packs/MyTextures/pack.png:mine", "resource_packs/mine.mcpack:mine", "resource_packs/vanilla/manifest.json:2",
            "server.properties:mine", "worlds/Bedrock level/level.dat:mine", "worlds/Bedrock level/world_behavior_packs.json:mine"), Tree(server));
        Equal(false, Directory.Exists(download));
        Equal(false, Directory.Exists(download + ".old"));

        // A first server.properties arrives, a download without the program changes nothing
        var (second, fresh) = Bedrock("bedrock-fresh");
        File.Delete(Path.Combine(fresh, "server.properties"));
        BedrockUpdate.Apply(second, fresh);
        Equal("2", File.ReadAllText(Path.Combine(fresh, "server.properties")));

        // A file that an update replaces although admins edit it: the previous one stays next to it
        string ini = Path.Combine(Root, "php", "bin", "php", "php.ini");
        Write(ini, "new");
        Equal(true, DirectoryManagement.KeepPrevious(ini, System.Text.Encoding.UTF8.GetBytes("mine")));
        Equal("mine", File.ReadAllText(ini + ".before-wgsm"));
        Equal("new", File.ReadAllText(ini));
        File.Delete(ini + ".before-wgsm");
        Equal(false, DirectoryManagement.KeepPrevious(ini, System.Text.Encoding.UTF8.GetBytes("new")));
        Equal(false, DirectoryManagement.KeepPrevious(ini, null));
        Equal(false, File.Exists(ini + ".before-wgsm"));
        File.Delete(ini);
        Equal(false, DirectoryManagement.KeepPrevious(ini, System.Text.Encoding.UTF8.GetBytes("mine")));
        Equal("mine", File.ReadAllText(ini));

        var (broken, untouched) = Bedrock("bedrock-broken");
        File.Delete(Path.Combine(broken, "bedrock_server.exe"));
        string before = Tree(untouched);
        bool refused = false;
        try { BedrockUpdate.Apply(broken, untouched); } catch (IOException) { refused = true; }
        Equal(true, refused);
        Equal(before, Tree(untouched));
    }

    static void BedrockFails()
    {
        var (download, server) = Bedrock("bedrock-fails");
        string before = Tree(server);
        // An open file on Windows, a folder that can't be moved elsewhere. The packs before it are already replaced by then.
        string locked = Path.Combine(server, "resource_packs", "vanilla");
        FileStream open = OperatingSystem.IsWindows() ? File.Open(Path.Combine(locked, "manifest.json"), FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        if (open == null) File.SetUnixFileMode(Path.Combine(server, "resource_packs"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        bool refused = false;
        try { BedrockUpdate.Apply(download, server); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { refused = true; }
        open?.Dispose();
        if (open == null) File.SetUnixFileMode(Path.Combine(server, "resource_packs"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (!refused && !OperatingSystem.IsWindows() && Environment.UserName == "root") { Console.WriteLine("     (as root nothing is refused, checked on Windows)"); return; }
        Equal(true, refused);
        Equal(before, Tree(server));
        Equal(false, Directory.Exists(download + ".old"));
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

    // ---- Warnings before a restart ----
    static List<string> Warnings(DateTime start, DateTime restart, int stepSeconds, int[] minutes = null)
    {
        minutes = minutes ?? PlayerWarning.DefaultMinutes;
        var given = new List<string>();
        DateTime last = start;
        for (DateTime now = start; now < restart.AddMinutes(2); now = now.AddSeconds(stepSeconds))
        {
            int? due = PlayerWarning.Due(last, now, restart, minutes);
            if (due.HasValue) { given.Add($"{due}@{(restart - now).TotalMinutes:0}"); }
            last = now;
        }
        return given;
    }

    static void WarningTimes()
    {
        var restart = new DateTime(2026, 12, 28, 6, 0, 0);
        Equal("15@15 5@5 1@1", string.Join(" ", Warnings(restart.AddHours(-2), restart, 1)));
        Equal("15@15 5@5 1@1", string.Join(" ", Warnings(restart.AddMinutes(-20), restart, 5)));
        // The PC slept: only the warning that is still true
        Equal<int?>(1, PlayerWarning.Due(restart.AddHours(-1), restart.AddSeconds(-30), restart, PlayerWarning.DefaultMinutes));
        Equal<int?>(null, PlayerWarning.Due(restart.AddHours(-1), restart.AddSeconds(1), restart, PlayerWarning.DefaultMinutes));
    }

    static void WarningLate()
    {
        var restart = new DateTime(2026, 12, 28, 6, 0, 0);
        Equal("5@5 1@1", string.Join(" ", Warnings(restart.AddMinutes(-8), restart, 1)));
        Equal("", string.Join(" ", Warnings(restart.AddSeconds(-40), restart, 1)));
        // An update waits 15 minutes after it gave the first warning itself
        Equal("5@5 1@1", string.Join(" ", Warnings(restart.AddMinutes(-15), restart, 5)));
    }

    static void WarningOwnTimes()
    {
        Equal("15,5,1", string.Join(",", PlayerWarning.ParseMinutes("")));
        Equal("15,5,1", string.Join(",", PlayerWarning.ParseMinutes(null)));
        Equal("30,10,1", string.Join(",", PlayerWarning.ParseMinutes("1, 30,10")));
        Equal("10,2", string.Join(",", PlayerWarning.ParseMinutes("10;2 10")));
        Equal("120", string.Join(",", PlayerWarning.ParseMinutes(" 120 ")));
        foreach (string refused in new[] { "0", "121", "-5", "5.5", "five", "1,2,3,4,5,6,7", ",", "5,x" })
        {
            Equal(true, PlayerWarning.ParseMinutes(refused) == null);
            // A value broken by hand in the settings file must not stop the warnings
            Equal("15,5,1", string.Join(",", PlayerWarning.GetMinutes(refused)));
        }

        Equal("15, 5 and 1 min before a restart", PlayerWarning.Describe(PlayerWarning.DefaultMinutes));
        Equal("30 and 10 min before a restart", PlayerWarning.Describe(new[] { 30, 10 }));
        Equal("2 min before a restart", PlayerWarning.Describe(new[] { 2 }));

        var restart = new DateTime(2026, 12, 28, 6, 0, 0);
        Equal("30@30 10@10 2@2", string.Join(" ", Warnings(restart.AddHours(-1), restart, 1, new[] { 30, 10, 2 })));
        Equal("2@2", string.Join(" ", Warnings(restart.AddMinutes(-20), restart, 5, new[] { 2 })));
        // The order in the settings doesn't matter
        Equal("10@10 2@2", string.Join(" ", Warnings(restart.AddHours(-1), restart, 1, new[] { 2, 10 })));

        // The times come back from the settings file as they were saved
        Directory.CreateDirectory(ServerPath.GetServersConfigs("8"));
        File.WriteAllText(ServerPath.GetServersConfigs("8", "WindowsGSM.cfg"), "warnminutes=\"\"\nwarntext=\"\"\n");
        Equal("15,5,1", string.Join(",", PlayerWarning.GetMinutes(new ServerConfig("8").WarnMinutes)));
        ServerConfig.SetSetting("8", ServerConfig.SettingName.WarnMinutes, "30, 10, 1");
        ServerConfig.SetSetting("8", ServerConfig.SettingName.WarnText, "Neustart in {minutes} Minuten, bitte \"sicher\" ausloggen");
        Equal("30,10,1", string.Join(",", PlayerWarning.GetMinutes(new ServerConfig("8").WarnMinutes)));
        Equal("Neustart in {minutes} Minuten, bitte \"sicher\" ausloggen", new ServerConfig("8").WarnText);

        // A server from an older version has no such lines yet. Saving adds them.
        Directory.CreateDirectory(ServerPath.GetServersConfigs("9"));
        File.WriteAllText(ServerPath.GetServersConfigs("9", "WindowsGSM.cfg"), "servername=\"Old\"\n");
        Equal(false, new ServerConfig("9").WarnPlayers);
        Equal("15,5,1", string.Join(",", PlayerWarning.GetMinutes(new ServerConfig("9").WarnMinutes)));
        ServerConfig.SetSetting("9", ServerConfig.SettingName.WarnPlayers, "1");
        ServerConfig.SetSetting("9", ServerConfig.SettingName.WarnMinutes, "5");
        Equal(true, new ServerConfig("9").WarnPlayers);
        Equal("5", string.Join(",", PlayerWarning.GetMinutes(new ServerConfig("9").WarnMinutes)));
        Equal("Old", new ServerConfig("9").ServerName);
    }

    class WithCommand { public string WarnCommand = "say {message}"; }

    static void WarningText()
    {
        Equal("say {message}", PlayerWarning.GetTemplate("", new WithCommand()));
        Equal("say {message}", PlayerWarning.GetTemplate(null, new WithCommand()));
        Equal("bc {minutes}", PlayerWarning.GetTemplate(" bc {minutes} ", new WithCommand()));
        Equal("", PlayerWarning.GetTemplate("", new object()));
        Equal("", PlayerWarning.GetTemplate("", null));
        Equal("say Server restarts in 15 minutes", PlayerWarning.Format("say {message}", "", 15));
        Equal("say Server restarts in 1 minute", PlayerWarning.Format("say {message}", null, 1));
        Equal("servermsg \"Neustart in 5 min\"", PlayerWarning.Format("servermsg \"Neustart in {minutes} min\"", "", 5));
        // Own text
        Equal("say Neustart in 5 Minuten", PlayerWarning.Format("say {message}", " Neustart in {minutes} Minuten ", 5));
        Equal("servermsg \"Restart soon\"", PlayerWarning.Format("servermsg \"{message}\"", "Restart soon", 15));
        // A line break in the text must not become a second command on the server console
        Equal("say Restart in 5  stop", PlayerWarning.Format("say {message}", "Restart in {minutes}\r\nstop", 5));

        // Quotes and equal signs come back from the settings file as they were
        Directory.CreateDirectory(ServerPath.GetServersConfigs("7"));
        File.WriteAllText(ServerPath.GetServersConfigs("7", "WindowsGSM.cfg"), "warncommand=\"\"\n");
        ServerConfig.SetSetting("7", ServerConfig.SettingName.WarnCommand, "servermsg \"a=b {message}\"");
        Equal("servermsg \"a=b {message}\"", new ServerConfig("7").WarnCommand);
        Equal("servermsg \"a=b {message}\"", ServerConfig.GetSetting("7", ServerConfig.SettingName.WarnCommand));
    }

    static void PlayersOnline()
    {
        Equal<int?>(3, new ServerTable { Status = "Started", Maxplayers = "3/40" }.PlayersOnline);
        Equal<int?>(0, new ServerTable { Status = "Started", Maxplayers = "0/40" }.PlayersOnline);
        Equal<int?>(null, new ServerTable { Status = "Started", Maxplayers = "40" }.PlayersOnline);
        Equal<int?>(null, new ServerTable { Status = "Not responding", Maxplayers = "0/40" }.PlayersOnline);
        Equal<int?>(null, new ServerTable { Status = "Started" }.PlayersOnline);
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

    static void Keywords()
    {
        foreach (var (extra, expected) in new[] { ("\u0020OwningId:1,B:17,M:x\0", "17/64"), ("", "0/64") }) // The second answer ends too early
        {
            using (var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                _ = Task.Run(async () =>
                {
                    var request = await server.ReceiveAsync();
                    byte[] answer = Encoding.Latin1.GetBytes("\u00FF\u00FF\u00FF\u00FFI\u0011Name\0Map\0Mordhau\0Mordhau\0\0\0\0@\0dw\0\u00011.0\0" + extra);
                    await server.SendAsync(answer, answer.Length, request.RemoteEndPoint);
                });

                var query = new A2S();
                query.SetAddressPort("127.0.0.1", ((IPEndPoint)server.Client.LocalEndPoint).Port, 2);
                Equal(expected, query.GetPlayersAndMaxPlayers().Result);
            }
        }
    }

    static void Bedrock()
    {
        foreach (var (text, expected) in new[] { ("MCPE;Dedicated Server;800;1.21.90;3;10;13253860892328930865;Level;Survival;1;19132;19133;0;", "3/10"), ("MCPE;A;B;800;1.21.90;3;10;1;", null), ("", null) })
        {
            using (var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                byte[] request = null;
                _ = Task.Run(async () =>
                {
                    var asked = await server.ReceiveAsync();
                    request = asked.Buffer;
                    byte[] answer = new byte[] { 0x1C }.Concat(new byte[16]).Concat(request.Skip(9).Take(16)).Concat(new[] { (byte)0, (byte)text.Length }).Concat(Encoding.UTF8.GetBytes(text)).ToArray();
                    await server.SendAsync(answer, answer.Length, asked.RemoteEndPoint);
                });

                var query = new RakNet();
                query.SetAddressPort("127.0.0.1", ((IPEndPoint)server.Client.LocalEndPoint).Port, 2);
                Equal(expected, query.GetPlayersAndMaxPlayers().Result);
                Equal("01000000000000000000FFFF00FEFEFEFEFDFDFDFD123456780000000000000000", Convert.ToHexString(request));
            }
        }
    }

    static void Ports()
    {
        Equal(16261, ServerConfig.FindPort(16261, 16261, 2, new[] { 27020 }));
        Equal(16263, ServerConfig.FindPort(16261, 16261, 2, new[] { 27020, 16261 }));
        Equal(16263, ServerConfig.FindPort(16261, 16261, 2, new[] { 27020, 16261, 16265 }));
        Equal(27017, ServerConfig.FindPort(27015, 27016, 2, new[] { 27020, 27016 })); // Another game's query port
        Equal(27021, ServerConfig.FindPort(27015, 27015, 1, new[] { 27015, 27016, 27017, 27018, 27019, 27020 }));
        Equal(65535, ServerConfig.FindPort(65535, 65535, 1, new[] { 65535 }));
    }

    static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}");
    }
}

// Small helpers with real files and a local query server: settings file, plugin import, game updates, processor selection, player list.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using WindowsGSM;
using WindowsGSM.Functions;
using WindowsGSM.Functions.CPU;
using WindowsGSM.GameServer.Query;

namespace WindowsGSM
{
    class MainWindow
    {
        public const int MAX_SERVER = 100;
        public static readonly string WGSM_PATH = Path.Combine(Path.GetTempPath(), "wgsm-helper-checks-" + Guid.NewGuid().ToString("N"));
    }
}

namespace WindowsGSM.Core
{
    // Only what ServerConfig needs to compile
    class ServerCore { public static ServerCore Current; public List<ServerTable> Servers = new List<ServerTable>(); }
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

        // "signature <file> <publisher>" checks a real download, the real server tests call it with the Java installer
        if (args.Length == 3 && args[0] == "signature")
        {
            SignedFile.Check(args[1], args[2]);
            Console.WriteLine("The signature is fine");
            return 0;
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
            Run("Auto update: a failing update is tried 3 times, 6 hours apart", FailingUpdates);
            Run("SteamCMD: its output says if the update went in", SteamOutput);
            Run("SteamCMD: a slow download is left alone, a hanging one is not", SteamProgress);
            Run("SteamCMD: a program that does nothing is ended, one that works is not", SteamHangs);
            Run("Update of WindowsGSM: find, load, check, cancel, swap and back", () => AppUpdateChecks.Run(Root));
            Run("Log: last lines, only from this start", LogLines);
            Run("History: one file a day, and only days that are over get deleted", HistoryDays);
            Run("History: only administrators, Windows and I can read it, from the first line on", HistoryRights);
            // Would replace the task of a real installation
            if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") Run("Start with Windows: task without a time limit", StartWithWindows);
            Run("Java: newest version first", JavaVersions);
            Run("Signature: only untouched files of the right publisher", Signatures);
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
            Run("Warnings: quotation marks and semicolons can't break the command", WarningPlain);
            Run("Countdown before an update: three warnings, then the restart", CountdownFull);
            Run("Countdown before an update: an empty server and a switch that is off don't wait", CountdownNoWait);
            Run("Countdown before an update: the last player leaves, the restart comes at once", CountdownLastPlayer);
            Run("Countdown before an update: without an answer from the server it waits the full time", CountdownUnknownPlayers);
            Run("Countdown before an update: a server that can't be told is restarted at once", CountdownNobodyToTell);
            Run("Countdown before an update: a stopped server and Auto update off end it without a restart", CountdownOff);
            Run("Countdown before an update: a planned restart close by takes the update along", CountdownPlanned);
            Run("Countdown before an update: own times", CountdownOwnTimes);
            Run("RCON: the answer of the server comes back", RconAnswer);
            Run("Console: Minecraft lines by their level, players and connections", ConsoleMinecraft);
            Run("Console: Garry's Mod and other Source games", ConsoleSource);
            Run("Console: the stack trace belongs to the error or warning above it", ConsoleTraces);
            Run("Console: Project Zomboid", ConsoleZomboid);
            Run("Console: DayZ", ConsoleDayZ);
            Run("Console: other games go by words", ConsoleWords);
            Run("Console: no terminal codes in the lines", ConsoleTerminalCodes);
            Run("Console: an error over several lines counts once and stays readable when the console moved on", ConsoleCounts);
            Run("Console: the number of errors next to the server name", ConsoleErrorsOnRow);
            Run("Players online: known, empty, unknown", PlayersOnline);
            Run("DayZ: the log tells a shutdown from a crash", DayZLogEnd);
            Run("DayZ: only the log of this run counts", DayZLogOfThisRun);
            Run("DayZ: the profile folder from the start parameters", DayZProfiles);
            Run("Processor selection keeps the last bits", Processors);
            Run("Player list with challenge", () => Players(1));
            Run("Player list without challenge", () => Players(0));
            Run("Player list from a server that only sends challenges", () => Players(9));
            Run("Token and Steam login: only for administrators and the own account", SecretFiles);
            Run("Rights: other users can't write next to the program, game servers stay as they are", SharedFolder);
            Run("Rights: links are followed, rights set by hand stay and the log says so", SharedFolderByHand);
            Run("Player list in several packets", () => PlayersInParts(false));
            Run("Player list in several packets, old games", () => PlayersInParts(true));
            Run("Backup number that can't be read", BackupCount);
        }
        finally
        {
            Directory.Delete(Root, true);
        }

        Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
        return failed == 0 ? 0 : 1;
    }

    // ---- DayZ ----

    // The last lines of a DayZ log, as the server writes them. Texts of mods and players are left out.
    const string DayZCleanEnd = " 0:00:09.550  SCRIPT       : ~DayZGame()\r\n 0:00:16.417  ENGINE       : Game destroyed.\r\n 0:00:16.726 RESOURCES (E): ==== Resource leaks ====\r\n 0:00:16.899 RESOURCES (E): system/system.edds   1\r\n 0:00:18.495  --- Termination successfully completed ---\r\n";
    const string DayZCrashEnd = "Version 1.30.164484\r\nFault address:  B3A3DF01 00:B3A3DF01 Unknown module\r\nworld:    chernarusplus\r\n=======================================================\r\nnote: Minidump has been generated into the file DayZServer_x64_2026-12-29_08-00-15.mdmp\r\n";

    static string DayZLog(string folder, string name, string end, DateTime writtenUtc, int filler = 200)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < filler; i++) { text.Append(" 0:00:01.000  SCRIPT       : line " + i + " of the run\r\n"); }
        File.WriteAllText(file, text + end);
        File.SetLastWriteTimeUtc(file, writtenUtc);
        return file;
    }

    static void DayZLogEnd()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wgsm-dayz-end-" + Guid.NewGuid().ToString("N"));
        try
        {
            DateTime now = DateTime.UtcNow;
            string clean = DayZLog(folder, "DayZServer_x64_2026-12-29_16-00-55.RPT", DayZCleanEnd, now);
            string crash = DayZLog(folder, "DayZServer_x64_2026-12-29_00-01-04.RPT", DayZCrashEnd, now);
            string cut = DayZLog(folder, "DayZServer_x64_2026-12-28_17-45-34.RPT", " 0:00:03.900  SCRIPT       : loading the wor", now);
            // The line is in the file, but the server went on and crashed later
            string later = DayZLog(folder, "DayZServer_x64_2026-12-27_00-00-00.RPT", DayZCleanEnd + DayZCrashEnd, now);
            string empty = DayZLog(folder, "DayZServer_x64_2026-12-26_00-00-00.RPT", string.Empty, now, 0);
            string blanks = DayZLog(folder, "DayZServer_x64_2026-12-25_00-00-00.RPT", DayZCleanEnd + "\r\n\r\n  \r\n", now);
            string big = DayZLog(folder, "DayZServer_x64_2026-12-24_00-00-00.RPT", DayZCleanEnd, now, 200000);

            if (!DayZShutdown.EndsWithMarker(clean)) throw new Exception("a finished shutdown is not seen");
            if (DayZShutdown.EndsWithMarker(crash)) throw new Exception("a crash report counts as a shutdown");
            if (DayZShutdown.EndsWithMarker(cut)) throw new Exception("a log that stops in the middle of a line counts as a shutdown");
            if (DayZShutdown.EndsWithMarker(later)) throw new Exception("the line counts although it is not the last one");
            if (DayZShutdown.EndsWithMarker(empty)) throw new Exception("an empty log counts as a shutdown");
            if (!DayZShutdown.EndsWithMarker(blanks)) throw new Exception("empty lines after the last line hide the shutdown");
            if (!DayZShutdown.EndsWithMarker(big)) throw new Exception("a finished shutdown is not seen at the end of a log of several megabytes");
            if (DayZShutdown.EndsWithMarker(Path.Combine(folder, "missing.RPT"))) throw new Exception("a missing log counts as a shutdown");

            // A log that the server still holds open can be read
            using (new FileStream(clean, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                if (!DayZShutdown.EndsWithMarker(clean)) throw new Exception("a log that is still open can't be read");
            }

            if (!DayZShutdown.AppliesTo("DayZ Dedicated Server") || !DayZShutdown.AppliesTo("DayZ Dedicated Server [DayZ.cs]")) throw new Exception("DayZ and its plugin are not taken");
            if (DayZShutdown.AppliesTo("Arma 3 Dedicated Server") || DayZShutdown.AppliesTo(null) || DayZShutdown.AppliesTo("Minecraft: Java Edition Server")) throw new Exception("another game is taken for DayZ");
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }

    static void DayZLogOfThisRun()
    {
        // Which file belongs to the run, from the creation times alone
        DateTime start = new DateTime(2026, 12, 30, 0, 0, 45, DateTimeKind.Utc);
        Func<string, double, KeyValuePair<string, DateTime>> at = (name, seconds) => new KeyValuePair<string, DateTime>(name, start.AddSeconds(seconds));
        Func<KeyValuePair<string, DateTime>[], string> pick = files => DayZShutdown.PickRunLog(files, start);

        if (pick(new[] { at("run", 2) }) != "run") throw new Exception("the log the server created right after its start is not taken");
        if (pick(new[] { at("run", 0) }) != "run") throw new Exception("a log created in the moment of the start is not taken");
        if (pick(new[] { at("before", -3), at("run", 2) }) != "run") throw new Exception("the log of the run before hides the log of this run");
        if (pick(new[] { at("before", -3) }) != null) throw new Exception("a log created 3 seconds before the start is taken: a quick restart would be judged by the run before");
        if (pick(new[] { at("before", -0.001) }) != null) throw new Exception("a log created just before the start is taken");
        if (pick(new[] { at("other", 4 * 3600) }) != null) throw new Exception("a log created hours after the start is taken: it belongs to another server in the same folder");
        if (pick(new[] { at("run", 2), at("other", 4 * 3600) }) != "run") throw new Exception("a log another server created later hides the log of this run");
        if (pick(new[] { at("run", 2), at("other", 30) }) != null) throw new Exception("two logs from the first minute: one is taken although they can't be told apart");
        if (pick(new[] { at("late", 61) }) != null) throw new Exception("a log created after the first minute is taken");
        if (pick(new KeyValuePair<string, DateTime>[0]) != null) throw new Exception("no logs, but one is taken");

        // And with files
        string root = Path.Combine(Path.GetTempPath(), "wgsm-dayz-run-" + Guid.NewGuid().ToString("N"));
        try
        {
            string profiles = Path.Combine(root, "config");
            DateTime before = DateTime.UtcNow.AddSeconds(-5);
            string log = DayZLog(profiles, "DayZServer_x64_2026-12-30_00-00-46.RPT", DayZCrashEnd, DateTime.UtcNow);
            DateTime after = File.GetCreationTimeUtc(log).AddSeconds(5);

            if (DayZShutdown.RunLog(profiles, before) != log) throw new Exception("the log of this run is not found");
            if (DayZShutdown.RunLog(profiles, after) != null) throw new Exception("a log that was there before the start is taken");
            if (DayZShutdown.EndedCleanly(root, "-config=serverDZ.cfg -profiles=config", before)) throw new Exception("a crash counts as a shutdown");

            File.WriteAllText(log, DayZCleanEnd);
            if (!DayZShutdown.EndedCleanly(root, "-config=serverDZ.cfg -profiles=config", before)) throw new Exception("the shutdown of this run is not seen");
            if (DayZShutdown.EndedCleanly(root, "-config=serverDZ.cfg -profiles=config", after)) throw new Exception("the shutdown of the run before counts for a run that wrote no log");
            if (DayZShutdown.EndedCleanly(root, "-config=serverDZ.cfg", before)) throw new Exception("a log outside the profile folder is taken");
            if (DayZShutdown.EndedCleanly(root, "-profiles=config", null)) throw new Exception("without a known start a log is taken for this run");

            // Other files in the folder are no server logs, and folders below it are not searched
            DayZLog(profiles, "script_2026-12-30.log", DayZCrashEnd, DateTime.UtcNow);
            DayZLog(profiles, "crash_2026-12-30.log", DayZCrashEnd, DateTime.UtcNow);
            DayZLog(profiles, "ExpansionMod.RPT", DayZCrashEnd, DateTime.UtcNow);
            DayZLog(Path.Combine(profiles, "logs"), "DayZServer_x64_below.RPT", DayZCrashEnd, DateTime.UtcNow);
            if (!DayZShutdown.EndedCleanly(root, "-profiles=config", before)) throw new Exception("another file is taken for the server log");

            // A second server log from the same minute: no telling which one is ours
            DayZLog(profiles, "DayZServer_x64_2026-12-30_00-00-50.RPT", DayZCleanEnd, DateTime.UtcNow);
            if (DayZShutdown.EndedCleanly(root, "-profiles=config", before)) throw new Exception("two server logs from the same minute, and one is taken");

            if (DayZShutdown.EndedCleanly(Path.Combine(root, "missing"), "-profiles=config", before)) throw new Exception("a missing folder counts as a shutdown");
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
    }

    static void DayZProfiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "server files");
        var cases = new Dictionary<string, string>
        {
            { "-config=serverDZ.cfg -profiles=config -doLogs", Path.Combine(root, "config") },
            { "-profiles=\"profile files\" -adminLog", Path.Combine(root, "profile files") },
            { "\"-profiles=profile files\" -adminLog", Path.Combine(root, "profile files") },
            { "-config=serverDZ.cfg -PROFILES=Logs", Path.Combine(root, "Logs") },
            { "-config=serverDZ.cfg -doLogs", Path.Combine(root, "profile") },
            { "", Path.Combine(root, "profile") },
            { "-noprofiles=x -doLogs", Path.Combine(root, "profile") },
        };
        foreach (var pair in cases)
        {
            string got = DayZShutdown.ProfilesFolder(root, pair.Key);
            if (got != pair.Value) throw new Exception($"{pair.Key}: expected {pair.Value}, got {got}");
        }
        if (DayZShutdown.ProfilesFolder(root, null) != Path.Combine(root, "profile")) throw new Exception("no parameters at all");

        string absolute = Path.Combine(Path.GetTempPath(), "dayz logs");
        if (DayZShutdown.ProfilesFolder(root, "-profiles=\"" + absolute + "\"") != absolute) throw new Exception("a full path is not kept");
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
        Equal(6, ServerIds.FindFree(root, 100, null, "4", null, "5")); // One is being installed, one imported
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

    static void Expect(bool ok, string what) { if (!ok) throw new Exception(what); }

    static void FailingUpdates()
    {
        var retry = new UpdateRetry();
        var now = new DateTime(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
        Expect(retry.MayTry("2", now), "the first try");
        retry.ReportFailure(now);
        Expect(!retry.MayTry("2", now.AddMinutes(30)) && !retry.MayTry("2", now.AddHours(5)), "tried again too soon");
        Expect(retry.MayTry("2", now.AddHours(6)), "not tried again after 6 hours");
        retry.ReportFailure(now.AddHours(6));
        Expect(retry.MayTry("2", now.AddHours(12)) && !retry.GaveUp, "gave up after 2 tries");
        retry.ReportFailure(now.AddHours(12));
        Expect(retry.GaveUp && !retry.MayTry("2", now.AddDays(30)), "goes on after 3 tries");
        Expect(retry.MayTry("3", now.AddDays(30)) && !retry.GaveUp, "the next version starts anew");
    }

    static void SteamOutput()
    {
        string Error(params string[] lines)
        {
            var result = new WindowsGSM.Installer.SteamRun.Result();
            foreach (string line in lines) result.Read(line);
            return result.GetError(0);
        }

        Expect(Error("Loading Steam API...OK", "Success! App '4020' fully installed.") == null, "installed");
        Expect(Error("\u001b[0mSuccess! App '223350' already up to date.", null, "") == null, "already up to date");
        Expect(Error("Error! App '90' state is 0x486 after update job.", "Success! App '90' fully installed.") == null, "an error before the success, as with Half-Life servers");
        Expect(Error().Contains("exit code 0"), "no output at all is not an update");

        string login = Error("Logging in user 'secretname' [U:1:0] to Steam Public...ERROR (Invalid Password)");
        Expect(login.Contains("Invalid Password") && !login.Contains("secretname"), "the reason of a login without the account name: " + login);
        Expect(Error("Connecting anonymously to Steam Public...FAILED (No Connection)").Contains("No Connection"), "no connection");
        Expect(Error("\u001b[0mERROR! Failed to install app '740' (No subscription)") == "SteamCMD: ERROR! Failed to install app '740' (No subscription)", "the error line itself");

        var first = new WindowsGSM.Installer.SteamRun.Result();
        first.Read("ERROR! Failed to install app '740' (Missing configuration)");
        Expect(first.AskAgain, "asks again after a self update");
        first.Read("Success! App '740' fully installed.");
        Expect(!first.AskAgain, "asks again although it is installed");
    }

    static void SteamProgress()
    {
        var progress = new WindowsGSM.Installer.SteamRun.Progress();
        ulong bytes = 0;
        for (int i = 0; i < 10000; i++) Expect(!progress.Hangs(bytes += 7000), "a slow line counted as hanging");
        progress = new WindowsGSM.Installer.SteamRun.Progress();
        progress.Hangs(bytes = 1000000);
        int looks = 1;
        while (!progress.Hangs(bytes += 500)) looks++;
        Expect(looks == 40, "10 minutes with nothing but signs of life, was " + looks);
    }

    // With real programs, so only on Windows
    static void SteamHangs()
    {
        if (!OperatingSystem.IsWindows()) return;
        WindowsGSM.Installer.SteamRun.Progress.SecondsPerLook = 1;
        WindowsGSM.Installer.SteamRun.Progress.LooksWithout = 4;

        System.Diagnostics.Process Start(string command)
        {
            var process = new System.Diagnostics.Process { StartInfo = { FileName = "cmd.exe", Arguments = "/c " + command, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true } };
            process.Start();
            return process;
        }

        // The child is the one that waits, as with a SteamCMD that has started itself anew
        using (var waits = Start("cmd /c pause >nul"))
        using (var works = Start($"for /l %i in (1,1,100000) do @copy /y \"{typeof(HelperChecks).Assembly.Location}\" \"{Path.Combine(Root, "copied")}\" >nul"))
        {
            WindowsGSM.Installer.SteamRun.Watch(waits, "1");
            WindowsGSM.Installer.SteamRun.Watch(works, "2");
            Expect(waits.WaitForExit(15000), "the program that waits still runs");
            System.Threading.Thread.Sleep(4000);
            bool stillWorks = !works.HasExited;
            works.Kill(true);
            Expect(stillWorks, "the program that works was ended");
            Expect(WindowsGSM.Installer.SteamRun.GetError("1")?.StartsWith("SteamCMD did nothing") == true, "the reason is missing");
            Expect(WindowsGSM.Installer.SteamRun.GetError("2") == null, "a reason without a hang");
            WindowsGSM.Installer.SteamRun.Forget("1");
            Expect(WindowsGSM.Installer.SteamRun.GetError("1") == null, "the reason of the last run is kept");
        }
    }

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
        // An existing install has a task from schtasks, which Windows ends after 3 days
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

    static void WarningPlain()
    {
        // Source games end a command at a semicolon, so the rest would run as a command of its own
        Equal("say Restart in 5 min, quit", PlayerWarning.Format("say {message}", "Restart in {minutes} min; quit", 5));
        // In Project Zomboid a quotation mark would end the text early
        Equal("servermsg \"Restart 'soon' in 5\"", PlayerWarning.Format("servermsg \"{message}\"", "Restart \"soon\" in {minutes}", 5));
        Equal("a, b 'c' d", PlayerWarning.Plain(" a; b \"c\"\td "));
        // The usual sentence has neither
        Equal("say Server restarts in 15 minutes", PlayerWarning.Format("say {message}", "", 15));
        // The command itself is the admin's and stays as it is
        Equal("say \"x\"; echo Restart", PlayerWarning.Format("say \"x\"; echo {message}", "Restart", 5));
    }

    // ---- The wait before an update restarts a server ----
    // A countdown against a clock that only moves when the countdown waits
    class FakeServer
    {
        public DateTime Start = new DateTime(2026, 12, 29, 20, 0, 0);
        public DateTime Clock;
        public bool Warns = true, Running = true, AutoUpdate = true, CanBeTold = true;
        public int? Players = 3;
        public DateTime? Planned;
        public Action<FakeServer> EachStep = server => { };
        public List<string> Given = new List<string>();
        public List<string> Logged = new List<string>();

        public FakeServer() { Clock = Start; }
        public double Minutes => (Clock - Start).TotalMinutes;

        public RestartCountdown.Result Run(int[] minutes = null)
        {
            var countdown = new RestartCountdown
            {
                Now = () => Clock,
                Wait = time => { Clock += time; EachStep(this); return Task.CompletedTask; },
                Warns = () => Warns,
                Players = () => Players,
                Running = () => Running,
                AutoUpdate = () => AutoUpdate,
                Warn = before => { Given.Add($"{before}@{Minutes:0.#}"); return Task.FromResult(CanBeTold); },
                PlannedRestart = from => Planned,
                Log = Logged.Add
            };
            var result = countdown.Run(minutes ?? PlayerWarning.DefaultMinutes).GetAwaiter().GetResult();
            PlannedAt = countdown.PlannedAt;
            return result;
        }

        public DateTime? PlannedAt;
    }

    static void CountdownFull()
    {
        var server = new FakeServer();
        Equal(RestartCountdown.Result.Restart, server.Run());
        Equal("15@0,5@10,1@14", string.Join(",", server.Given));
        Equal(15.0, server.Minutes);
        Equal(0, server.Logged.Count);
    }

    static void CountdownNoWait()
    {
        var empty = new FakeServer { Players = 0 };
        Equal(RestartCountdown.Result.Restart, empty.Run());
        Equal(0, empty.Given.Count);
        Equal(0.0, empty.Minutes);

        var off = new FakeServer { Warns = false };
        Equal(RestartCountdown.Result.Restart, off.Run());
        Equal(0, off.Given.Count);
        Equal(0.0, off.Minutes);

        // With the switch off a planned restart changes nothing either
        var offWithPlan = new FakeServer { Warns = false };
        offWithPlan.Planned = offWithPlan.Start.AddMinutes(3);
        Equal(RestartCountdown.Result.Restart, offWithPlan.Run());
    }

    static void CountdownLastPlayer()
    {
        var server = new FakeServer();
        server.EachStep = s => { if (s.Minutes >= 7) { s.Players = 0; } };
        Equal(RestartCountdown.Result.Restart, server.Run());
        Equal("15@0", string.Join(",", server.Given));
        Equal(7.0, server.Minutes);
    }

    static void CountdownUnknownPlayers()
    {
        var server = new FakeServer { Players = null };
        Equal(RestartCountdown.Result.Restart, server.Run());
        Equal("15@0,5@10,1@14", string.Join(",", server.Given));
        Equal(15.0, server.Minutes);
    }

    static void CountdownNobodyToTell()
    {
        var server = new FakeServer { CanBeTold = false };
        Equal(RestartCountdown.Result.Restart, server.Run());
        Equal("15@0", string.Join(",", server.Given));
        Equal(0.0, server.Minutes);
    }

    static void CountdownOff()
    {
        var stopped = new FakeServer();
        stopped.EachStep = s => { if (s.Minutes >= 2) { s.Running = false; } };
        Equal(RestartCountdown.Result.Off, stopped.Run());
        Equal("15@0", string.Join(",", stopped.Given));
        Equal(2.0, stopped.Minutes);
        Equal(0, stopped.Logged.Count);

        var switchedOff = new FakeServer();
        switchedOff.EachStep = s => { if (s.Minutes >= 11) { s.AutoUpdate = false; } };
        Equal(RestartCountdown.Result.Off, switchedOff.Run());
        Equal("15@0,5@10", string.Join(",", switchedOff.Given));
        Equal("[NOTICE] The update was not installed because Auto update was turned off.", string.Join("|", switchedOff.Logged));
    }

    static void CountdownPlanned()
    {
        // In 10 minutes: the planned restart comes before the countdown would end
        var soon = new FakeServer();
        soon.Planned = soon.Start.AddMinutes(10);
        Equal(RestartCountdown.Result.WithPlannedRestart, soon.Run());
        Equal(0, soon.Given.Count);
        Equal(0.0, soon.Minutes);
        Equal<DateTime?>(soon.Start.AddMinutes(10), soon.PlannedAt);

        // In 30 minutes: its first warning would come as the countdown ends, the players would read two numbers
        var mixing = new FakeServer();
        mixing.Planned = mixing.Start.AddMinutes(30);
        Equal(RestartCountdown.Result.WithPlannedRestart, mixing.Run());
        Equal(0, mixing.Given.Count);

        // Later than that the two don't meet, and the update restarts the server itself
        var later = new FakeServer();
        later.Planned = later.Start.AddMinutes(31);
        Equal(RestartCountdown.Result.Restart, later.Run());
        Equal("15@0,5@10,1@14", string.Join(",", later.Given));
        Equal<DateTime?>(null, later.PlannedAt);

        // No schedule
        Equal(RestartCountdown.Result.Restart, new FakeServer().Run());
    }

    static void CountdownOwnTimes()
    {
        var server = new FakeServer();
        Equal(RestartCountdown.Result.Restart, server.Run(new[] { 30, 10, 2 }));
        Equal("30@0,10@20,2@28", string.Join(",", server.Given));
        Equal(30.0, server.Minutes);

        var one = new FakeServer();
        Equal(RestartCountdown.Result.Restart, one.Run(new[] { 1 }));
        Equal("1@0", string.Join(",", one.Given));
        Equal(1.0, one.Minutes);
    }

    // ---- RCON ----
    // Answers like a game server: the login, then one command. Source and Project Zomboid put an empty packet
    // in front of the answer to the login, Minecraft doesn't.
    static string AskRcon(string password, string given, string reply, out bool sent, bool emptyFirst = false)
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(() =>
        {
            using (var client = listener.AcceptTcpClient())
            {
                var stream = client.GetStream();
                byte[] Read()
                {
                    var head = new byte[4]; int got = 0;
                    while (got < 4) { got += stream.Read(head, got, 4 - got); }
                    var body = new byte[BitConverter.ToInt32(head, 0)]; got = 0;
                    while (got < body.Length) { got += stream.Read(body, got, body.Length - got); }
                    return body;
                }
                void Write(int id, int type, string text)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    var packet = new byte[14 + bytes.Length];
                    BitConverter.GetBytes(10 + bytes.Length).CopyTo(packet, 0);
                    BitConverter.GetBytes(id).CopyTo(packet, 4);
                    BitConverter.GetBytes(type).CopyTo(packet, 8);
                    bytes.CopyTo(packet, 12);
                    stream.Write(packet, 0, packet.Length);
                }
                byte[] login = Read();
                bool right = Encoding.UTF8.GetString(login, 8, login.Length - 10) == password;
                if (emptyFirst) { Write(BitConverter.ToInt32(login, 0), 0, ""); }
                Write(right ? BitConverter.ToInt32(login, 0) : -1, 2, "");
                if (!right) { return; }
                byte[] command = Read();
                // A reply that is too short to be a packet
                if (reply == "broken") { stream.Write(new byte[] { 4, 0, 0, 0, 2, 0, 0, 0 }, 0, 8); }
                else if (reply != null) { Write(BitConverter.ToInt32(command, 0), 0, reply); }
            }
        });
        sent = SourceRcon.Send("127.0.0.1", port, given, "servermsg \"Server restarts in 1 minute\"", out string answer);
        server.Wait(5000);
        listener.Stop();
        return answer;
    }

    static void RconAnswer()
    {
        Equal("Message sent.", AskRcon("secret", "secret", "Message sent.", out bool sent));
        Equal(true, sent);
        Equal("", AskRcon("secret", "secret", "", out sent));
        Equal(true, sent);
        Equal("Ünknown cömmand", AskRcon("secret", "secret", "Ünknown cömmand", out sent));
        Equal(true, sent);
        // A wrong password is no answer
        Equal("", AskRcon("secret", "wrong", "Message sent.", out sent));
        Equal(false, sent);
        // A server that closes the connection without a word, as after "quit"
        Equal("", AskRcon("secret", "secret", null, out sent));
        Equal(true, sent);
        // The command went out, so a reply that can't be read still counts as sent, as it always did
        Equal("", AskRcon("secret", "secret", "broken", out sent));
        Equal(true, sent);
        // Project Zomboid and Source: the empty packet before the login answer is not the answer to the command
        Equal("Message sent.", AskRcon("secret", "secret", "Message sent.", out sent, emptyFirst: true));
        Equal(true, sent);
        Equal("", AskRcon("secret", "wrong", "Message sent.", out sent, emptyFirst: true));
        Equal(false, sent);
        Equal("", AskRcon("secret", "secret", null, out sent, emptyFirst: true));
        Equal(true, sent);
    }

    static void ConsoleErrorsOnRow()
    {
        var row = new ServerTable { Name = "Test" };
        var changed = new List<string>();
        row.PropertyChanged += (sender, e) => changed.Add(e.PropertyName);

        Equal("", row.ErrorsText);
        Equal(null, row.ErrorsTip);

        row.Errors = 1;
        Equal("1", row.ErrorsText);
        Equal("1 new error in the console of this server since you last looked at it. Select it and choose Errors above the console to read it.", row.ErrorsTip);
        Equal("Errors,ErrorsText,ErrorsTip", string.Join(",", changed));

        // The same number again tells the list nothing
        row.Errors = 1;
        Equal(3, changed.Count);

        row.Errors = 12;
        Equal("12 new errors in the console of this server since you last looked at it. Select it and choose Errors above the console to read them.", row.ErrorsTip);
        row.Errors = 999;
        Equal("999", row.ErrorsText);
        row.Errors = 1000;
        Equal("999+", row.ErrorsText);
        row.Errors = 0;
        Equal("", row.ErrorsText);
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

    // A full server sends its list in several packets, here the second one first
    static void PlayersInParts(bool old)
    {
        using (var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        {
            byte[] whole = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x44, 60 }
                .Concat(Enumerable.Range(0, 60).SelectMany(i => new byte[] { 0 }.Concat(Encoding.UTF8.GetBytes($"Player number {i}\0"))
                    .Concat(BitConverter.GetBytes(i)).Concat(BitConverter.GetBytes(61.5f)))).ToArray();
            _ = Task.Run(async () =>
            {
                var request = await server.ReceiveAsync();
                foreach (int part in new[] { 0, 2, 1 })
                {
                    byte[] head = { 0xFE, 0xFF, 0xFF, 0xFF, 7, 0, 0, 0 };
                    byte[] place = old ? new[] { (byte)(part << 4 | 3) } : new byte[] { 3, (byte)part, 0xE0, 0x04 };
                    byte[] packet = head.Concat(place).Concat(whole.Skip(part * 600).Take(part == 2 ? whole.Length : 600)).ToArray();
                    await server.SendAsync(packet, packet.Length, request.RemoteEndPoint);
                }
            });

            var query = new A2S();
            query.SetAddressPort("127.0.0.1", ((IPEndPoint)server.Client.LocalEndPoint).Port, 2);
            var players = query.GetPlayersData().Result;
            Equal(60, players.Count);
            Equal("Player number 59", players[59].Name);
        }
    }

    static void HistoryDays()
    {
        string logs = Path.Combine(Root, "history-days"), folder = History.GetFolder(logs), settings = Path.Combine(Root, "history.json");
        var night = new DateTimeOffset(2027, 1, 4, 23, 59, 58, TimeSpan.FromHours(1));
        History.Write(logs, new History.Entry { Server = 3, Name = "Größe \"1\"", What = "command", By = "discord", ById = "1", ByName = "Ana\nB", Detail = "say hi", Result = "done", Seconds = 1.5 }, night);
        History.Write(logs, new History.Entry { Server = 3, What = "stop", By = "window", Result = "done" }, night.AddSeconds(5));
        Equal("2027-01-04.jsonl, 2027-01-05.jsonl", string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n)));
        Equal("{\"time\":\"2027-01-04T23:59:58+01:00\",\"server\":3,\"name\":\"Größe \\\"1\\\"\",\"what\":\"command\",\"by\":\"discord\",\"byId\":\"1\",\"byName\":\"Ana\\nB\",\"detail\":\"say hi\",\"result\":\"done\",\"seconds\":1.5}\n", File.ReadAllText(Path.Combine(folder, "2027-01-04.jsonl")));
        History.WriteBotLog(logs, "a line\n", night.DateTime);
        History.WriteBotLog(logs, "one more\n", night.DateTime);
        Equal("a line\none more\n", File.ReadAllText(Path.Combine(logs, "L20270104-DiscordBot.log")));

        // 90 days: today and the 89 before it
        var today = new DateTime(2027, 1, 5);
        string Day(int before) => today.AddDays(-before).ToString("yyyy-MM-dd");
        string Bot(int before) => $"L{today.AddDays(-before):yyyyMMdd}-DiscordBot.log";
        string[] stay = { Path.Combine("history", Day(89) + ".jsonl"), Path.Combine("history", Day(-3) + ".jsonl"), Bot(89), "L20200101.log", "L20200101-DiscordBot.log.bak", "L20209999-DiscordBot.log", "My L20200101-DiscordBot.log",
            Path.Combine("history", "2020-01-01.jsonl.bak"), Path.Combine("history", "2020-01-01 copy.jsonl"), Path.Combine("history", "2020-13-01.jsonl"), Path.Combine("history", "notes.txt") };
        string[] go = { Path.Combine("history", Day(90) + ".jsonl"), Path.Combine("history", "2020-01-01.jsonl"), Bot(90), Bot(400) };
        foreach (string name in stay.Concat(go)) { File.WriteAllText(Path.Combine(logs, name), "x"); }
        Equal(4, History.Clean(logs, 90, today.AddHours(13)));
        Equal("", string.Join(", ", stay.Where(name => !File.Exists(Path.Combine(logs, name)))));
        Equal("", string.Join(", ", go.Where(name => File.Exists(Path.Combine(logs, name)))));
        Equal(0, History.Clean(Path.Combine(Root, "nothing here"), 90, today));

        Equal(90, History.ReadDays(settings, out string problem)); Equal(null, problem);
        History.SaveDays(settings, 14);
        Equal(14, History.ReadDays(settings, out problem)); Equal("{\"days\":14}", File.ReadAllText(settings));
        foreach (string bad in new[] { "", "{}", "{\"days\":0}", "{\"days\":-5}", "{\"days\":731}", "{\"days\":\"many\"}", "{\"days\":9", "null" })
        {
            File.WriteAllText(settings, bad);
            Equal(bad + " ", bad + " " + History.ReadDays(settings, out problem)); Equal(false, string.IsNullOrEmpty(problem));
        }
    }

    static void Signatures()
    {
        if (!OperatingSystem.IsWindows()) { return; }

        string signed = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location), "..", "..", "..", "dotnet.exe"));
#pragma warning disable SYSLIB0057
        using var certificate = new System.Security.Cryptography.X509Certificates.X509Certificate2(System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(signed));
#pragma warning restore SYSLIB0057
        string publisher = certificate.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName, false), changed = Path.Combine(Root, "changed.exe"), unsigned = Path.Combine(Root, "unsigned.exe");
        SignedFile.Check(signed, publisher);

        string Refused(string file, string who)
        {
            try { SignedFile.Check(file, who); return "nothing"; }
            catch (InvalidDataException e) { return e.Message; }
        }
        byte[] bytes = File.ReadAllBytes(signed);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(changed, bytes);
        File.WriteAllBytes(unsigned, new byte[5000]);
        Equal($"dotnet.exe is signed by {publisher} and not by Oracle America, Inc., so it isn't started.", Refused(signed, "Oracle America, Inc."));
        Equal(true, Refused(changed, publisher).StartsWith("changed.exe has no valid signature"));
        Equal(true, Refused(unsigned, publisher).StartsWith("unsigned.exe has no valid signature"));
    }

    static void HistoryRights()
    {
        if (!OperatingSystem.IsWindows()) { return; }

        string outside = Path.Combine(Path.GetTempPath(), "wgsm-history-" + Guid.NewGuid().ToString("N")), logs = Path.Combine(outside, "logs");
        LikeADrive(outside);
        try
        {
            string old = Path.Combine(logs, "L20270101-DiscordBot.log"), log = Path.Combine(logs, "L20270104.log");
            Fill(old); Fill(log); int open = Others(log); Equal(true, open != 0); Equal(open, Others(old));
            var now = new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);
            Equal("", string.Join("; ", History.Write(logs, new History.Entry { What = "start", By = "window", Result = "done" }, now).Concat(History.WriteBotLog(logs, "x", now.DateTime))));
            foreach (string path in new[] { History.GetFolder(logs), Path.Combine(History.GetFolder(logs), "2027-01-04.jsonl"), Path.Combine(logs, "L20270104-DiscordBot.log") }) { Equal(path + " 0", path + " " + Others(path)); }

            // The ones from older versions follow at the next start, the normal log stays as it is
            PrivateFiles.Protect(outside);
            Equal(0, Others(old)); Equal(open, Others(log));
        }
        finally { Directory.Delete(outside, true); }
    }

    static void SecretFiles()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wgsm-private-" + Guid.NewGuid().ToString("N"));
        Equal(0, PrivateFiles.Protect(folder).Count); // Nothing there yet
        string bot = Path.Combine(folder, "configs", "discordbot"), token = Path.Combine(bot, "token.txt"), login = Path.Combine(folder, "bin", "steamcmd", "userData.txt");
        Directory.CreateDirectory(bot); Directory.CreateDirectory(Path.GetDirectoryName(login));
        File.WriteAllText(token, "one"); File.WriteAllText(login, "two");
        try
        {
            var errors = PrivateFiles.Protect(folder);
            if (!OperatingSystem.IsWindows()) { Equal(true, errors.Count > 0); Equal("one", File.ReadAllText(token)); return; } // An error doesn't throw

            Equal("", string.Join("; ", errors));
            var me = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            string[] Readers(string file) => new FileInfo(file).GetAccessControl().GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier))
                .Cast<System.Security.AccessControl.FileSystemAccessRule>().Select(rule => rule.IdentityReference.Value).Distinct().ToArray();
            string[] allowed = { "S-1-5-32-544", "S-1-5-18", me };
            Equal("", string.Join(", ", Readers(token).Except(allowed)));
            Equal("", string.Join(", ", Readers(login).Except(allowed)));

            // Reading, writing and new files go on as before
            Equal("one", File.ReadAllText(token));
            File.WriteAllText(token, "three"); Equal("three", File.ReadAllText(token));
            File.WriteAllText(Path.Combine(bot, "new.txt"), "x");
            Equal("", string.Join(", ", Readers(Path.Combine(bot, "new.txt")).Except(allowed)));

            // An account that the admin lets in stays in
            var info = new FileInfo(login); var security = info.GetAccessControl();
            security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(new System.Security.Principal.SecurityIdentifier("S-1-5-19"), System.Security.AccessControl.FileSystemRights.Read, System.Security.AccessControl.AccessControlType.Allow));
            info.SetAccessControl(security);
            Equal(0, PrivateFiles.Protect(folder).Count);
            Equal(true, Readers(login).Contains("S-1-5-19"));
        }
        finally { Directory.Delete(folder, true); }
    }

    const InheritanceFlags All = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
    const int Reading = (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize);

    static FileSystemAccessRule Rule(string who, int rights, AccessControlType type = AccessControlType.Allow) => new FileSystemAccessRule(new SecurityIdentifier(who), (FileSystemRights)rights, All, PropagationFlags.None, type);
    static FileSystemSecurity Rights(string path) => Directory.Exists(path) ? new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access) : new FileInfo(path).GetAccessControl(AccessControlSections.Access);
    static string RightsText(string path) => Rights(path).GetSecurityDescriptorSddlForm(AccessControlSections.Access);
    static void Fill(string file) { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, "x"); }

    // What everybody on the PC may do there
    static int Others(string path)
    {
        string[] others = { "S-1-1-0", "S-1-5-11", "S-1-5-32-545", "S-1-5-4" };
        return Rights(path).GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Where(rule => others.Contains(rule.IdentityReference.Value)).Aggregate(0, (sum, rule) => sum | (int)rule.FileSystemRights);
    }

    // The rights of a drive: users read, and signed-in users create and change
    static void LikeADrive(string folder)
    {
        var drive = new DirectorySecurity();
        drive.SetAccessRuleProtection(true, false);
        foreach (var (who, rights) in new[] { ("S-1-5-32-544", 0x1F01FF), ("S-1-5-18", 0x1F01FF), ("S-1-5-32-545", 0x1200A9), ("S-1-5-11", 0x1301BF) }) { drive.AddAccessRule(Rule(who, rights)); }
        Directory.CreateDirectory(folder).SetAccessControl(drive);
    }

    static void Junction(string link, string target)
    {
        Directory.CreateDirectory(target);
        using (var cmd = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, RedirectStandardOutput = true })) { cmd.WaitForExit(); Equal(0, cmd.ExitCode); }
    }

    // Other users of the PC can't write next to the program, and what's in the game servers keeps its rights
    static void SharedFolder()
    {
        if (!OperatingSystem.IsWindows()) { return; }

        string outside = Path.Combine(Path.GetTempPath(), "wgsm-shared-" + Guid.NewGuid().ToString("N")), folder = Path.Combine(outside, "WindowsGSM");
        string In(params string[] parts) => Path.Combine(new[] { folder }.Concat(parts).ToArray());
        string Plain(string path) => RightsText(path).Replace("D:PAI", "D:").Replace("D:P", "D:").Replace("D:AI", "D:").Replace(";ID;", ";;").Replace("OICIID", "OICI");
        LikeADrive(outside);
        try
        {
            string exe = In("WindowsGSM.exe"), plugin = In("plugins", "Game.cs", "Game.cs"), steam = In("bin", "steamcmd", "steamcmd.exe"), general = In("configs", "general.txt");
            string settings = In("servers", "7", "configs", "WindowsGSM.cfg"), schedule = In("servers", "7", "configs", "Crontab", "tasks.csv"), game = In("servers", "7", "serverfiles", "deep", "game.exe");
            string backup = In("backups", "7", "backup.zip"), own = In("My tools", "tool.txt"), note = In("servers", "Notes", "note.txt"), log = In("logs", "latest.log"), serverLog = In("servers", "7", "logs", "L1.log");
            foreach (string file in new[] { exe, plugin, steam, general, settings, schedule, game, backup, own, note, log, serverLog }) { Fill(file); }
            string[] kept = { game, In("servers", "7", "serverfiles"), In("My tools"), own, In("servers", "Notes"), note, In("logs"), log, serverLog };
            string[] before = kept.Select(Plain).ToArray();

            Equal("", string.Join("; ", PrivateFiles.Protect(folder)));
            foreach (string path in new[] { folder, exe, In("plugins"), plugin, In("bin"), steam, In("configs"), general, In("servers"), In("servers", "7") }) { Equal(path + " 0", path + " " + (Others(path) & ~Reading)); Equal(Reading, Others(path) & Reading); }
            foreach (string path in new[] { In("servers", "7", "configs"), settings, schedule, In("backups"), backup }) { Equal(0, Others(path)); }
            Equal(string.Join("\n", before), string.Join("\n", kept.Select(Plain)));

            // New files: closed next to the program, in plugins and next to the servers, open in the game server
            foreach (string file in new[] { In("update.json"), In("plugins", "New.cs", "New.cs"), In("servers", "99", "configs", "WindowsGSM.cfg") }) { Fill(file); Equal(0, Others(file) & ~Reading); }
            Directory.Delete(In("servers", "99"), true);
            string save = In("servers", "7", "serverfiles", "save.txt"); Fill(save); Equal(true, (Others(save) & ~Reading) != 0);
            File.WriteAllText(exe, "new"); File.Move(exe, exe + ".old"); File.Delete(exe + ".old"); Fill(exe);

            // A new server
            Fill(In("servers", "8", "configs", "WindowsGSM.cfg")); Directory.CreateDirectory(In("servers", "8", "serverfiles"));
            Equal("", string.Join("; ", PrivateFiles.ProtectServer(In("servers", "8"))));
            Equal(0, Others(In("servers", "8", "configs", "WindowsGSM.cfg"))); Equal(0, Others(In("servers", "8", "serverfiles")) & ~Reading);

            // The next start changes nothing, also not what the admin opened again. It only says so.
            foreach (string path in new[] { "plugins", "bin", "configs", "servers" })
            {
                var opened = new DirectoryInfo(In(path)).GetAccessControl(AccessControlSections.Access);
                opened.AddAccessRule(Rule("S-1-5-32-545", (int)FileSystemRights.Modify));
                new DirectoryInfo(In(path)).SetAccessControl(opened);
            }
            string[] every = Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories).Append(folder).ToArray();
            string state = string.Join("\n", every.Select(RightsText));
            var notices = PrivateFiles.Protect(folder);
            Equal(4, notices.Count); Equal(true, notices.All(n => n.StartsWith("Other users of this PC can change this.")));
            Equal(state, string.Join("\n", every.Select(RightsText)));
        }
        finally { Directory.Delete(outside, true); }
    }

    // Links: the folder they point to counts. And what somebody set by hand before stays, the log says so.
    static void SharedFolderByHand()
    {
        if (!OperatingSystem.IsWindows()) { return; }

        string outside = Path.Combine(Path.GetTempPath(), "wgsm-links-" + Guid.NewGuid().ToString("N")), folder = Path.Combine(outside, "real"), link = Path.Combine(outside, "WindowsGSM"), other = Path.Combine(outside, "other");
        string In(params string[] parts) => Path.Combine(new[] { folder }.Concat(parts).ToArray());
        LikeADrive(outside);
        try
        {
            foreach (string file in new[] { In("WindowsGSM.exe"), In("servers", "7", "configs", "WindowsGSM.cfg"), In("servers", "7", "serverfiles", "a.txt"), Path.Combine(other, "server", "configs", "WindowsGSM.cfg"), Path.Combine(other, "server", "serverfiles", "b.txt"), Path.Combine(other, "world", "c.txt") }) { Fill(file); }
            foreach (string name in new[] { "backups", "plugins", "bin", "configs" }) { Junction(In(name), Path.Combine(other, name)); Fill(Path.Combine(other, name, "file.txt")); }
            Junction(link, folder); Junction(In("servers", "8"), Path.Combine(other, "server")); Junction(In("servers", "7", "serverfiles", "world"), Path.Combine(other, "world"));
            int open = Others(Path.Combine(other, "world", "c.txt")); Equal(true, (open & ~Reading) != 0);

            Equal("", string.Join("; ", PrivateFiles.Protect(link)));
            foreach (string path in new[] { folder, In("WindowsGSM.exe"), Path.Combine(other, "plugins", "file.txt"), Path.Combine(other, "bin"), Path.Combine(other, "configs", "file.txt"), Path.Combine(other, "server") }) { Equal(path + " 0", path + " " + (Others(path) & ~Reading)); }
            foreach (string path in new[] { Path.Combine(other, "backups"), Path.Combine(other, "backups", "file.txt"), Path.Combine(other, "server", "configs", "WindowsGSM.cfg"), In("servers", "7", "configs", "WindowsGSM.cfg") }) { Equal(0, Others(path)); }
            foreach (string path in new[] { Path.Combine(other, "world", "c.txt"), Path.Combine(other, "server", "serverfiles", "b.txt"), In("servers", "7", "serverfiles", "a.txt") }) { Equal(open, Others(path)); }
            Equal("", string.Join("; ", PrivateFiles.Protect(link)));

            // Separated by hand before the first start, and a rule from above that forbids something
            folder = Path.Combine(outside, "by hand");
            foreach (string file in new[] { In("WindowsGSM.exe"), In("servers", "7", "configs", "WindowsGSM.cfg"), In("servers", "7", "serverfiles", "a.txt") }) { Fill(file); }
            var server = new DirectoryInfo(In("servers", "7")); var security = server.GetAccessControl(AccessControlSections.Access);
            security.AddAccessRule(Rule("S-1-5-19", (int)FileSystemRights.Write, AccessControlType.Deny)); server.SetAccessControl(security);
            var files = new DirectoryInfo(In("servers", "7", "serverfiles")); security = files.GetAccessControl(AccessControlSections.Access);
            security.AddAccessRule(Rule("S-1-5-19", (int)FileSystemRights.Modify)); files.SetAccessControl(security);
            foreach (string path in new[] { folder, In("servers", "7", "configs") })
            {
                security = new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access); security.SetAccessRuleProtection(true, true); new DirectoryInfo(path).SetAccessControl(security);
            }

            string[] Order() => new RawSecurityDescriptor(RightsText(files.FullName)).DiscretionaryAcl.Cast<CommonAce>().Select(ace => $"{ace.AceQualifier} {ace.SecurityIdentifier} {ace.AccessMask:X}").ToArray();
            string order = string.Join("\n", Order()), root = RightsText(folder);
            var notices = PrivateFiles.Protect(folder);
            Equal($"Other users of this PC can read this. Its rights were set by hand, so WindowsGSM leaves them alone. {In("servers", "7", "configs")}\nOther users of this PC can change this. Its rights were set by hand, so WindowsGSM leaves them alone. {folder}", string.Join("\n", notices));
            Equal(root, RightsText(folder)); Equal(order, string.Join("\n", Order()));
            Fill(In("servers", "7", "new.txt")); Equal(0, Others(In("servers", "7", "new.txt")) & ~Reading);
        }
        finally
        {
            // The links first, without administrator rights Windows doesn't delete them along with the folder
            folder = Path.Combine(outside, "real");
            foreach (string path in new[] { link, In("backups"), In("plugins"), In("bin"), In("configs"), In("servers", "8"), In("servers", "7", "serverfiles", "world") })
            {
                if (new DirectoryInfo(path) is DirectoryInfo made && made.Exists && made.LinkTarget != null) { made.Delete(); }
            }
            try { Directory.Delete(outside, true); } catch (Exception e) { Console.WriteLine($"     (left over: {outside}, {e.Message})"); }
        }
    }

    // A number nobody can read must not delete backups
    static void BackupCount()
    {
        string file = ServerPath.GetServersConfigs("77", "BackupConfig.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        foreach (var (text, count) in new[] { ("5", 5), ("0", int.MaxValue), ("five", int.MaxValue), ("", int.MaxValue) })
        {
            File.WriteAllText(file, $"backuplocation=\"\"\r\nmaximumbackups=\"{text}\"\r\n");
            var config = new BackupConfig("77");
            Equal(count, config.MaximumBackups);
            Equal(count == 5, config.Problem == null);
            Equal(false, config.Unreadable);
        }

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var locked = new BackupConfig("77");
            Equal(true, locked.Unreadable);
            Equal(int.MaxValue, locked.MaximumBackups);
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

    static void Kinds(ConsoleRules rules, ConsoleKind expected, params string[] lines)
    {
        foreach (string line in lines)
        {
            ConsoleKind kind = rules.Classify(line);
            if (kind != expected) throw new Exception($"expected {expected}, got {kind} for: {line}");
        }
    }

    static void NotDebug(ConsoleRules rules, string line)
    {
        if (rules.Classify(line) == ConsoleKind.Debug) throw new Exception($"hidden as debug: {line}");
    }

    static void ConsoleMinecraft()
    {
        foreach (string game in new[] { "Minecraft: Java Edition Server", "Minecraft: NeoForge", "Minecraft: All the Mods 10 (ATM10)" })
        {
            ConsoleRules rules = ConsoleRules.For(game);
            Kinds(rules, ConsoleKind.Error,
                "[18:32:00] [Server thread/ERROR]: Encountered an unexpected exception",
                "[29Dec2026 18:38:00.829] [Server thread/FATAL] [net.minecraft.server.MinecraftServer/]: Failed to start the minecraft server",
                "java.lang.NullPointerException: Cannot invoke \"net.minecraft.world.level.Level.m_46467_()\"",
                "\tat net.minecraft.server.MinecraftServer.tickServer(MinecraftServer.java:912)",
                // looks like the mod list, but isn't
                "\t\tCrash Assistant failed to load 1.11.12 (crash_assistant)",
                "\t\tCrash in 1.11.12 (crash_assistant)",
                "\tCrash Assistant 1.11.12 (crash_assistant)",
                "Caused by: java.io.IOException: Stream closed");
            Kinds(rules, ConsoleKind.Warning,
                "[18:32:00] [Server thread/WARN]: Can't keep up! Is the server overloaded? Running 2500ms or 50 ticks behind",
                "[29Dec2026 18:38:00.829] [main/WARN] [mixin/]: Reference map 'x.refmap.json' could not be read");
            Kinds(rules, ConsoleKind.Player,
                "[18:32:00] [Server thread/INFO]: Steve joined the game",
                "[18:32:00] [Server thread/INFO]: Steve left the game",
                "[18:32:00] [Server thread/INFO]: <Steve> hello there",
                "[18:32:00] [Server thread/INFO]: [Not Secure] <Steve> hello there",
                "[18:32:00] [Server thread/INFO]: [Not Secure] [Server] Server restarts in 1 minute",
                "[29Dec2026 18:38:00.829] [Server thread/INFO] [net.minecraft.server.MinecraftServer/]: [Not Secure] [Rcon] Server restarts in 1 minute",
                "[18:32:00] [Server thread/INFO]: Steve[/127.0.0.1:50000] logged in with entity id 12 at (1.0, 64.0, 1.0)",
                "[18:32:00] [User Authenticator #1/INFO]: UUID of player Steve is 00000000-0000-0000-0000-000000000000",
                "[18:32:00] [Server thread/INFO]: Steve has made the advancement [Stone Age]",
                // What a player writes or is called makes no error
                "[18:32:00] [Server thread/INFO]: <Steve> look /ERROR] here",
                "[18:32:00] [Server thread/INFO]: [Not Secure] <Steve> [x/FATAL]: error error crash",
                "[18:32:00] [Server thread/INFO]: Error joined the game");
            Kinds(rules, ConsoleKind.Network,
                "[18:32:00] [Server thread/INFO]: Steve lost connection: Disconnected",
                "[18:32:00] [Server thread/INFO]: Starting Minecraft server on *:25565",
                "[18:32:00] [Server thread/INFO]: RCON running on 0.0.0.0:25575",
                "[18:32:00] [RCON Listener #1/INFO]: Thread RCON Client /127.0.0.1 started");
            // The level decides. A line of the level INFO is no error because it has the word in it.
            Kinds(rules, ConsoleKind.Other,
                "[18:32:00] [Server thread/INFO]: Done (12.345s)! For help, type \"help\"",
                "[18:32:00] [Server thread/INFO]: Preparing spawn area: 84%",
                "[18:32:00] [Server thread/INFO]: Saved the game",
                "[18:32:00] [Worker-Main-1/INFO]: Loaded 7 recipes, 0 errors",
                "\t\tCrash Assistant 1.11.12 (crash_assistant)",
                "\t\tCrash Utilities 9.0.4 (crashutilities)",
                "");
            Kinds(rules, ConsoleKind.Debug, "[29Dec2026 18:38:00.829] [main/DEBUG] [mixin/]: 3 errors in the config", "[18:32:00] [main/TRACE]: tick");
        }

        // Bedrock writes the level at the end of the bracket
        ConsoleRules bedrock = ConsoleRules.For("Minecraft: Bedrock Edition Server");
        Kinds(bedrock, ConsoleKind.Other, "[2026-12-29 18:15:18:450 INFO] Server started.");
        Kinds(bedrock, ConsoleKind.Error, "[2026-12-29 18:15:18:450 ERROR] Unable to open the level");
        Kinds(bedrock, ConsoleKind.Warning, "[2026-12-29 18:15:18:450 WARN] Pack has no manifest");
        Kinds(bedrock, ConsoleKind.Player,
            "[2026-12-29 18:15:18:450 INFO] Player connected: Steve, xuid: 1",
            "[2026-12-29 18:15:18:450 INFO] Player disconnected: Steve, xuid: 1");
        Kinds(bedrock, ConsoleKind.Network,
            "[2026-12-29 18:15:18:450 INFO] Accepting clients on [::]:19132",
            "[2026-12-29 18:15:18:450 INFO] Signed in to signaling service successfully");
        Kinds(bedrock, ConsoleKind.Other,
            "[2026-12-29 18:15:18:450 INFO] Profiler config ('bootstrap.json') load result: success=1, errorMessage=(null)",
            "[2026-12-29 18:15:18:450 INFO] Server Telemetry is currently not enabled.");
        if (ReferenceEquals(bedrock, ConsoleRules.For("Minecraft: Java Edition Server"))) throw new Exception("Bedrock has rules of its own");
        Kinds(ConsoleRules.For("Minecraft: Pocket Edition Server (PocketMine-MP)"), ConsoleKind.Player, "2026-12-29 [18:15:18.450] [Server thread/INFO]: Steve joined the game");
        Kinds(ConsoleRules.For("Minecraft: Pocket Edition Server (PocketMine-MP)"), ConsoleKind.Error, "2026-12-29 [18:15:18.450] [Server thread/CRITICAL]: Could not load the plugin, error in line 3");
    }

    static void ConsoleSource()
    {
        foreach (string game in new[] { "Garry's Mod Dedicated Server", "Counter-Strike: Source Dedicated Server", "Team Fortress 2 Dedicated Server", "Half-Life: Opposing Force Dedicated Server" })
        {
            ConsoleRules rules = ConsoleRules.For(game);
            Kinds(rules, ConsoleKind.Error,
                "[ERROR] addons/example/lua/autorun/server/sv_example.lua:12: attempt to index a nil value",
                "  1. unknown - addons/example/lua/autorun/server/sv_example.lua:12",
                "   2. include - [C]:-1",
                "ERROR: Couldn't open file maps/missing.bsp");
            Kinds(rules, ConsoleKind.Warning,
                "WARNING: Port 27015 was unavailable - bound to port 27016 instead",
                "Warning: Unable to open sound/missing.wav for transfer",
                "Failed to load .nav file: Cannot access!",
                "BSP embedded file failed whitelist check",
                "Can't use cheat cvar nav_edit in multiplayer, unless the server has sv_cheats set to 1.");
            Kinds(rules, ConsoleKind.Player,
                "Client \"Alex\" connected (127.0.0.1:27005).",
                "Dropped Alex from server (Disconnect by user.)",
                "Console: Server restarts in 1 minute",
                "Client \"Lua Error\" connected (127.0.0.1:27005).",
                "L 12/29/2026 - 18:00:00: \"Alex<2><STEAM_0:1:1><CT>\" say \"error failed crash\"",
                "L 12/29/2026 - 18:00:00: \"Alex<2><STEAM_0:1:1><>\" entered the game",
                "L 12/29/2026 - 18:00:00: \"Alex<2><STEAM_0:1:1><CT>\" say \"hello\"");
            Kinds(rules, ConsoleKind.Network,
                "Network: IP 192.0.2.10, mode MP, dedicated Yes, ports 27015 SV / 45565 CL",
                "Connection to Steam servers successful.",
                "   VAC secure mode is activated.",
                "WS: No +host_workshop_collection or it is invalid!",
                "Mounted 0 of 0 workshop addons!",
                "Adding master server 198.51.100.7:27015");
            Kinds(rules, ConsoleKind.Other,
                "Using map cycle file cfg/mapcycle.txt.",
                "'banned_user.cfg' not present; not executing.",
                "No account token specified; logging into anonymous game server account.  (Use sv_setsteamaccount to login to a persistent account.)",
                "Executing dedicated server config file server.cfg",
                "\"host_workshop_collection\" = \"\"",
                // Addons are listed by name at the start, and a name is no error
                "[DOWNLOADER] [+] 1 Error Hide V2 - (don't stay in T-Pose)",
                "Processing addon 12: Error Hide V2 - (don't stay in T-Pose) (123456789)...",
                "Processing addon 3: Ultimate Workshop Downloader (123456789)...",
                "Adding Filesystem Addon 'addons/voice_chat_graphs'",
                "//  sv_bans.lua              //",
                "//  MODULE: rcon.lua         //");
            Kinds(rules, ConsoleKind.Error,
                "Error! Flag \"$translucent\" is multiply defined in material \"models/example\"!");
            Kinds(rules, ConsoleKind.Network,
                "Attempting to connect to 127.0.0.1 database: example",
                "VCMod: Handshake successful.");
            Kinds(rules, ConsoleKind.Player,
                "Dropped Alex (76561190000000000) from server (Alex timed out)",
                "Dropped Error (76561190000000000) from server (Client left game (Steam auth ticket has been canceled))");
            Kinds(rules, ConsoleKind.Error,
                "[Alex|1|STEAM_0:1:1] Lua Error:",
                "[Example] sound.Add called without anything in the 'name' key! (or wrong type?)",
                "[Example] gamemodes/example/weapon.lua:1: Tried to use a NULL entity!",
                "[ERROR] AddCSLuaFile: Couldn't find 'weapons/example/shared.lua'");
            Kinds(rules, ConsoleKind.Debug,
                "[Ability:Debug] Applying power: add_armor to player: Alex",
                "    Mounted!",
                "Error in .VMT file: error parsing vector element \"x\" in \"example\"",
                "KeyValues Error: RecursiveLoadFromBuffer:  got EOF instead of keyname in file materials/example.vmt",
                "Error! Variable \"$alpha\" is multiply defined in material \"example\"!",
                "qhull precision error: Only 4 facets remain.  Can not merge another",
                "pair.  The convexity constraints may be too strong.  Reduce the",
                "magnitude of 'Cn' or increase the magnitude of 'An'.  For example,",
                "try 'C-0.001' instead of 'C-0.1' or 'A-0.999' instead of 'A-0.9'.");
            Kinds(rules, ConsoleKind.Error,
                "KeyValues Error: LoadFromBuffer: missing { in file cfg/example.txt",
                "ERROR: Trying to derive entity example from non existant entity base_gmodentity!");
        }

        SourceChat();
    }

    // Chat has nothing but the name in front, so the console has to remember who is on the server
    static void SourceChat()
    {
        var lines = new ConsoleLines { Rules = ConsoleRules.For("Garry's Mod Dedicated Server") };
        void Is(ConsoleKind kind, string line)
        {
            lines.Add(line);
            if (lines.KindAt(lines.Count - 1) != kind) throw new Exception("expected " + kind + ", got " + lines.KindAt(lines.Count - 1) + " for: " + line);
        }

        Is(ConsoleKind.Error, "Alex: got an error, crash incoming");
        lines.Clear();
        Is(ConsoleKind.Player, "Client \"Alex\" connected (127.0.0.1:27005).");
        Is(ConsoleKind.Player, "Client \"[MF] Sam: the 2nd\" connected (127.0.0.1:27005).");
        Is(ConsoleKind.Player, "Client \"Error\" connected (127.0.0.1:27005).");
        lines.Clear();
        Is(ConsoleKind.Player, "Alex: got an error, crash incoming");
        Is(ConsoleKind.Player, "*DEAD* Alex: fatal error lol");
        Is(ConsoleKind.Player, "*DEAD* (TEAM) Alex: warning, he's behind you");
        Is(ConsoleKind.Player, "(TEAM) Alex: that failed");
        Is(ConsoleKind.Player, "[MF] Sam: the 2nd: error: 404");
        Is(ConsoleKind.Player, "Alex found and killed Error");
        Is(ConsoleKind.Player, "Alex suicided!");
        if (lines.Errors != 0 || lines.Warnings != 0) throw new Exception("Chat was counted as an error or warning");

        // real errors stay red, also when they name a player
        Is(ConsoleKind.Error, "Addon: error while loading the data of Alex");
        Is(ConsoleKind.Error, "Error: no data for Alex: failed");
        Is(ConsoleKind.Error, "Alexander: error in line 3");
        Is(ConsoleKind.Error, "ERROR! Alex: no such file");

        // the error of a player comes in two lines and counts once
        lines.Clear();
        lines.Add("[Alex|1|STEAM_0:1:1] Lua Error:");
        lines.Add("[Example] sound.Add called without anything in the 'name' key! (or wrong type?)");
        lines.Add("  1. Add - lua/includes/modules/sound.lua:1");
        lines.Add("   2. unknown - gamemodes/example/init.lua:1");
        if (lines.Errors != 1) throw new Exception("The Lua error of a player counted " + lines.Errors + " times");
        lines.Add("[Alex|1|STEAM_0:1:1] Lua Error:");
        lines.Add("[Alex|1|STEAM_0:1:1] Lua Error:");
        lines.Add("Alex: hi");
        if (lines.Errors != 3) throw new Exception("Every Lua error counts, not " + lines.Errors);

        // the crosses behind the numbers
        lines.Add("[WARNING] example");
        int kept = lines.Count;
        lines.ResetErrors();
        if (lines.Errors != 0 || lines.NewErrors != 0 || lines.Warnings != 1 || lines.Count != kept) throw new Exception("Resetting the errors touches more than their number");
        lines.ResetWarnings();
        lines.Add("ERROR: example");
        if (lines.Errors != 1 || lines.NewErrors != 1 || lines.Warnings != 0) throw new Exception("Counting goes on from 0 after a reset");

        // players who joined before WindowsGSM was opened
        var later = new ConsoleLines { Rules = ConsoleRules.For("Garry's Mod Dedicated Server") };
        later.KnowPlayer("Robin");
        later.Add("Robin: error");
        if (later.Errors != 0) throw new Exception("A player from earlier isn't known");

        // other games don't write chat like this
        var other = new ConsoleLines { Rules = ConsoleRules.General };
        other.KnowPlayer("Robin");
        other.Add("Robin: error");
        if (other.Errors != 1) throw new Exception("Only Source games have this kind of chat");
    }

    static void ConsoleZomboid()
    {
        ConsoleRules rules = ConsoleRules.For("Project Zomboid Dedicated Server");
        Kinds(rules, ConsoleKind.Error,
            "ERROR: General     , 1766000000000> 0> ExceptionLogger.logException> Exception thrown java.lang.RuntimeException",
            "\tat zombie.network.GameServer.main(GameServer.java:700)");
        Kinds(rules, ConsoleKind.Warning, "WARN : Mod         , 1766000000000> 0> ZomboidFileSystem.loadModAndRequired> required mod \"x\" not found");
        Kinds(rules, ConsoleKind.Network, "LOG  : Network     , 1766000000000> 0> [29-12-26 18:00:00.000] > ConnectionManager: [RakNet] \"new-incoming-connection\"");
        // Build 42 writes the frame and the time since the start instead
        Kinds(rules, ConsoleKind.Error,
            "ERROR: General      f:0 st:2,308,833> ExceptionLogger.logException> Exception thrown",
            "ERROR: General      f:12 st:1,002,308,833 the save could not be read");
        Kinds(rules, ConsoleKind.Warning,
            "WARN : General      f:0 st:2,308,833 the option is unknown",
            "WARN : Lua          f:0 st:2,308,833 the file failed to load",
            "WARN : Mod          f:0 st:2,308,833 cannot find the mod",
            "WARN : ActionSystem f:1200 st:2,308,833 no action for this state");
        Kinds(rules, ConsoleKind.Network,
            "LOG  : Network      f:0 st:2,308,833> a client connected",
            "LOG  : General      f:0 st:2,308,833> RCON: listening on port 27015",
            "LOG  : General      f:0 st:2,321,111> RCON: password doesn't match");
        Kinds(rules, ConsoleKind.Other,
            "LOG  : General      f:0 st:2,308,833> the map has a warning sign",
            "LOG  : Mod          f:0 st:2,308,833> loaded for every player",
            "LOG  : Lua          f:1200 st:2,308,833> the player list is empty");
        Kinds(rules, ConsoleKind.Other,
            "LOG  : General     , 1766000000000> 0> *** SERVER STARTED ****",
            "LOG  : Lua         , 1766000000000> 0> Loading: media/lua/shared/a.lua");
    }

    static void ConsoleDayZ()
    {
        foreach (string game in new[] { "DayZ Dedicated Server", "Arma 3 Dedicated Server" })
        {
            ConsoleRules rules = ConsoleRules.For(game);
            Kinds(rules, ConsoleKind.Error,
                "18:00:00 !!! [CE][Point] Missing position for event",
                "18:00:00 SCRIPT    (E): NULL pointer to instance",
                "18:00:00 Error: file not found",
                " 0:00:12.345  WORLD     (E): Error while loading the object",
                " 0:00:12.345 !!! [CE][Storage] the file failed to load");
            // A warning stays one when its text has "error" or "cannot" in small letters
            Kinds(rules, ConsoleKind.Warning,
                "18:00:00 SCRIPT    (W): unused variable",
                "18:00:00.123 Warning: CfgWeapons missing in PreloadConfig - may slow down vehicle creation",
                "18:00:00.123 [CE] :: WARNING :: Preset (cargo) with name 'X' was not found.",
                "Warning Message: Cannot open object dz\\x\\y.p3d",
                " 0:00:12.345 Warning Message: Sound: error, cannot load the sample",
                " 0:00:12.345 Warning Message: The picture was not found",
                " 0:00:12.345 [CE][Hive] :: warning: the group was not found");
            Kinds(rules, ConsoleKind.Network,
                " 0:00:12.345  NETWORK      : the player data was sent",
                "18:00:00 BattlEye Server: Initialized (v1.220)",
                "18:00:00 BattlEye Server: Player #0 Alex (127.0.0.1:50000) connected",
                "BattlEye Server: Player #1 Error connected");
            Kinds(rules, ConsoleKind.Player,
                "18:00:00 Player Alex connected (id=abc).",
                "18:00:00 Player Alex disconnected.",
                // What a player writes or is called makes no error
                "Player Error404 connected (id=xyz)",
                "(Global) Alex: help me!!!",
                "18:00:00 (Global) Alex: Can't find the trader",
                "BattlEye Server: (Side) Alex: ERROR: lol",
                "18:00:00.123 [LoginMachine]: Add player Error (1234567 127.0.0.1)",
                "18:00:00.123 [Login]: Adding player Error (1234567) to login queue at position 0",
                "18:00:00.123 [StateMachine]: Player Crash (dpnid 1234567 uid ) Entering WaitAuthPlayerLoginState",
                " 8:00:00.123 [Disconnect]: Start script disconnect 1234567 (dbCharacterId 1 dbPlayerId 1) logoutTime 15",
                "18:00:00.123 SCRIPT       : [Logout]: Player abcABC123_-= finished",
                "18:00:00.123  SCRIPT       : Player \"The Error\" (steamid=1) initiated disconnect process...",
                "18:00:00.123  SCRIPT       : [VPPAT] Player \"Crash\" (steamId=1) connected to server!",
                "18:00:00.123 Player \"Error\" (steamID=1 pos=<1.0, 2.0, 3.0>) is connected",
                "18:00:00.123 Player Crash (id=abc pos=<1.0, 2.0, 3.0>) has connected.",
                "18:00:00.123 Player Error (id=abc) connecting",
                "18:00:00.123  SCRIPT       : Player \"Error\" (steamid=1) disconnected early from server (EXIT NOW).",
                "18:00:00.123  SCRIPT       : [VPPAT] Player \"Crash\" (steamId=1) aborted logout process [canceledLogout]");
            Kinds(rules, ConsoleKind.Network,
                "18:00:00.123  NETWORK      : Server: SetClientState dpid=1 id=2 name=Error CREATED -> CONNECTED",
                "18:00:00.123  NETWORK      : Server: Player info removed - name Crash, id 2 (total 0 identities, 0 players)",
                "18:00:00.123  NETWORK      : Server: Identity removed - name Can't Aim, id 2 (total 0 identities, 0 players)",
                "18:00:00.123  NETWORK      : Login: Player Error (1234567) preloading at: 1.0 2.0 3.0, yaw: 0.0, new: 0");
            // The list of everybody online, groups, files
            Kinds(rules, ConsoleKind.Other,
                "18:00:00.123  SCRIPT       :  [EXPANSION LOG]: | Player: Error id=abc pos=<1.0, 2.0, 3.0>",
                "18:00:00.123 [StateMachine]: Kick player Crash (dpnid 1 uid ) State WaitAuth",
                "18:00:00.123 [Inputs] Loading inputs cfg \"F:\\x\\Users\\Error\\Server.core.xml\"",
                "18:00:00.123 Respawn: Add player Error (1) to respawn machine",
                "18:00:00.123  SCRIPT       : [Permissions Manager] Admin (Error) (1) Successfully Logged in!");
            // The same places can still report a real error
            Kinds(rules, ConsoleKind.Error, "18:00:00.123 [Login]: ERROR: no answer from the database", "18:00:00.123 SCRIPT    (E): Player \"Alex\" (steamid=1) has no body",
                "18:00:00.123 [StateMachine]: Player Alex (dpnid 1 uid ) State Error (WaitAuth)", "18:00:00.123 Message not sent - error 0, message ID = ffffffff, to 1 (Warning)",
                "18:00:00.123  SCRIPT       : [Mod] ERROR: no data for player Alex (steamid=1)", "18:00:00.123  SCRIPT       : Cannot open \"abc.json\"",
                "18:00:00.123  NETWORK   (E): Server: no name=x");
            Kinds(rules, ConsoleKind.Other, "18:00:00 Mission read.", "18:00:00 Game started.", " 0:00:12.345  SCRIPT       : the module is loaded for every player",
                " 8:32:20.744 Saved 2 players ...",
                "18:00:00.123 [CE][Hive] :: Init sequence finished.",
                "18:00:00.123 [CE][offlineDB] :: Loaded 60 dynamic events 5000 total types.",
                "18:00:00.123 [CE][LootRespawner] (PRIDummy) :: Initially (re)spawned:100, Nominal:21633, Total in Map: 21633 at 12 (sec)");
            // What the game and its mods tell all day long
            Kinds(rules, ConsoleKind.Debug,
                "18:00:00.123  SCRIPT       :  [EXPANSION DEBUG]: ExpansionPartyData<0x1>::OnJoin party The Crash (ID 1) player Error (ID abc)",
                "18:00:00.123  SCRIPT       :  [EXPANSION DEBUG]: X<0x1> ::LoadPlayerData - Loaded player hardline data for player Error[abc]",
                "18:00:00.123     player Error (dpnid = 1234567)", " 8:00:00.123     player Crash (2) (dpnid = 1234567)",
                " 8:29:52.552 NETWORK      : Simulate networked players",
                " 8:29:52.552  NETWORK      : Simulate networked player entity SurvivorM_X:21411",
                " 8:29:52.552   PLAYER       : Player Simulation entity SurvivorM_X:21411",
                " 8:29:52.552    ANIMATION    : Start Weapon command 6, 9",
                " 8:36:47.197 PHYSICS      : Initializing ragdoll NONE",
                " 8:36:48.843 ENTITY       : CreatePhysics entity FAMAS:0",
                " 8:36:48.795 [CE][Links] found 10 total links between groups, of 56",
                " 8:36:48.795 [CE][SpawnRandomLoot] (StaticHeliCrash) :: Type: Wreck_UH1Y, lootmin: 10, lootmax: 15, wanted: 10, deloot: 2, containermaxsum: 15",
                "18:00:00.123 [CE][LoadMap] \"Group\" :: loaded 10 groups, groups failed: 0, largest group range: 1.0",
                " 8:39:47.789 Convex \"component39\" selection faces are less then 4 in x\\airdrop.p3d:geometry",
                " 8:39:47.789 ExpansionAirdropPlane: display_on - unknown animation source enablemonitor",
                " 8:39:47.785 SCRIPT       :  [EXPANSION DEBUG]: ExpansionAirdropPlane::Expansion_GetSpawnPoint - selected spawn point <1.0, 2.0, 3.0>",
                " 8:32:20.737 CHAR_DEBUG - SAVE",
                " 8:32:20.737     player Alex (dpnid = 1234567)",
                " 8:32:20.74      player Error (2) (dpnid = -1234567)",
                " 8:32:20.737     Identity: playerID = 54 , charID = 54",
                " 8:32:20.737     Person  : playerID = 54 , charID = 54",
                "    dpnid 1234567",
                // flaws in mods, only their author can do something about them
                "18:00:00 Warning Message: No entry 'bin\\config.bin/CfgVehicles/x.scope'.",
                " 8:36:48.851 Warning Message: Trying to access error value.",
                " 8:32:21.540 Warning: No components in dz\\x\\pants.p3d:geometry",
                "18:00:00.123  ENTITY    (W): Unknown object class 'pond' (x.p3d)",
                " 8:32:22.438 !!! [CE][Point] Removing 6500.132324, 3577.571777 from Land_BusStation_wall_bench",
                "18:00:00.123 !!! [Inputs] Attempt to insert input twice \"UAStand\"",
                "18:00:00.123 !!! Wrong inventory shape=\"x.p3d\", proxyType=\"Proxycase\", curr_slot=1, props_size=1");
            Kinds(rules, ConsoleKind.Warning,
                "18:00:00.123 !!! [CE][VehicleRespawner] (PRIVehicleBoat) :: Respawning: \"VehicleBoat\" - Failed to spawn the requested amount (0 < 2) within 10 attempts.",
                "18:00:00.123 !!! [CE][DE][SPAWNS] :: [WARNING] :: Skipping entry for non-existing event 'VehicleBus'.",
                " 8:36:48.843  PHYSICS   (E): LODShape: 'mod\\x.p3d' was instanced with interaction layer 'CHARACTER' but now there is an attempt to load it with 'ITEM_LARGE'.",
                "18:00:00.123 [CE][SpawnRandomLoot] (StaticTrain) :: Type: Example :: !!! Sum of container LootMax is lower than event child LootMax (1 < 2)",
                "18:00:00.123  ENTITY    (E): Type 'ExampleType' must be inherited from class 'Building'",
                "18:00:00.123  ANIMATION (E): Can't load @example.anim.xml",
                "18:00:00.123 [CE][Storage] ver:27 stamp:12, valid:NO, name:\"dynamic_001.002\"");
            // Models of DayZ itself, and what mods write about theirs
            Kinds(rules, ConsoleKind.Debug,
                " 0:13:05.246    PHYSICS   (E): LODShape: 'dz\\weapons\\x.p3d' was instanced with interaction layer 'CHARACTER' but now there is an attempt to load it with 'ITEM_LARGE'. Likely mismatching 'physLayer' in Config",
                " 0:01:02.345 Warning Message: Animation source CS_Raw not found in config.bin/CfgVehicles/ExampleMeat/",
                " 0:01:02.345 Warning Message: Animation source hide not found in config.bin/CfgNonAIVehicles/ProxyOptic/",
                " 0:01:02.345    PHYSICS   (W): While attempting to add proxy physics for the selection 'Example', the corresponding bone could not be found in the shape 'mod\\wall.p3d'",
                " 0:01:02.345   PHYSICS   (W): ExampleOptic - PhysShape missing Vertex Data at level 0...",
                " 0:01:02.345 Warn: Shape '???' contains water texture however it does not carry a property \"class=pond\". Consider creating one to speed up the detection!");
            Kinds(rules, ConsoleKind.Error,
                " 0:01:02.345    PHYSICS   (E): LODShape: 'dz\\weapons\\x.p3d' has no geometry",
                " 0:01:02.345    PHYSICS   (E): While attempting to add proxy physics for the selection 'Example', the shape is gone",
                " 0:01:02.345   PHYSICS   (E): ExampleOptic - PhysShape missing Vertex Data at level 0...",
                " 0:01:02.345    MATERIAL  (E): Object dz/characters/x.xob - cannot load material x.emat",
                " 0:01:02.345  WORLD     (E): PRESET LOAD ERROR: Spawnable type 'Example' could not load preset item 'Mag_Example' because it is ignored.");
            Kinds(rules, ConsoleKind.Warning,
                " 0:01:02.345 Warning Message: Cannot open object dz\\x\\y.p3d",
                " 0:01:02.345 Warning Message: Animation source file is broken",
                " 0:01:02.345   PHYSICS   (W): ExampleOptic - PhysShape can't be used",
                " 0:01:02.345 Warn: Shape 'x.p3d' is broken");
            // What Expansion and a trader menu write while players shop
            Kinds(rules, ConsoleKind.Debug,
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::GetLimitByReputation - Level: 5 | Limit: 20",
                " 0:13:08.437    SCRIPT       : ExpansionActionOpenPersonalStorageMenu<0x0000013F9E4F46A0>::OnExecuteServer - Need to have reputation: 0",
                " 0:13:08.437     SCRIPT       : ExpansionActionOpenTraderMenu::OnStartServer - Start",
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::GetLimitByReputation - Start",
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::GetLimitByReputation - Reputation: 120 | Reputation to unlock: 100 | Min value: 5 | Increment: 10",
                " 0:13:08.437    SCRIPT       : ExpansionActionOpenPersonalStorageMenu<0x0000013F9E4F46A0>::OnExecuteServer - Need to be in faction: ",
                " 0:13:08.437    SCRIPT       : ExpansionActionOpenPersonalStorageMenu<0x0000013F9E4F46A0>::OnExecuteServer - Need to complete quest with ID: 0",
                " 0:13:08.437    SCRIPT       : ExpansionActionOpenPersonalStorageMenu<0x0000013F9E4F46A0>::OnExecuteServer - Storage ID: 3",
                " 0:13:08.437  SCRIPT       : ExpansionPersonalStorageContainerItem<0x0000013F9E4F46A0>::SetFromItem - Item: ExpansionDeltapointOptic",
                " 0:13:08.437  SCRIPT       : ExpansionGarageModule<0x0000013F9E4F46A0>::LoadGarageData - Add data from file:$mission:storage_1\\expansion\\garage\\example.json",
                " 0:13:08.440  SCRIPT       : Ammo_762x54 36206 161",
                " 0:13:08.440    SCRIPT       : AKM 23998 191");
            Kinds(rules, ConsoleKind.Error,
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - Failed to read the settings",
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - ERROR: no settings",
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - Cannot open the file",
                " 0:13:08.437  SCRIPT    (E): ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - Level: 5",
                " 0:13:08.440  SCRIPT       : Error 36206 161",
                " 0:13:08.440  SCRIPT    (E): Ammo_762x54 36206 161");
            // In doubt a line stays
            Kinds(rules, ConsoleKind.Other,
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - Couldn't find the file",
                " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - File not found",
                " 0:13:08.437  SCRIPT       : ExpansionActionOpenTraderMenu::OnStartServer - No trader here",
                " 0:13:08.440  SCRIPT       : Ammo_762x54 36206 161 is too much",
                " 0:13:08.440  SCRIPT       : Ammo_762x54 36206",
                " 0:13:08.440  SCRIPT       : The trader has 5 7");
            // Nobody has seen these yet, but they would matter
            foreach (string text in new[] { "File does not exist", "Unable to load", "Invalid zone", "FAILURE", "corrupt data, using defaults", "No trader found", "Errors: 3", "Item: NULL", "Need to be in faction: UnknownFaction", "Storage ID: -1", "Level: 5 | Limit: none", "Start failed", "Add data from file: nothing there" })
            {
                NotDebug(rules, " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings<0x0000013F9E4F46A0>::Load - " + text);
                NotDebug(rules, " 0:13:08.437  SCRIPT       : ExpansionHardlineSettings::Load - " + text);
            }
            foreach (string name in new[] { "Errors", "LoadFailed", "SpawnErrors", "Corrupted", "MISSING", "nullItems", "CrashCount", "NotFound", "Warnings" })
            {
                NotDebug(rules, $" 0:13:08.440  SCRIPT       : {name} 12 3");
            }
            // The same places when something did go wrong
            Kinds(rules, ConsoleKind.Error,
                " 8:00:15.123 ENGINE    (F): Crashed",
                "18:00:00.123 !!! [CE][Storage] Failed to read [Storage] data file \"x\\dynamic_002.002\".",
                "18:00:00.123 ENGINE       : failed to start the job system",
                "18:00:00.123  WORLD        : Error, the map is gone",
                "18:00:00.123 [CE][LoadMap] \"Group\" :: loaded 10 groups, groups failed: 3, largest group range: 1.0",
                "18:00:00.123  PHYSICS   (E): Action selection 'seat_coDriver' was not found in view or fire geometry level of model");
        }
    }

    static void ConsoleWords()
    {
        ConsoleRules rules = ConsoleRules.For("Valheim Dedicated Server");
        if (!ReferenceEquals(rules, ConsoleRules.General) || !ReferenceEquals(ConsoleRules.For(null), ConsoleRules.General)) throw new Exception("an unknown game goes by words");
        Kinds(rules, ConsoleKind.Error,
            "Error: could not load the world",
            "[Error  : Unity Log] NullReferenceException: Object reference not set to an instance of an object",
            "   at System.IO.FileStream..ctor(String path)",
            "Loading the map failed");
        Kinds(rules, ConsoleKind.Warning, "Warning: the save is from an older version", "[Warning: Unity Log] Shader is deprecated");
        Kinds(rules, ConsoleKind.Player, "Alex joined the game", "Player Alex disconnected after 12 minutes");
        Kinds(rules, ConsoleKind.Network, "Connected to Steam", "Listening on port 2456", "Connection timed out");
        Kinds(rules, ConsoleKind.Other, "World saved", "Loaded 120 mods with 0 errors", "Finished with no warnings", "Terrorist team wins", "",
            "Tasks: 12 done, 0 failed", "Error reporting is disabled", "Crash handler installed");
        // Good news about one thing doesn't hide bad news about another
        Kinds(rules, ConsoleKind.Error, "Build finished with 10 errors", "0 warnings, 2 errors", "Crash handler installed a second time: failed", "3 done, 1 failed, 0 errors");
    }

    static void ConsoleTerminalCodes()
    {
        Equal("[2026-12-30 08:26:08] Type help for list of commands.", ConsoleLines.WithoutTerminalCodes("\x1B[39m[2026-12-30 08:26:08] Type help for list of commands."));
        Equal("Error: no map", ConsoleLines.WithoutTerminalCodes("\x1B[1;31mError:\x1B[0m no map\x1B[K\x1B(B"));
        Equal("ready", ConsoleLines.WithoutTerminalCodes("\x1B]0;My server\x07ready\x1B[?25h"));
        Equal("[39m stays, there's no code in it", ConsoleLines.WithoutTerminalCodes("[39m stays, there's no code in it"));
        Equal("", ConsoleLines.WithoutTerminalCodes("\x1B[2J\x1B[H"));
        if (ConsoleLines.WithoutTerminalCodes(null) != null) throw new Exception("null stays null");
    }

    static void Counts(string game, int errors, int warnings, params string[] text)
    {
        var lines = new ConsoleLines { Rules = ConsoleRules.For(game) };
        foreach (string line in text) lines.Add(line);
        if (lines.Errors != errors || lines.Warnings != warnings) throw new Exception($"expected {errors} errors and {warnings} warnings, got {lines.Errors} and {lines.Warnings} for: {string.Join(" / ", text)}");
        // One sign for each: what counts and what has a sign is the same
        int heads = 0;
        ConsoleLines shown = lines.Only(ConsoleKind.Error), warned = lines.Only(ConsoleKind.Warning);
        for (int i = 0; i < shown.Count; i++) { if (!shown.IsPartAt(i)) heads++; }
        for (int i = 0; i < warned.Count; i++) { if (!warned.IsPartAt(i)) heads++; }
        Equal(errors + warnings, heads);
    }

    static void ConsoleTraces()
    {
        const string java = "Minecraft: Java Edition Server", zomboid = "Project Zomboid Dedicated Server", other = "Valheim Dedicated Server";

        // A warning with its exception is one warning and no error
        Counts(java, 0, 1, "[18:00:00] [Server thread/WARN]: Failed to save player data", "java.io.IOException: disk full", "\tat a.Save.write(Save.java:10)", "\tat a.Save.run(Save.java:20)", "Caused by: java.io.IOException: disk", "\t... 12 more", "\tSuppressed: java.lang.Exception: closed");
        Counts(zomboid, 0, 1, "WARN : General      f:0 st:2,308,833 something odd", "java.lang.RuntimeException: odd", "\tat zombie.X.y(X.java:1)");
        Counts(zomboid, 1, 0, "ERROR: General      f:0 st:2,308,833> ExceptionLogger.logException> Exception thrown", "java.lang.RuntimeException: bad", "\tat zombie.X.y(X.java:1)");
        Counts(java, 1, 0, "[18:00:00] [Server thread/INFO]: Something happened", "java.lang.RuntimeException: x", "\tat a.B.c(B.java:1)");
        Counts(java, 1, 1, "[18:00:00] [Server thread/WARN]: One", "[18:00:01] [Server thread/ERROR]: Two", "java.lang.RuntimeException: x", "\tat a.B.c(B.java:1)");

        // NeoForge lists all listeners before it says what went wrong. One error, the next exception is a new one.
        string[] listeners = { "[31Dec2026 00:03:41.100] [modloading-worker-0/ERROR] [net.neoforged.bus.EventBus/EVENTBUS]: Exception caught during firing event: Cannot get config value before config is loaded.", "\tIndex: 1", "\tListeners:", "\t\t0: NORMAL", "\t\t1: net.neoforged.bus.EventListenerFactory$onError/0x0000@1c13", "java.lang.IllegalStateException: Cannot get config value before config is loaded.", "\tat a.B.c(B.java:1)" };
        Counts(java, 1, 0, listeners);
        Counts(java, 2, 0, listeners.Concat(new[] { "java.lang.RuntimeException: y", "\tat a.B.c(B.java:1)" }).ToArray());
        Counts(java, 2, 0, listeners.Concat(listeners).ToArray());
        // The first line can name the exception itself. Then the next one below the frames is a new error.
        foreach (string frame in new[] { "\tat TRANSFORMER/minecraft@1.21.1/net.minecraft.server.X.tick(X.java:3)", "\tat LAYER PLUGIN/a@1/a.B.c(B.java:1)", "\tat MC-BOOTSTRAP/a@1/a.B.c(B.java:1)", "\tat a.B.c(B.java:1)" })
            Counts(java, 2, 0, "[18:00:00] [Server thread/ERROR]: java.lang.IllegalStateException: x", frame, "java.lang.RuntimeException: y", frame);
        // Below a warning it stays an error, and in other games too
        Counts(java, 1, 1, "[18:00:00] [Server thread/WARN]: One", "\t0: something", "java.lang.RuntimeException: x", "\tat a.B.c(B.java:1)");
        Counts(other, 2, 0, "[Error  : Unity Log] It broke", "  while loading", "NullReferenceException: news", "  at Game.Player.Update () [0x00000] in <abc>:0");

        // Exceptions one after the other, with nothing in between, are errors of their own
        Counts(other, 2, 0, "NullReferenceException: first", "  at Game.Player.Update () [0x00000] in <abc>:0", "NullReferenceException: second", "  at Game.Player.Update () [0x00000] in <abc>:0");
        Counts(other, 2, 0, "NullReferenceException: first", "NullReferenceException: second");
        Counts(java, 2, 0, "java.lang.RuntimeException: x", "\tat a.B.c(B.java:1)", "java.lang.RuntimeException: y", "\tat a.B.c(B.java:1)");
        // Outside of Java an exception below a warning can be news of its own
        Counts(other, 1, 1, "[Warning: Unity Log] Shader is old", "NullReferenceException: news", "  at Game.Player.Update () [0x00000] in <abc>:0");
        Counts(other, 1, 0, "[Error  : Unity Log] It broke", "System.IO.IOException: disk", "   at System.IO.FileStream..ctor(String path)");
    }

    static void ConsoleCounts()
    {
        var lines = new ConsoleLines { Rules = ConsoleRules.For("Minecraft: Java Edition Server") };
        lines.Add("[18:00:00] [Server thread/INFO]: Starting");
        lines.Add("[18:00:01] [Server thread/ERROR]: Encountered an unexpected exception");
        lines.Add("java.lang.IllegalStateException: Boom");
        lines.Add("\tat net.minecraft.server.MinecraftServer.tickServer(MinecraftServer.java:912)");
        lines.Add("\tat java.base/java.lang.Thread.run(Thread.java:1583)");
        lines.Add("Caused by: java.io.IOException: Stream closed");
        lines.Add("\t... 3 more");
        lines.Add("[18:00:02] [Server thread/ERROR]: A second one");
        lines.Add("[18:00:02] [Server thread/ERROR]: And a third right behind it");
        lines.Add("[18:00:03] [Server thread/WARN]: Can't keep up!");
        lines.Add("[18:00:04] [Server thread/INFO]: Steve joined the game");
        Equal(3, lines.Errors);
        Equal(1, lines.Warnings);
        Equal(3, lines.NewErrors); // nobody has looked yet
        Equal(ConsoleKind.Error, lines.KindAt(6)); // "... 3 more" still belongs to the error
        Equal(8, lines.Only(ConsoleKind.Error).Count);
        Equal(1, lines.Only(ConsoleKind.Player).Count);
        Equal(11, lines.Only(ConsoleKind.Other).Count); // all lines

        // One sign for each error that was counted: the first line of an error is its head, the rest are parts
        ConsoleLines errors = lines.Only(ConsoleKind.Error);
        int heads = 0;
        for (int i = 0; i < errors.Count; i++) { if (!errors.IsPartAt(i)) heads++; }
        Equal(3, heads);
        Equal(false, lines.IsPartAt(0));
        Equal(true, lines.IsPartAt(6));

        // The console moves on, the errors stay readable
        for (int i = 0; i < ConsoleLines.MaxLines + 20; i++) { lines.Add("[18:10:00] [Server thread/INFO]: Preparing spawn area: " + i); }
        Equal(ConsoleLines.MaxLines, lines.Count);
        Equal(ConsoleKind.Other, lines.KindAt(0));
        Equal(8, lines.Only(ConsoleKind.Error).Count);
        Equal(3, lines.Errors);

        // A reader gets what is new, with the kinds
        long number = 0; var kinds = new List<ConsoleKind>(); var parts = new List<bool>();
        Equal(8, lines.Only(ConsoleKind.Error).ReadFrom(ref number, kinds, parts).Count);
        Equal(8, kinds.Count);
        Equal(8, parts.Count);
        Equal(5, parts.FindAll(part => part).Count);
        // Looking at the console takes its errors out of the news, the count above the console stays
        lines.Seen();
        Equal(0, lines.NewErrors);
        Equal(3, lines.Errors);
        lines.Add("[18:11:00] [Server thread/ERROR]: Late");
        Equal(1, lines.NewErrors);
        Equal(4, lines.Errors);
        kinds.Clear();
        Equal("[18:11:00] [Server thread/ERROR]: Late", lines.Only(ConsoleKind.Error).ReadFrom(ref number, kinds)[0]);
        Equal(ConsoleKind.Error, kinds[0]);

        // A cleared console starts over, also for what was seen
        lines.Seen();
        lines.Clear();
        Equal(0, lines.Errors);
        Equal(0, lines.NewErrors);
        lines.Add("[18:12:00] [Server thread/ERROR]: After the clear");
        Equal(1, lines.NewErrors);
        lines.Clear();
        Equal(0, lines.Only(ConsoleKind.Error).Count);
        Equal(0, lines.Count);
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

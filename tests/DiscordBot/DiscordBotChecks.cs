// Runs the real Discord bot of the program against a local stand-in for Discord
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM;
using WindowsGSM.Core;
using WindowsGSM.DiscordBot;
using WindowsGSM.Functions;

static class DiscordBotChecks
{
    const string FULL = "200", LIMITED = "300", STRANGER = "500";
    static readonly FakeDiscord Discord = new FakeDiscord();
    static readonly ServerCore Core = ServerCore.Current;
    static int _failed, _id;

    static void Check(string what, bool ok, string details = "")
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(ok ? "" : " | " + details)}");
        if (!ok) { _failed++; }
    }

    static async Task<int> Main()
    {
        // WPF normally knows the addresses of built-in pictures
        UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        Core.Add("1", "Zombies", "Stopped");
        Core.Add("2", "Blocks", "Started");
        Core.Add("3", "Vikings", "Started");
        Core.Add("9", "Broken", "Started");

        var bot = new Bot();
        string folder = ServerPath.Get(ServerPath.FolderName.Configs, "discordbot");
        File.WriteAllText(Path.Combine(folder, "adminIDs.txt"), $"{FULL} 0\n{LIMITED} 1,3");
        // Only has to look like a token, the first part is the ID of the bot
        Configs.SetBotToken(Convert.ToBase64String(Encoding.UTF8.GetBytes(FakeDiscord.APP)).TrimEnd('=') + "." + new string('a', 6) + "." + new string('b', 38));

        bot.Connection.RestClientProvider = _ => Discord;
        bot.Connection.WebSocketProvider = () => Discord;

        string gaveUp = null;
        bot.GaveUp = reason => gaveUp = reason;
        await bot.Start();
        await Until(() => Count("/commands") > 0 && Count("PATCH users/@me") > 0);

        // Registration
        string registered = Requests("/commands").FirstOrDefault().Body ?? "[]";
        using (var json = JsonDocument.Parse(registered))
        {
            var commands = json.RootElement.EnumerateArray().ToList();
            var names = commands.Select(c => c.GetProperty("name").GetString()).OrderBy(n => n).ToArray();
            Check("All commands are registered", names.SequenceEqual(new[] { "backup", "check", "list", "restart", "send", "sendr", "start", "stats", "stop", "stopall", "update" }), string.Join(",", names));
            Check("Discord accepts the names", names.All(n => Regex.IsMatch(n, "^[a-z0-9_-]{1,32}$")));
            Check("Every command and option has a description", !registered.Contains("\"description\":\"\"") && commands.All(c => c.GetProperty("description").GetString().Length <= 100));
        }

        await Discord.Ready();
        await Task.Delay(300);
        Check("A new connection doesn't register or rename again", Count("/commands") == 1 && Count("PATCH users/@me") == 1, string.Join(" ; ", Requests("").Select(r => r.Method + " " + r.Endpoint).Concat(Core.Log)));

        // Permissions
        string answer = await Slash(LIMITED, "stop", "2");
        Check("A limited admin can't stop a foreign server", answer.Contains("permission") && !Did("stop 2"), answer);
        answer = await Slash(LIMITED, "stopall");
        Check("A limited admin can't stop all servers", answer.Contains("permission") && !Core.Actions.Any(a => a.StartsWith("stop")), answer);
        answer = await Slash(LIMITED, "stop", "0");
        Check("0 is no server for a limited admin", answer.Contains("permission"), answer);
        answer = await Slash(STRANGER, "list");
        Check("A stranger can't use the bot", answer.Contains("permission") && !answer.Contains("Blocks"), answer);
        answer = await Slash(LIMITED, "list");
        Check("A limited admin only sees their servers", answer.Contains("Zombies") && answer.Contains("Vikings") && !answer.Contains("Blocks"), answer);
        answer = await Slash(LIMITED, "stats");
        Check("Stats work for a limited admin", answer.Contains("Computer:"), answer);

        // Commands
        answer = await Slash(LIMITED, "start", "1");
        Check("Start", Did("start 1") && answer.Contains("Started"), answer);
        answer = await Slash(FULL, "restart", "3");
        Check("Restart", Did("restart 3") && answer.Contains("Restarted"), answer);
        answer = await Slash(LIMITED, "stop", "3");
        Check("Stop", Did("stop 3") && answer.Contains("Stopped"), answer);
        answer = await Slash(FULL, "update", "3");
        Check("Update", Did("update 3") && answer.Contains("Updated"), answer);
        answer = await Slash(FULL, "start", "77");
        Check("An unknown server gets an answer", answer.Contains("does not exist"), answer);

        answer = await Slash(FULL, "send", "2", "say hi");
        Check("Send reports success", Did("send 'say hi' wait 0 2") && answer.Contains("Command sent") && !answer.Contains("Fail"), answer);
        Core.CommandResult = (true, "There are 2 players online");
        answer = await Slash(FULL, "sendr", "2", "list");
        Check("Sendr waits and shows the answer", Did("send 'list' wait 1000 2") && answer.Contains("There are 2 players online"), answer);
        Core.CommandResult = (false, "This server console only displays logs.");
        answer = await Slash(FULL, "send", "2", "x");
        Check("Send reports why nothing was sent", answer.Contains("only displays logs") && !answer.Contains("Command sent"), answer);
        answer = await Slash(FULL, "send", "9", "x");
        Check("An error ends the wait for an answer", answer.Contains("failed"), answer);

        // A long backup
        Core.BackupGate = new TaskCompletionSource();
        string token = await StartSlash(FULL, "backup", "3");
        await Until(() => Answers(token).Contains("Backup started"));
        answer = await Slash(FULL, "check");
        Check("Other commands work during a backup", answer.Contains("full permission"), answer);
        Core.BackupGate.SetResult();
        await Until(() => Answers(token).Contains("Backup complete"));
        Check("Backup", Did("backup 3") && Answers(token).Contains("Backup complete"), Answers(token));

        // Suggestions
        answer = await Suggest(FULL, "blo");
        Check("Suggestions follow the input", answer.Contains("Blocks") && !answer.Contains("Zombies"), answer);
        answer = await Suggest(LIMITED, "");
        Check("Suggestions only show own servers", answer.Contains("Zombies") && !answer.Contains("Blocks"), answer);
        answer = await Suggest(STRANGER, "");
        Check("No suggestions for a stranger", !answer.Contains("Zombies"), answer);
        for (int i = 10; i < 70; i++) { Core.Add(i.ToString(), new string('n', 120), "Stopped"); }
        answer = await Suggest(FULL, "nnn");
        using (var json = JsonDocument.Parse(answer))
        {
            var choices = json.RootElement.GetProperty("data").GetProperty("choices").EnumerateArray().ToList();
            Check("At most 25 suggestions with 100 characters", choices.Count == 25 && choices.All(c => c.GetProperty("name").GetString().Length <= 100), $"{choices.Count}");
        }
        answer = await Slash(FULL, "list");
        Check("A long list still fits", answer.Contains("servers shown"), answer);
        // ID, status and name in three columns slipped against each other when a long name wrapped
        Check("The list keeps ID, status and name of a server in one line",
            Regex.IsMatch(answer, @"`1` `\w+` `Zombies`\\n`2` `\w+` `Blocks`\\n") && answer.Contains("`10` `Stopped` `" + new string('n', 120) + "`\\n") && !answer.Contains("\"inline\":true"), answer);

        // Everyone
        File.AppendAllText(Path.Combine(folder, "adminIDs.txt"), "\n0 2");
        answer = await Slash(STRANGER, "list");
        Check("The entry for everyone gives its servers", answer.Contains("Blocks") && !answer.Contains("Zombies"), answer);
        answer = await Slash(STRANGER, "list", direct: true);
        Check("The entry for everyone doesn't count in direct messages", answer.Contains("permission"), answer);
        answer = await Slash(LIMITED, "stop", "2");
        Check("The entry for everyone adds nothing to an admin", answer.Contains("permission") && !Did("stop 2"), answer);

        // Text commands
        Core.CommandResult = (true, "");
        answer = await Text(FULL, "wgsm stats");
        Check("Text: stats", answer.Contains("Computer:"), answer);
        answer = await Text(FULL, "wgsm send 2");
        Check("Text: send without a command explains itself", answer.Contains("Usage"), answer);
        answer = await Text(FULL, "wgsm sendr 2 save all");
        Check("Text: sendr", Did("send 'save all' wait 1000 2") && answer.Contains("Command sent"), answer);
        answer = await Text(LIMITED, "wgsm stop 2");
        Check("Text: a limited admin can't stop a foreign server", answer.Contains("permission") && !Did("stop 2"), answer);
        answer = await Text(LIMITED, "wgsm list");
        Check("Text: list only shows own servers", answer.Contains("Zombies") && !answer.Contains("Blocks"), answer);
        answer = await Text(FULL, "wgsm start 2");
        Check("Text: start answers like the slash command", answer.Contains("Server Blocks (ID: 2) is already running.") && !Did("start 2"), answer);
        Core.Busy = new Operation(Job.Backup, Sender.Schedule);
        answer = await Text(FULL, "wgsm restart 2");
        Check("Text: a busy server says what it is doing and for how long", answer.Contains("Server Blocks (ID: 2) can't be restarted right now. Backup has been running for ") && !Did("restart 2"), answer);
        Core.Busy = null;
        Core.Result = Answer.No("Stop has been running for 3 seconds.");
        answer = await Text(FULL, "wgsm restart 2");
        Check("Text: so does one that got busy in between", answer.Contains("can't be restarted right now. Stop has been running for 3 seconds."), answer);
        Core.Result = null;
        Core.Actions.Clear();
        answer = await Text(FULL, "WGSM   restart  2");
        Check("Text: upper case and more spaces are fine", Did("restart 2") && answer.Contains("Server Blocks (ID: 2) Restarted."), answer);
        answer = await Text(FULL, "wgsm stop 2 3");
        Check("Text: too much behind the ID explains itself", answer.Contains("Usage") && !Did("stop 2"), answer);
        answer = await Text(FULL, "wgsm send 9 x");
        Check("Text: an error gets an answer", answer.Contains("The command failed"), answer);
        answer = await Text(FULL, "wgsm serverstats 2");
        Check("Text: details of a server", answer.Contains("Server details") && answer.Contains("192.0.2.1"), answer);
        int requests = Requests("").Length;
        await Text(FULL, "wgsmstop 2");
        Check("Text: a word that only starts the same is left alone", !Did("stop 2") && Requests("").Length == requests);
        answer = await Text(LIMITED, "wgsm");
        Check("Text: help", answer.Contains("Commands") && answer.Contains("Show which servers you may control"), answer);
        // Two columns slipped apart when an explanation wrapped: "Stop all servers" stood next to "start"
        Check("Text: help keeps each command and its explanation in one line",
            Regex.IsMatch(answer, @"wgsm start <SERVERID>` Start a server\\n") && Regex.IsMatch(answer, @"wgsm stop <SERVERID>` Stop a server\\n")
            && Regex.IsMatch(answer, @"wgsm stats` Show CPU, memory and disk usage of the computer\\n") && !answer.Contains("\"inline\":true"), answer);
        Core.Servers[1].PlayerList.AddRange(Enumerable.Range(1, 40).Select(i => new WindowsGSM.GameServer.Query.PlayerData { Id = i, Name = "p" + i }));
        answer = await Text(FULL, "wgsm players 2");
        Check("Text: more than 25 players", answer.Contains("25 of 40"), answer + string.Join(";", Core.Log));
        Core.BackupGate = new TaskCompletionSource();
        await Text(FULL, "wgsm backup 3");
        answer = await Text(FULL, "wgsm check");
        Check("Text: other commands work during a backup", answer.Contains("full permission"), answer);
        Core.BackupGate.SetResult();
        answer = await Text(FULL, "wgsm stopall");
        Check("Text: stopall", Did("stop 2") && answer.Contains("StopAll"), answer);

        await bot.Stop();

        // Discord refuses the registration
        Discord.RefuseCommands = true;
        Core.Log.Clear();
        await bot.Start();
        await Until(() => Core.Log.Count > 0 && Count("PATCH users/@me") > 1);
        Check("The avatar is set only once per start", Count("PATCH users/@me") == 2, Count("PATCH users/@me").ToString());
        Check("A refused registration is in the log", Core.Log.Any(l => l.Contains("slash commands")), string.Join(";", Core.Log));
        answer = await Text(FULL, "wgsm check");
        Check("Text commands still work then", answer.Contains("full permission"), answer);
        await bot.Stop();

        // "Message Content Intent" is off in the Developer Portal
        Discord.RefuseCommands = false;
        Discord.RefuseMessageContent = true;
        Core.Log.Clear();
        int before = Count("/commands");
        await bot.Start();
        await Until(() => Count("/commands") > before);
        Check("The log says what is missing", Core.Log.Any(l => l.Contains("Message Content Intent")), string.Join(";", Core.Log));
        answer = await Slash(FULL, "check");
        Check("Slash commands still work then", answer.Contains("full permission"), answer);
        await bot.Stop();
        Discord.RefuseMessageContent = false;

        // No network
        Discord.Offline = true;
        Core.Log.Clear();
        before = Count("/commands");
        await bot.Start();
        await Until(() => Core.Log.Count > 0);
        Check("Without a network the log says that the bot keeps trying", Core.Log.Count == 1 && Core.Log[0].Contains("keeps trying") && gaveUp == null, string.Join(";", Core.Log));
        Discord.Offline = false;
        await Until(() => Count("/commands") > before);
        Check("It connects as soon as the network is there", Count("/commands") > before && Core.Log.Last().Contains("connected as"), string.Join(";", Core.Log));
        await bot.Stop();

        // Wrong token
        Discord.RefuseToken = true;
        await bot.Start();
        await Until(() => gaveUp != null);
        Check("A token that Discord refuses ends the bot", gaveUp != null && gaveUp.Contains("token"), string.Join(";", Core.Log));
        Discord.RefuseToken = false;
        gaveUp = null;
        Configs.SetBotToken("nonsense");
        await bot.Start();
        Check("A text that is no token ends the bot", gaveUp != null && gaveUp.Contains("token"), gaveUp);

        // A new admin without servers
        File.WriteAllText(Path.Combine(folder, "adminIDs.txt"), $"{LIMITED} ");
        Check("An admin without servers controls nothing", Permissions.IsAdmin(LIMITED, false) && !Permissions.CanControl(Permissions.GetServerIds(LIMITED, false), "1") && !Permissions.CanControlAll(Permissions.GetServerIds(LIMITED, false)));

        Directory.Delete(ServerPath.Root, true);
        Console.WriteLine(_failed == 0 ? "All checks passed" : $"{_failed} checks failed");
        return _failed == 0 ? 0 : 1;
    }

    static bool Did(string action) { lock (Core.Actions) { return Core.Actions.Contains(action); } }

    static (string Method, string Endpoint, string Body)[] Requests(string part)
    {
        lock (Discord.Requests) { return Discord.Requests.Where(r => $"{r.Method} {r.Endpoint}".Contains(part)).ToArray(); }
    }

    static int Count(string part) => Requests(part).Length;

    static async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 300 && !done(); i++) { await Task.Delay(50); }
    }

    static string Answers(string token) => string.Join("\n", Requests("/" + token).Select(r => r.Body));

    static string User(string id) => $"{{\"id\":\"{id}\",\"username\":\"u{id}\",\"discriminator\":\"0\",\"avatar\":null}}";

    static async Task<string> SendInteraction(string user, int type, string data, bool direct)
    {
        string token = "token" + Interlocked.Increment(ref _id) + "x";
        string who = direct
            ? $"\"channel_id\":\"5\",\"channel\":{FakeDiscord.Channel(true)},\"user\":{User(user)}"
            : $"\"guild_id\":\"7\",\"channel_id\":\"6\",\"channel\":{FakeDiscord.Channel(false)},\"member\":{{\"user\":{User(user)},\"roles\":[],\"joined_at\":\"2026-01-01T00:00:00+00:00\",\"deaf\":false,\"mute\":false,\"flags\":0,\"permissions\":\"0\"}}";
        await Discord.Event("INTERACTION_CREATE", $"{{\"id\":\"{800000000000000000 + _id}\",\"application_id\":\"{FakeDiscord.APP}\",\"type\":{type},\"token\":\"{token}\",\"version\":1,\"locale\":\"en-US\",\"entitlements\":[],\"app_permissions\":\"0\",\"authorizing_integration_owners\":{{}},{who},\"data\":{data}}}");
        return token;
    }

    static Task<string> StartSlash(string user, string command, string server = null, string text = null, bool direct = false)
    {
        string options = string.Join(",", new[] { ("server", server), ("command", text) }.Where(o => o.Item2 != null).Select(o => $"{{\"name\":\"{o.Item1}\",\"type\":3,\"value\":\"{o.Item2}\"}}"));
        return SendInteraction(user, 2, $"{{\"id\":\"701\",\"name\":\"{command}\",\"type\":1,\"options\":[{options}]}}", direct);
    }

    static async Task<string> Slash(string user, string command, string server = null, string text = null, bool direct = false)
    {
        string token = await StartSlash(user, command, server, text, direct);
        // The first request only tells Discord that an answer follows
        await Until(() => Answers(token).Contains("content") || Answers(token).Contains("embeds\":[{"));
        await Task.Delay(100);
        return Answers(token);
    }

    static async Task<string> Suggest(string user, string input)
    {
        string token = await SendInteraction(user, 4, $"{{\"id\":\"701\",\"name\":\"start\",\"type\":1,\"options\":[{{\"name\":\"server\",\"type\":3,\"value\":\"{input}\",\"focused\":true}}]}}", false);
        await Until(() => Answers(token) != "");
        return Answers(token);
    }

    static async Task<string> Text(string user, string text)
    {
        int before = Count("POST channels/");
        await Discord.Event("MESSAGE_CREATE", $"{{\"id\":\"{850000000000000000 + Interlocked.Increment(ref _id)}\",\"type\":0,\"channel_id\":\"5\",\"author\":{User(user)},\"content\":\"{text}\",\"timestamp\":\"2026-01-01T00:00:00+00:00\",\"embeds\":[],\"attachments\":[],\"mentions\":[],\"mention_roles\":[],\"pinned\":false,\"tts\":false,\"mention_everyone\":false}}");
        await Until(() => Count("POST channels/") > before);
        await Task.Delay(100);
        return string.Join("\n", Requests("POST channels/").Skip(before).Select(r => r.Body));
    }
}

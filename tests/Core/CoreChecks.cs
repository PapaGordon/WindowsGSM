using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM;
using WindowsGSM.Core;
using WindowsGSM.Functions;
using static Bench;

// The core without its window
static class CoreChecks
{
    private static int _failed;

    private static void Check(bool ok, string what, string more = "")
    {
        lock (Log) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what + (ok || more.Length == 0 ? string.Empty : " | " + more)); }
        if (!ok) { Interlocked.Increment(ref _failed); }
    }

    private static async Task<int> Main()
    {
        Open();
        try
        {
            var checks = new Dictionary<string, Func<Task>>
            {
                ["Life"] = Life, ["Busy"] = Busy, ["Many"] = Many, ["KillEarly"] = KillEarly, ["KillBetween"] = KillBetween,
                ["EndsAlone"] = EndsAlone, ["CrashInBetween"] = CrashInBetween, ["GivesUp"] = GivesUp, ["Trouble"] = Trouble, ["Reasons"] = Reasons, ["Waiting"] = Waiting
            };
            foreach (Action look in Names) { look(); }
            await Task.WhenAll(checks.Select(async check =>
            {
                try { await check.Value(); }
                catch (Exception e) { Check(false, check.Key, e.ToString()); }
            }));

            Check(WrongThread == 0, "Everything the core reports comes on its own thread", WrongThread.ToString());
            Check(Bench.Thread.Errors.IsEmpty, "No error got lost on that thread", string.Join(Environment.NewLine, Bench.Thread.Errors));
        }
        finally { Close(); }

        if (_failed > 0) { Console.WriteLine(string.Join(Environment.NewLine, Log)); }
        Console.WriteLine(_failed == 0 ? "All checks passed" : $"{_failed} checks failed");
        return _failed == 0 ? 0 : 1;
    }

    private static readonly Action[] Names =
    {
        () =>
        {
            string[] window = { "System.Windows", "Dispatcher", "Application.Current", "MahApps", "MessageBox" };
            var found = Directory.GetFiles(Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "WindowsGSM", "Core"), "*.cs")
                .SelectMany(file => window.Where(File.ReadAllText(file).Contains).Select(word => $"{Path.GetFileName(file)}: {word}")).ToList();
            Check(found.Count == 0, "The core doesn't know the window", string.Join(", ", found));
        },
        // Plugins find these by name while they run. No compiler notices when one is gone.
        () =>
        {
            Type data = typeof(MainWindow.ServerMetadata);
            string[] fields = { "ServerStatus", "Process", "MainWindow", "ServerConsole", "ShowConsole", "EmbedConsole", "AutoRestart", "AutoStart", "AutoUpdate", "UpdateOnStart", "BackupOnStart", "DiscordAlert", "DiscordWebhook", "DiscordMessage", "RestartCrontab", "CrontabFormat", "CPUPriority", "CPUAffinity" };
            Check(fields.All(name => data.GetField(name) != null), "The settings of a server are still public fields", string.Join(", ", fields.Where(name => data.GetField(name) == null)));
            string[] shared = { "_serverMetadata", "WGSM_PATH", "WGSM_VERSION", "MAX_SERVER" };
            Check(shared.All(name => typeof(MainWindow).GetField(name, BindingFlags.Public | BindingFlags.Static) != null), "So are the shared ones of the window");
            Check(typeof(MainWindow).GetNestedType("ServerStatus")?.IsEnum == true && typeof(MainWindow).GetMethod("GetServerMetadata") != null && typeof(MainWindow).GetMethod("Log") != null, "Status, metadata and log are where plugins look for them");
        }
    };

    private static string Here([CallerFilePath] string file = null) => file;

    private static async Task Life()
    {
        string id = Add(1);
        Check((await Start(id)).Done && Status(id) == "Started" && Processes(id) == 1, "Start");
        await Until(() => Core.Run(() => ServerCore.Metadata(id).ServerConsole.Get()).Contains("Stand-in is up"), "the console");
        var sent = await Core.Run(() => Core.SendCommand(Core.Find(id), "hello", 1000));
        Check(sent.Sent && sent.Answer.Contains("Heard: hello"), "A command reaches the console and brings an answer", sent.Answer);
        Check((await Restart(id)).Done && Status(id) == "Started" && Processes(id) == 1, "Restart");
        Check((await Stop(id)).Done && Status(id) == "Stopped" && Processes(id) == 0, "Stop");
        Check((await Update(id)).Done && Status(id) == "Stopped", "Update");
        Check((await Backup(id)).Done && Status(id) == "Stopped", "Backup");
        Check((await Give(id, s => Core.Update(s, Sender.Window, validate: true))).Done, "Check files");
        await Start(id);
        Check((await Kill(id)).Done && Status(id) == "Stopped", "Kill");
        await Until(() => Processes(id) == 0, "the end of the process");
        Check(Idle(id), "Nothing is left open");
    }

    private static async Task Busy()
    {
        string id = Add(2, "backuponstart=1", "updateonstart=1");
        Put(id, "slow-update");
        Task<Answer> start = Start(id);
        var seen = new List<string>();
        while (!start.IsCompleted)
        {
            string status = Status(id);
            if (seen.LastOrDefault() != status) { seen.Add(status); }
            var watch = Stopwatch.StartNew();
            Answer again = await Start(id);
            if (start.IsCompleted) { break; }
            if (again.Refused == null || !again.Refused.StartsWith("Start has been running for") || watch.ElapsedMilliseconds > 2000) { Check(false, "A second start is refused at once", $"{again.Done} {again.Refused} after {watch.ElapsedMilliseconds} ms"); }
            Answer backup = await Backup(id);
            if (backup.Refused == null) { Check(false, "No backup during a start"); }
            await Task.Delay(20);
        }
        Check((await start).Done, "The first start goes on");
        Check(!seen.Contains("Stopped"), "It never looks stopped in between", string.Join(", ", seen));
        Check(Count(StandInGame.Calls, id, "start") == 1 && !Has(id, "twice"), "The game is started once");

        Check((await Start(id)).Refused == "The server is already running.", "Start while it runs");
        Check((await Update(id)).Refused != null, "Update while it runs");
        await Stop(id);
        Check((await Stop(id)).Refused == "The server is already stopped.", "Stop while it's off");
        Check((await Restart(id)).Refused != null && (await Kill(id)).Refused != null, "Restart and kill while it's off");

        Task<Answer> update = Update(id);
        Check((await Kill(id)).Refused != null && (await Stop(id)).Refused != null && (await Start(id)).Refused != null, "An update can't be killed or stopped, and nothing starts");
        Check((await update).Done && Status(id) == "Stopped", "It ends as if nobody had asked");
    }

    // Everybody wants something at the same time
    private static async Task Many()
    {
        string id = Add(3, "autorestart=1", "updateonstart=1");
        var commands = new Func<string, Task<Answer>>[] { Start, Stop, Restart, Update, Backup, Start, Restart };
        int answers = 0, refused = 0, done = 0, given = 0;
        var time = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(1, 12).Select(seed => Task.Run(async () =>
        {
            var random = new Random(seed);
            while (time.Elapsed.TotalSeconds < 40)
            {
                Interlocked.Increment(ref given);
                Answer answer = await commands[random.Next(commands.Length)](id).WaitAsync(TimeSpan.FromSeconds(60));
                Interlocked.Increment(ref answers);
                if (answer.Refused != null) { Interlocked.Increment(ref refused); }
                if (answer.Done) { Interlocked.Increment(ref done); }
                if (random.Next(40) == 0) { Put(id, "crash"); }
                await Task.Delay(random.Next(60));
            }
        })));
        Check(answers == given && done > 5 && refused > 50, $"Every command gets an answer ({given} given, {done} done, {refused} refused)");
        await Until(() => Idle(id) && Status(id) is "Started" or "Stopped" or "Crashed", "the end of the last one");
        Check(!Has(id, "twice"), "The server never ran twice");
        Check(Processes(id) == (Status(id) == "Started" ? 1 : 0), "What the list says is true", $"{Status(id)}, {Processes(id)} processes");
        Remove(id, "crash");
        if (Status(id) == "Started") { await Stop(id); }
    }

    private static async Task KillEarly()
    {
        string id = Add(4);
        Put(id, "slow-start");
        Task<Answer> start = Start(id);
        await Until(() => Count(StandInGame.Calls, id, "start") == 1, "the start");
        Check((await Kill(id)).Done, "Kill while the game gets ready");
        Check(!(await start).Done && Status(id) == "Stopped", "The start ends there", Status(id));
        await Until(() => Processes(id) == 0, "no process");
        Check(Count(Log, id, "Server: Killed") == 1 && Count(Log, id, "Failed to start") == 0, "It counts as killed, not as a failed start");
        Remove(id, "slow-start");
        Check((await Start(id)).Done, "The next start is not affected");
        await Stop(id);
    }

    private static async Task KillBetween()
    {
        string id = Add(5, "updateonstart=1", "autorestart=1");
        await Start(id);
        Put(id, "slow-update");
        Task<Answer> restart = Restart(id);
        await Until(() => Status(id) == "Updating", "the update");
        Check((await Kill(id)).Done, "Kill during the update of a restart");
        Check(!(await restart).Done && Status(id) == "Stopped" && Processes(id) == 0, "The update still ends, but the server stays off", Status(id));

        Remove(id, "slow-update"); Put(id, "deaf");
        await Start(id);
        restart = Restart(id);
        await Until(() => Core.Run(() => ServerCore.Metadata(id).StoppingProcess) != null, "the stop");
        await Kill(id);
        Check((await restart).Done && Status(id) == "Started", "Kill while a restart waits for the server only ends the old process", Status(id));
        Remove(id, "deaf");
        await Stop(id);

        Put(id, "no-start");
        Task<Answer> start = Give(id, s => Core.Start(s, Sender.AutoStart, " | Auto start"));
        await Until(() => Core.Run(() => ServerCore.Metadata(id).NextTry) != null, "the pause");
        await Kill(id);
        Check(!(await start.WaitAsync(TimeSpan.FromSeconds(5))).Done && Status(id) == "Stopped", "Kill ends the pause between two tries", Status(id));
    }

    // The server goes down by itself while something is being done with it
    private static async Task EndsAlone()
    {
        string id = Add(6, "autorestart=1");
        Put(id, "deaf");
        await Start(id);
        Task<Answer> stop = Stop(id);
        await Until(() => Count(StandInGame.Calls, id, "stop") == 1, "the stop");
        Put(id, "crash");
        Check((await stop).Done && Status(id) == "Stopped", "A crash during a stop is part of the stop", Status(id));
        await Task.Delay(1500);
        Check(Status(id) == "Stopped" && Count(Log, id, "Crashed") == 0 && Processes(id) == 0, "Nothing brings the server back");

        Remove(id, "deaf"); Put(id, "crash");
        await Start(id);
        await Until(() => Count(Log, id, "Restart after a crash") == 1, "the restart");
        await Until(() => Idle(id), "the end of the restart");
        Check(Status(id) == "Started" && Processes(id) == 1, "A crash right after the start is noticed", Status(id));
        await Stop(id);
    }

    private static async Task CrashInBetween()
    {
        string id = Add(7, "autorestart=1", "updateonstart=1");
        await Start(id);
        Put(id, "slow-update"); Put(id, "crash");
        await Until(() => Status(id) == "Updating", "the update after the crash");
        Answer start = await Start(id), stop = await Stop(id);
        Check(start.Refused != null && start.Refused.StartsWith("Restart has been running for") && stop.Refused != null, "The restart after a crash takes no other command", $"{start.Refused} {stop.Refused}");
        await Until(() => Status(id) == "Started", "the server");
        Check(!Has(id, "twice") && Processes(id) == 1, "One server comes back");
        await Stop(id);
    }

    private static async Task GivesUp()
    {
        string id = Add(8, "autorestart=1");
        Put(id, "crash-always");
        await Start(id);
        await Until(() => Status(id) == "Crashed" && Idle(id), "the end of the row", 60);
        Check(Count(Log, id, "will not restart it again") + Count(Log, id, "won't try again") == 1, "After three crashes it stays off");
        Remove(id, "crash-always");
        Check((await Start(id)).Done && Status(id) == "Started", "By hand it starts again");
        await Stop(id);
    }

    // One way for all restarts, and what each reason leaves out
    private static async Task Reasons()
    {
        string id = Add(10, "backuponstart=1", "updateonstart=1");
        Put(id, "notice");
        await Start(id);
        foreach (var (reason, status, line, backups, updates, cleared, counts) in new[]
        {
            (RestartReason.ByHand, "Restarting", "Server: Restarted", 0, 1, true, false),
            (RestartReason.Schedule, "Restarting", "Server: Restarted | Scheduled restart", 0, 1, false, false),
            (RestartReason.Hang, "Restarting", "Server: Restarted", 0, 1, false, true),
            (RestartReason.AutoUpdate, "Stopping", "Server: Started | Auto update", 0, 0, false, false)
        })
        {
            string name = $"{reason.By.Kind}: ";
            Core.Run(() => { ServerCore.Metadata(id).ServerConsole.Add("a line from before"); ServerCore.Metadata(id).CrashGuard.ReportCrash(TimeSpan.Zero); });
            int log = Log.Count, calls = StandInGame.Calls.Count, states = States.Count, installed = 0;
            Answer answer = await Give(id, s => Core.Restart(s, reason.By, reason, install: () => { installed++; return Task.CompletedTask; }));
            var lines = Log.Skip(log).ToList();
            Check(answer.Done && Status(id) == "Started" && Processes(id) == 1, name + "the server is back");
            Check(States.Skip(states).First(s => s.StartsWith(id + " ")) == $"{id} {status}", name + "what the list says first");
            Check(lines.Count(l => l.EndsWith($"[#{id}] {line}")) == 1 && Count(lines, id, "[Notice] Something to know") == 1, name + "the log says why, and shows what the game has to say");
            Check(Count(lines, id, "Action: Backup") == backups && Count(StandInGame.Calls.Skip(calls), id, "update") == updates && installed == (reason.IsUpdate ? 1 : 0), name + "backup and update");
            Check(Core.Run(() => ServerCore.Metadata(id).ServerConsole.Get().Contains("a line from before")) != cleared, name + "the console");
            Check((Core.Run(() => ServerCore.Metadata(id).CrashGuard.Crashes) > 0) == counts, name + "the row of crashes");
        }
        await Stop(id);
    }

    private static async Task Waiting()
    {
        string id = Add(11, "autorestart=1", "autoupdate=1");
        await Start(id);
        Put(id, "newest", "2");
        Core.Run(() => ServerCore.Metadata(id).UpdateWaiting = true);
        await Restart(id);
        Check(File.ReadAllText(ServerPath.GetServersServerFiles(id, "version")) == "2" && Count(Log, id, "Action: Update | Auto update") == 1, "An update that waits goes in with a restart by hand");
        Check(!Core.Run(() => ServerCore.Metadata(id).UpdateWaiting), "After that it waits no more");

        Put(id, "newest", "3");
        Core.Run(() => ServerCore.Metadata(id).UpdateWaiting = true);
        Put(id, "crash");
        await Until(() => Count(Log, id, "Restart after a crash") == 1 && Idle(id), "the restart");
        Check(File.ReadAllText(ServerPath.GetServersServerFiles(id, "version")) == "3", "And with one after a crash");

        // Edited by hand while it runs
        string config = ServerPath.GetServersConfigs(id, "WindowsGSM.cfg");
        File.WriteAllText(config, File.ReadAllText(config) + "updateonstart=\"1\"" + Environment.NewLine);
        await Restart(id);
        Check(Count(Log, id, "Action: Update | Update on start") == 1, "A restart reads the settings again");
        await Stop(id);
    }

    private static async Task Trouble()
    {
        string id = Add(9);
        Put(id, "no-start");
        Answer answer = await Start(id);
        Check(!answer.Done && answer.Refused == null && Status(id) == "Stopped" && Idle(id), "A start that fails is an answer too");
        Remove(id, "no-start");

        Put(id, "no-update");
        Check(!(await Update(id)).Done && Idle(id), "So is an update that fails");
        Remove(id, "no-update");

        // Nobody can read the settings for a moment
        using (new FileStream(ServerPath.GetServersConfigs(id, "WindowsGSM.cfg"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            try { answer = await Start(id); } catch (Exception) { answer = null; }
        }
        Check(answer?.Done != true && Status(id) == "Stopped" && Idle(id), "An error on the way leaves nothing open", Status(id));
        Check((await Start(id)).Done, "The next start works");
        await Stop(id);
    }
}

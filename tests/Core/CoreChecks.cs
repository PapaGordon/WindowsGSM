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
                ["EndsAlone"] = EndsAlone, ["CrashInBetween"] = CrashInBetween, ["GivesUp"] = GivesUp, ["Trouble"] = Trouble, ["Reasons"] = Reasons, ["Waiting"] = Waiting, ["Remembered"] = Remembered, ["CrashRightAfter"] = CrashRightAfter, ["CrashBeforeItIsOver"] = CrashBeforeItIsOver, ["DayZStop"] = DayZStop
            };
            // Reading the list again trips over a locked WindowsGSM.cfg, so these don't run next to the ones above
            var locked = new Dictionary<string, Func<Task>> { ["LockedStop"] = LockedStop, ["LockedRestart"] = LockedRestart, ["LockedCrash"] = LockedCrash };
            Console.WriteLine($"Signed in to Windows: {WindowsSession.GetLogonTime() ?? "unknown"}");
            foreach (Action look in Names) { look(); }
            Rules();
            foreach (var together in new[] { checks, locked })
            {
                await Task.WhenAll(together.Select(async check =>
                {
                    try { await check.Value(); }
                    catch (Exception e) { Check(false, check.Key, e.ToString()); }
                }));
            }

            // They open WindowsGSM again, so nothing else can run next to them
            foreach (var (name, check) in new (string, Func<Task>)[] { ("Reopened", Reopened), ("SignedInAgain", SignedInAgain), ("CutOff", CutOff), ("ClosedOnPurpose", ClosedOnPurpose), ("LockedWhileOpening", LockedWhileOpening), ("LookingWhileItEnds", LookingWhileItEnds), ("NoPidFile", NoPidFile), ("SwitchedOffInLine", SwitchedOffInLine), ("UpdatedWhileAsking", UpdatedWhileAsking) })
            {
                try { await check(); }
                catch (Exception e) { Check(false, name, e.ToString()); }
            }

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
        var sent = await Core.Run(() => Core.SendCommand(Core.Find(id), "hello", Sender.Window, 1000));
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

    // DayZ leaves with -1 after a clean shutdown, and so does a process that gets killed
    private static async Task DayZStop()
    {
        if (!OperatingSystem.IsWindows()) { return; } // no exit code -1 there

        string id = Add(77, "servergame=" + StandInDayZ.FullName);
        async Task<int> Warnings(Func<string, Task<Answer>> command)
        {
            int before = Count(Log, id, "did not shut down normally");
            if (Status(id) != "Started") { await Start(id); }
            await command(id);
            return Count(Log, id, "did not shut down normally") - before;
        }

        Put(id, "exit-code", "-1");
        Put(id, "finishes");
        Check(await Warnings(Stop) == 0, "DayZ: no warning after a finished shutdown");
        DateTime? started = null;
        int warnings = await Warnings(s => { started = Core.Run(() => ServerCore.Metadata(s).StartedAt); return Restart(s); });
        Check(warnings == 0 && Status(id) == "Started", "DayZ: the same for a restart", $"started {started:O}, logs " +
            string.Join(", ", Directory.GetFiles(ServerPath.GetServersServerFiles(id, "profile")).Select(f => File.GetCreationTimeUtc(f).ToString("O"))));
        Put(id, "ended-here");
        Check(await Warnings(Stop) == 1, "DayZ: ended by WindowsGSM counts as forced, no matter what the log says");
        Remove(id, "ended-here"); Remove(id, "finishes");
        Check(await Warnings(Stop) == 1, "DayZ: -1 without a finished shutdown is still a warning");
        Put(id, "ended-elsewhere");
        Check(await Warnings(Stop) == 1, "DayZ: killed by somebody else too");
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
            // It can be up already, and the answer to the first start is still on its way
            bool up = again.Refused == "The server is already running." && Status(id) == "Started";
            if (again.Refused == null || !(up || again.Refused.StartsWith("Start has been running for")) || watch.ElapsedMilliseconds > 2000) { Check(false, "A second start is refused at once", $"{again.Done} {again.Refused} after {watch.ElapsedMilliseconds} ms"); }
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
            // A busy PC gets less done in the same time
            while (time.Elapsed.TotalSeconds < 40 || (Volatile.Read(ref done) <= 5 && time.Elapsed.TotalMinutes < 5))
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

    // The server ends in the moment the restart is through, or a little before or after that. Somebody has to notice, and it has to come back.
    private static async Task CrashRightAfter()
    {
        await Task.WhenAll(new[] { 0, 20, 50, 100, 200, 400, 800, 1500 }.Select(async (delay, i) =>
        {
            string id = Add(50 + i, "autorestart=1");
            foreach (var reason in new[] { RestartReason.ByHand, RestartReason.Schedule, RestartReason.Hang, RestartReason.AutoUpdate, RestartReason.Crash })
            {
                await Start(id);
                await Until(() => Core.Run(() => ServerCore.Metadata(id).ServerConsole.Get().Contains("Stand-in is up")), "the first run"); // It mustn't take the file for the next one
                int Ends() => Count(Log, id, "Server: Crashed") + Count(Log, id, "Server: Failed to start");
                int ends = Ends(), starts = StandInGame.Calls.Count(c => c == $"{id} start");
                Put(id, "crash-after", delay.ToString());
                if (reason == RestartReason.Crash) { ends++; Put(id, "crash"); }
                else { await Give(id, s => Core.Restart(s, reason.By, reason, install: () => Task.CompletedTask)); }

                await Until(() => Ends() == ends + 1 && Idle(id) && Status(id) == "Started", $"the server after {reason.By.Kind}, {delay} ms");
                await Task.Delay(300);
                Check(Status(id) == "Started" && Processes(id) == 1 && Ends() == ends + 1 && StandInGame.Calls.Count(c => c == $"{id} start") == starts + 2, $"It ends {delay} ms after a restart ({reason.By.Kind}) and comes back once");
                await Stop(id);
            }
        }));
    }

    // The same, but always in the one moment nobody is looking: the restart has the new process, but isn't over yet
    private static async Task CrashBeforeItIsOver()
    {
        foreach (string restart in new[] { "1", "0" })
        {
            string id = Add(restart == "1" ? 58 : 59, "autorestart=" + restart);
            foreach (var reason in new[] { RestartReason.ByHand, RestartReason.Schedule, RestartReason.Hang, RestartReason.AutoUpdate, RestartReason.Crash })
            {
                if (reason == RestartReason.Crash && restart == "0") { continue; }
                await Start(id);
                int crashes = Count(Log, id, "Server: Crashed"), starts = StandInGame.Calls.Count(c => c == $"{id} start");
                bool ended = false, busy = false;
                void End(string line)
                {
                    if (ended || !line.Contains($"[#{id}] Server: ") || !(line.Contains("Restarted") || line.Contains("Started"))) { return; }
                    ended = true;
                    busy = ServerCore.Metadata(id).Operation != null;
                    ServerCore.Metadata(id).Process.Kill();
                    System.Threading.Thread.Sleep(500); // By now the end is in line, ahead of the rest of the restart
                }
                Core.Run(() => Core.Logged += End);
                if (reason == RestartReason.Crash) { crashes++; Put(id, "crash"); }
                else { await Give(id, s => Core.Restart(s, reason.By, reason, install: () => Task.CompletedTask)); }

                string after = restart == "1" ? "Started" : "Crashed";
                await Until(() => ended && Count(Log, id, "Server: Crashed") == crashes + 1 && Idle(id) && Status(id) == after, $"{after} after {reason.By.Kind}");
                Core.Run(() => Core.Logged -= End);
                Check(busy && Processes(id) == (restart == "1" ? 1 : 0) && StandInGame.Calls.Count(c => c == $"{id} start") == starts + (restart == "1" ? 2 : 1), $"It ends before the restart is over ({reason.By.Kind}): {after}");
                if (restart == "1") { await Stop(id); }
            }
        }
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
            (RestartReason.Schedule, "Restarting", "Server: Restarted | Scheduled restart", 0, 1, true, false),
            (RestartReason.Hang, "Restarting", "Server: Restarted", 0, 1, false, true),
            (RestartReason.AutoUpdate, "Stopping", "Server: Started | Auto update", 0, 0, true, false)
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

    // What the history says
    private static async Task Remembered()
    {
        string id = Add(12, "servername=Jörg's");
        string[] Lines() => Directory.GetFiles(ServerPath.GetLogs("history")).OrderBy(f => f).SelectMany(File.ReadAllLines).Where(line => line.Contains($"\"server\":{id},")).ToArray();
        Sender ana = Sender.Discord("123", "Ana");
        await Give(id, s => Core.Start(s, Sender.Schedule, " | Because"));
        await Give(id, s => Core.Backup(s, ana));
        await Give(id, s => Core.Update(s, Sender.AutoUpdate)); // Only what somebody wanted and didn't get is worth a line
        await Core.Run(() => Core.SendCommand(Core.Find(id), "say hello", ana, 10));
        await Core.Run(() => Core.SendCommand(Core.Find(id), "rcon_password abc", Sender.Window));
        await Core.Run(() => Core.SendCommand(Core.Find(id), "not from anybody", null));
        await Give(id, s => Core.Restart(s, ana));
        Put(id, "crash");
        await Until(() => Status(id) == "Crashed", "the crash");
        Put(id, "no-start");
        await Start(id);
        Remove(id, "no-start"); Put(id, "slow-start");
        Task<Answer> start = Start(id);
        await Kill(id);
        await start;

        string[] expected =
        {
            "\"name\":\"Jörg's\",\"what\":\"start\",\"by\":\"schedule\",\"why\":\"Because\",\"result\":\"done\",\"seconds\":",
            "\"what\":\"backup\",\"by\":\"discord\",\"byId\":\"123\",\"byName\":\"Ana\",\"why\":\"The server has to be stopped first.\",\"result\":\"refused\"}",
            "\"what\":\"command\",\"by\":\"discord\",\"byId\":\"123\",\"byName\":\"Ana\",\"detail\":\"say hello\",\"result\":\"done\"}",
            "\"what\":\"command\",\"by\":\"window\",\"detail\":\"rcon_password ***\",\"result\":\"done\"}",
            "\"what\":\"restart\",\"by\":\"discord\",\"byId\":\"123\",\"byName\":\"Ana\",\"result\":\"done\",\"seconds\":",
            "\"what\":\"end\",\"by\":\"server\",\"why\":\"exit code 3\",\"result\":\"crashed\"}",
            "\"what\":\"start\",\"by\":\"window\",\"result\":\"failed\",\"seconds\":",
            "\"what\":\"kill\",\"by\":\"window\",\"result\":\"done\"}",
            "\"what\":\"start\",\"by\":\"window\",\"result\":\"killed\",\"seconds\":"
        };
        string[] lines = Lines();
        Check(lines.Length == expected.Length && lines.Zip(expected).All(pair => pair.First.Contains(pair.Second)), "Every command is one line in the history, with who and why", Environment.NewLine + string.Join(Environment.NewLine, lines));
    }

    // Every row of the table for opening WindowsGSM
    private static void Rules()
    {
        void Row(string name, StartupDecision lies, StartupDecision.What what, StartupDecision.Why why)
        {
            var got = lies.Decide();
            Check(got == (what, why), "Opening: " + name, got.ToString());
        }

        var (pickUp, start, off) = (StartupDecision.What.PickUp, StartupDecision.What.Start, StartupDecision.What.StayOff);
        Row("it runs", new StartupDecision { Runs = true, RestoreInterrupted = true, Known = true }, pickUp, StartupDecision.Why.Runs);
        Row("something else of it runs", new StartupDecision { StillThere = true, Known = true, SameSession = true, Wanted = true, AutoStart = true, AutoRestart = true }, off, StartupDecision.Why.StillThere);
        Row("restore interrupted", new StartupDecision { RestoreInterrupted = true, Known = true, Wanted = true, AutoStart = true }, off, StartupDecision.Why.RestoreInterrupted);
        foreach (bool wanted in new[] { true, false })
        {
            foreach (bool closed in new[] { true, false })
            {
                foreach (bool again in new[] { true, false })
                {
                    string more = $" (wanted {wanted}, closed {closed}, restart {again})";
                    StartupDecision Lies(bool known, bool same, bool auto) => new StartupDecision { Known = known, SameSession = same, AutoStart = auto, Wanted = wanted, Closed = closed, AutoRestart = again };
                    Row("PC restarted, Auto start" + more, Lies(true, false, true), start, StartupDecision.Why.PcRestarted);
                    Row("PC restarted, no Auto start" + more, Lies(true, false, false), off, StartupDecision.Why.NoAutoStart);
                    Row("no run.json, Auto start" + more, Lies(false, true, true), start, StartupDecision.Why.NotKnown);
                    Row("no run.json, no Auto start" + more, Lies(false, true, false), off, StartupDecision.Why.NoAutoStart);
                    Row("only opened again, Auto start" + more, Lies(true, true, true), wanted ? start : off, wanted ? StartupDecision.Why.WasRunning : StartupDecision.Why.WasOff);
                    var cutOff = Lies(true, true, false);
                    cutOff.ComesBack = true;
                    bool goesOn = wanted && !closed;
                    Row("only opened again, no Auto start, cut off in a restart" + more, cutOff, goesOn ? start : off, goesOn ? StartupDecision.Why.WasRunning : StartupDecision.Why.NoAutoStart);
                    bool missed = wanted && again && !closed;
                    Row("only opened again, no Auto start" + more, Lies(true, true, false), missed ? start : off, missed ? StartupDecision.Why.WasRunning : StartupDecision.Why.NoAutoStart);
                }
            }
        }
    }

    private const string Monday = "2027-01-04T08:00:00Z", Tuesday = "2027-01-05T08:00:00Z";

    private static string RunFile(string id) => ServerPath.GetServersCache(id, "run.json");
    private static bool Wanted(string id) => RunState.Read(id).Wanted;

    private static void EndProcess(string id)
    {
        using (Process p = Process.GetProcessById(int.Parse(File.ReadAllText(ServerPath.GetServersCache(id, "pid")))))
        {
            p.Kill();
            p.WaitForExit();
        }
    }

    private static async Task Reopened()
    {
        Reopen(Monday);
        string runs = Add(20, "autostart=1"), stopped = Add(21, "autostart=1"), killed = Add(22, "autostart=1", "autorestart=1"), crashed = Add(23, "autostart=1"),
            missed = Add(24, "autorestart=1"), notMissed = Add(25), lost = Add(26, "autostart=1", "autorestart=1"), restore = Add(27, "autostart=1"), update = Add(28, "autostart=1"),
            old = Add(29, "autostart=1"), broken = Add(30, "autostart=1"), stopping = Add(31, "autostart=1", "autorestart=1"), failed = Add(32, "autostart=1", "autorestart=1"), asleep = Add(33, "autostart=1"), byHand = Add(44, "autorestart=1"), byHandAuto = Add(45, "autostart=1");
        string[] all = { runs, stopped, killed, crashed, missed, notMissed, lost, restore, update, old, broken, stopping, asleep };
        await Task.WhenAll(all.Select(Start));
        Check(all.All(id => Status(id) == "Started" && Wanted(id)), "Started servers should run", string.Join(", ", all.Select(Status)));

        await Task.WhenAll(new[] { stopped, restore, update, old, broken }.Select(Stop));
        Check(!Wanted(stopped), "A stopped one shouldn't");
        await Kill(killed);
        Check(!Wanted(killed), "Neither should a killed one");
        Put(crashed, "crash");
        await Until(() => Status(crashed) == "Crashed", "the crash");
        Check(!Wanted(crashed), "Nor one that crashed and isn't restarted");
        Put(failed, "crash-always");
        await Start(failed);
        await Until(() => Status(failed) == "Crashed" && Idle(failed), "the end of the row", 60);
        Check(!Wanted(failed), "Nor one that WindowsGSM gave up on");
        Remove(failed, "crash-always");
        await Restart(runs);
        foreach (string id in new[] { byHand, byHandAuto })
        {
            Put(id, "no-start");
            Check(!(await Start(id)).Done && !Wanted(id), "Nor one that didn't come up when somebody clicked Start");
            Remove(id, "no-start");
        }

        int log = Log.Count;
        string before = File.ReadAllText(ServerPath.GetServersCache(runs, "pid"));
        void Change(string id, Action<RunState> change)
        {
            RunState run = RunState.Read(id);
            change(run);
            run.Save(id);
        }
        Reopen(Monday, between: () =>
        {
            foreach (string id in new[] { missed, notMissed, asleep }) { EndProcess(id); }
            Change(lost, run => run.Started = run.Started.Value.AddMinutes(-3)); // The PID went to somebody else
            File.WriteAllLines(ServerPath.Get("configs", $"restore-{restore}.txt"), new[] { "WGSM-Backup-Server-27-20270104080000.zip" });
            Change(update, run => { run.Wanted = true; run.Operation = "update"; });
            Change(stopping, run => run.Wanted = false);
            File.SetLastWriteTimeUtc(ServerPath.GetServersCache(old, "state"), DateTime.UtcNow.AddMinutes(1)); // 1.26 was here
            File.WriteAllText(RunFile(broken), "{ \"version\": 1, \"wan");
        });
        await Until(() => new[] { missed, update, old, broken, asleep }.All(id => Status(id) == "Started"), "the ones that should come back");
        await Task.Delay(1500); // Long enough for one that shouldn't
        var lines = Log.Skip(log).ToList();
        string Said(string id) => string.Join(" / ", lines.Where(l => l.Contains($"[#{id}]")));

        Check(Status(runs) == "Started" && Processes(runs) == 1 && File.ReadAllText(ServerPath.GetServersCache(runs, "pid")) == before && Said(runs) == "", "A server that runs on is picked up", Said(runs));
        foreach (var (id, name) in new[] { (stopped, "stopped"), (killed, "killed"), (failed, "given up") })
        {
            string why = id == failed ? "it crashed and wasn't restarted" : "somebody stopped it";
            Check(Status(id) is "Stopped" or "Crashed" && Processes(id) == 0 && Said(id).Contains($"Auto start leaves the server off, because {why}."), $"One that was {name} stays off and the log says so", Said(id));
        }
        Check(Status(byHand) == "Stopped" && Said(byHand) == "" && Status(byHandAuto) == "Stopped" && Said(byHandAuto).Contains("because its last start failed"), "One that didn't come up by hand stays off", Said(byHand) + Said(byHandAuto));
        Check(Status(crashed) == "Crashed" && Status(failed) == "Crashed" && Processes(crashed) == 0, "A crash is still shown as one", Status(crashed));
        Check(Said(missed).Contains("Action: Start | Ended while WindowsGSM was closed"), "One that ended in the meantime comes back with Restart after a crash", Said(missed));
        Check(Said(asleep).Contains("Action: Start | Auto start"), "And with Auto start", Said(asleep));
        Check(Status(notMissed) == "Stopped" && Processes(notMissed) == 0, "Without both switches it stays off");
        Check(Status(lost) == "Stopped" && Processes(lost) == 1 && Said(lost).Contains("still runs from the folder of this server"), "A process with another start time isn't picked up, and nobody ends it", $"{Status(lost)} {Said(lost)}");
        Check(Status(restore) == "Stopped" && Processes(restore) == 0 && Said(restore).Contains("WGSM-Backup-Server-27-20270104080000.zip was interrupted"), "Nothing starts after half a restore", Said(restore));
        Check(Said(update).Contains("Action: Update | The last one was interrupted") && Said(update).Contains("Server: Started") && !RunState.Read(update).UpdateAgain, "An interrupted update is done again before the start", Said(update));
        Check(Wanted(old) && Wanted(broken), "After 1.26 or with a broken run.json everything with Auto start starts, and run.json is a new one");
        Check(Status(stopping) == "Started" && Said(stopping).Contains("was being stopped"), "One that was being stopped is still there", Said(stopping));
        Put(stopping, "crash");
        await Until(() => Status(stopping) == "Stopped", "its end");
        await Task.Delay(1000);
        Check(Processes(stopping) == 0 && Status(stopping) == "Stopped" && Count(Log.Skip(log), stopping, "Crashed") == 0, "Once it ends it stays off, and that's no crash");

        Check((await Start(restore)).Done && !File.Exists(ServerPath.Get("configs", $"restore-{restore}.txt")), "After half a restore it can still be started by hand");
        Check((await Start(lost)).Done && Processes(lost) == 1, "Start by hand ends what is left and starts a new one");

        // Closed with the X: all are stopped, and what should run comes back
        Core.Run(() => Core.Closing = true);
        await Core.Run(() => Core.StopAll());
        Check(Wanted(runs) && Wanted(missed), "Closing WindowsGSM doesn't change what should run");
        log = Log.Count;
        Reopen(Monday, goodbye: true);
        await Until(() => Status(runs) == "Started" && Status(asleep) == "Started", "Auto start");
        await Until(() => new[] { runs, asleep, update, old, broken, restore, lost }.All(Idle), "the others");
        Check(Status(missed) == "Stopped" && Count(Log.Skip(log), missed, "Action: Start") == 0, "Nobody misses a server that was closed together with WindowsGSM");
        Check(Status(stopped) == "Stopped", "The stopped one is still off");
    }

    private static async Task SignedInAgain()
    {
        // From before: 21 was stopped by hand, 24 has no Auto start
        int log = Log.Count;
        Reopen(Tuesday, between: () => EndProcess("20"));
        await Until(() => new[] { "20", "21", "22", "23" }.All(id => Status(id) == "Started"), "Auto start", 60);
        Check(!Wanted("24"), "One that stayed off isn't one that should run");
        Check(Status("24") == "Stopped" && Count(Log.Skip(log), "21", "Action: Start | Auto start") == 1, "After a restart of the PC everything with Auto start starts, whatever was before");
        Check(RunState.Read("21").Session == Tuesday, "And run.json knows the new day");

        string id = Add(34);
        string file = RunFile(id);
        Directory.CreateDirectory(file); // Can't be written
        Check((await Start(id)).Done && (await Stop(id)).Done && Count(Log, id, "couldn't write down") == 1, "A run.json that can't be written is one line in the log, nothing else");
        Directory.Delete(file);
        await Start(id);
        Check(Wanted(id), "As soon as it can be written it's there again");
        await Give(id, s => Core.Stop(s, Sender.Window));
        await Give(id, s => Core.Delete(s, Sender.Window));
        Check(!Directory.Exists(ServerPath.GetServers(id)), "A deleted server leaves no folder behind");
    }

    // WindowsGSM ends while a server is only down for a moment. Without any switch it has to come up again.
    private static async Task CutOff()
    {
        string restart = Add(35), schedule = Add(36), hang = Add(37), update = Add(38), closing = Add(39, "autostart=1"), before = Add(40, "updateonstart=1"), killed = Add(41), away = Add(42), late = Add(43);
        string[] all = { restart, schedule, hang, update, closing, before, killed, away, late };
        await Task.WhenAll(all.Select(Start));
        Check(all.All(id => !RunState.Read(id).ComesBack), "A server that runs isn't on its way back");

        // What run.json says while the server goes down
        foreach (string id in new[] { restart, schedule, hang, update, closing, killed }) { Put(id, "deaf"); }
        Put(before, "slow-update");
        var restarts = new List<Task>
        {
            Restart(restart), Restart(before), Restart(killed),
            Give(schedule, s => Core.Restart(s, Sender.Schedule, RestartReason.Schedule)),
            Give(hang, s => Core.Restart(s, Sender.Hang, RestartReason.Hang)),
            Give(update, s => Core.Restart(s, Sender.AutoUpdate, RestartReason.AutoUpdate, null, () => Task.CompletedTask))
        };
        foreach (var (id, name) in new[] { (restart, "by hand"), (schedule, "on schedule"), (hang, "because it hangs"), (update, "for an update") })
        {
            await Until(() => ServerCore.Metadata(id).StoppingProcess != null, "the stop");
            RunState run = RunState.Read(id);
            Check(run.ComesBack && run.Wanted, $"A restart {name} says in run.json that the server comes back", $"{run.ComesBack} {run.Wanted}");
        }
        await Until(() => RunState.Read(before).Operation == "update", "the update");
        Check(RunState.Read(before).ComesBack, "Also while it's updated in between");
        foreach (string id in all) { Remove(id, "deaf"); }
        await Task.WhenAll(restarts);
        Check(all.All(id => Status(id) == "Started" && !RunState.Read(id).ComesBack), "Afterwards none of them does", string.Join(", ", all.Select(Status)));

        Put(closing, "deaf");
        Core.Run(() => Core.Closing = true);
        Task stop = Give(closing, s => Core.Stop(s, Sender.Window));
        await Until(() => ServerCore.Metadata(closing).StoppingProcess != null, "the stop");
        Check(RunState.Read(closing) is RunState { ComesBack: true, Wanted: true, Closed: true }, "Closing WindowsGSM isn't a stop by somebody");
        await stop;
        Check(!RunState.Read(closing).ComesBack && RunState.Read(closing).Wanted, "But once it's off it's just closed");
        Core.Run(() => Core.Closing = false);
        Remove(closing, "deaf");
        await Start(closing);

        // Now it really ends there
        int log = Log.Count;
        Reopen(Tuesday, between: () =>
        {
            foreach (string id in new[] { restart, closing, away, killed, late })
            {
                RunState run = RunState.Read(id);
                run.ComesBack = true;
                run.Save(id);
            }
            EndProcess(away);
        });
        await Until(() => Status(away) == "Started" && Idle(away), "the one that ended in between");
        Check(Count(Log.Skip(log), away, "Action: Start") == 1, "Ended before WindowsGSM is back: it's started");
        foreach (string id in new[] { restart, closing })
        {
            Check(Status(id) == "Started" && Count(Log.Skip(log), id, "WindowsGSM starts it again") == 1, "Still running: it's taken over, and the log says what comes next");
            string pid = File.ReadAllText(ServerPath.GetServersCache(id, "pid"));
            Put(id, "crash"); // Not every game ends with 0
            await Until(() => File.ReadAllText(ServerPath.GetServersCache(id, "pid")) is string now && now != pid && now != "-1" && Status(id) == "Started" && Idle(id), "the rest of the restart");
            Check(Count(Log.Skip(log), id, "Server: Restarted") == 1 && Count(Log.Skip(log), id, "Crashed") == 0 && Processes(id) == 1 && !RunState.Read(id).ComesBack, "Once it's down it comes up again, and that's no crash");
        }
        await Stop(killed);
        await Task.Delay(1000);
        Check(Status(killed) == "Stopped" && !Wanted(killed) && !RunState.Read(killed).ComesBack, "Somebody who stops it in the meantime is right");
        Check((await Restart(late)).Done && Status(late) == "Started", "A new restart works as well");
        Put(late, "crash");
        await Until(() => Status(late) == "Crashed", "the crash");
        Check(!Wanted(late), "And after that a crash is a crash again");

        // Signing in again counts more
        Reopen(Monday, between: () =>
        {
            RunState run = RunState.Read(away);
            run.ComesBack = true;
            run.Save(away);
            EndProcess(away);
        });
        await Task.Delay(1000);
        Check(Status(away) == "Stopped" && !Wanted(away), "After a restart of the PC only Auto start counts");
    }

    // Closed with the X, and nobody waited until the servers were off. Without Auto start they stay off, like after waiting.
    private static async Task ClosedOnPurpose()
    {
        Reopen(Monday);
        string gone = Add(69, "autorestart=1"), ends = Add(70, "autorestart=1"), survives = Add(71, "autorestart=1"), switched = Add(72), quick = Add(73), other = Add(76, "autorestart=1");
        await Task.WhenAll(new[] { gone, ends, survives, switched, quick, other }.Select(Start));

        // One is stopped, one is in the middle of a restart
        Put(gone, "deaf"); Put(quick, "deaf");
        Task restart = Restart(quick);
        await Until(() => ServerCore.Metadata(quick).StoppingProcess != null, "the restart");
        Core.Run(() => Core.Closing = true);
        Task stop = Task.WhenAll(Give(gone, s => Core.Stop(s, Sender.Window)), Give(switched, s => Core.Stop(s, Sender.Window)));
        await Until(() => ServerCore.Metadata(gone).StoppingProcess != null, "the stop");
        Check(RunState.Read(gone).Closed, "While it closes run.json already says why the server goes down");
        Core.Run(() => Core.SayGoodbye());
        string restarting = File.ReadAllText(RunFile(quick)), stopping = File.ReadAllText(RunFile(gone));
        await Task.WhenAll(stop, restart);
        await Stop(quick); // The restart still brought it up

        int log = Log.Count;
        Reopen(Monday, goodbye: true, between: () =>
        {
            // The old one ran on until here. This is what it would have left behind.
            void Leave(string id, string text)
            {
                File.WriteAllText(RunFile(id), text);
                RunState run = RunState.Read(id);
                run.Pid = null;
                run.Save(id);
            }
            Leave(quick, restarting);
            Leave(gone, stopping);
            RunState stopped = RunState.Read(gone);
            foreach (string id in new[] { ends, survives })
            {
                RunState run = RunState.Read(id);
                (run.Wanted, run.ComesBack, run.Reason) = (stopped.Wanted, stopped.ComesBack, stopped.Reason);
                run.Save(id);
            }
            RunState somebody = RunState.Read(other);
            somebody.Started = somebody.Started.Value.AddMinutes(-3); // The PID went to somebody else
            somebody.Save(other);
            File.AppendAllText(ServerPath.GetServersConfigs(switched, "WindowsGSM.cfg"), "autostart=\"1\"" + Environment.NewLine);
        }, pickUp: work => { Core.EndExtraMs = 0; work(); });
        Put(ends, "crash");
        await Until(() => Status(ends) == "Stopped" && Status(switched) == "Started" && Idle(switched), "the ones that end and start");
        await Task.Delay(1500); // Long enough for one that shouldn't start
        string Said(string id) => string.Join(" / ", Log.Skip(log).Where(l => l.Contains($"[#{id}]")));
        foreach (var (id, name) in new[] { (gone, "being stopped"), (quick, "restarting") })
        {
            Check(Status(id) == "Stopped" && Processes(id) == 0 && !Wanted(id) && Said(id) == "", $"One that was {name} stays off", Where(id) + Said(id));
        }
        Check(Said(ends).Contains("was being stopped") && !Said(ends).Contains("Crashed") && Processes(ends) == 0 && !Wanted(ends), "One that still ran stays off once it's down", Where(ends) + Said(ends));
        Check(Said(other).Contains("still runs from the folder") && !Wanted(other), "Even if something else runs in its folder", Where(other) + Said(other));
        Check(Said(switched).Contains("Action: Start | Auto start"), "Auto start switched on in the meantime counts", Said(switched));
        await Until(() => !RunState.Read(survives).ComesBack, "the time for the stop", 40);
        Put(survives, "crash");
        await Until(() => Count(Log.Skip(log), survives, "Restart after a crash") == 1 && Idle(survives), "the restart after the crash");
        Check(Processes(survives) == 1 && Said(survives).Contains("was being stopped"), "One that never got the stop is watched like before", Where(survives) + Said(survives));
    }

    // Something else has a file open in the moment WindowsGSM needs it
    private static async Task LockedWhileOpening()
    {
        Reopen(Monday);
        string update = Add(74, "autoupdate=1"), half = Add(75, "autostart=1");
        await Start(update);
        await Start(half);
        string marker = ServerPath.Get("configs", $"restore-{half}.txt");
        int log = Log.Count;
        Reopen(Monday, between: () =>
        {
            EndProcess(half);
            File.WriteAllLines(marker, new[] { "WGSM-Backup-Server-75-20270104080000.zip" });
        }, pickUp: work =>
        {
            Core.UpdateIntervalMs = 1500;
            using (Lock(update))
            using (new FileStream(marker, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { work(); }
        });
        Put(update, "newest", "2");
        await Until(() => Count(Log.Skip(log), update, "Server: Updated (2)") == 1 && Status(update) == "Started" && Idle(update), "the update", 40);
        Check(Processes(update) == 1, "Auto update still looks if WindowsGSM.cfg was locked at first");
        Check(Status(half) == "Stopped" && Processes(half) == 0 && Count(Log.Skip(log), half, "was interrupted") == 1, "Half a restore isn't started, even if nobody can read the note about it", Where(half));

        File.Delete(marker);
        Directory.CreateDirectory(marker); // Can't be deleted like a file
        Check((await Start(half)).Done && Count(Log.Skip(log), half, "couldn't delete its note") == 1, "The log says so if the note stays");
        Directory.Delete(marker);
    }

    // .NET holds a lock on the process while it tells that it has ended. Whoever waits for the core in there and the core itself could block each other.
    private static async Task LookingWhileItEnds()
    {
        string id = Add(46);
        for (int round = 1; round <= 5; round++)
        {
            await Start(id);
            Process p = ServerCore.Metadata(id).Process;
            bool look = true;
            void Look()
            {
                ServerStop.HasExited(p);
                if (look) { Bench.Thread.Post(Look); }
            }
            Bench.Thread.Post(Look);
            Put(id, "crash");
            int expected = round;
            await Until(() => Count(Log, id, "Server: Crashed") == expected, "the core, it hangs", 15);
            look = false;
            await Until(() => Status(id) == "Crashed", "the crash");
        }
        Check(true, "The core can look at a server in the moment it ends");
    }

    // Like an editor or a virus scanner that doesn't let go
    private static FileStream Lock(string id) => new FileStream(ServerPath.GetServersConfigs(id, "WindowsGSM.cfg"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    private static string Where(string id) => $"{Status(id)}, {Processes(id)} processes, wanted: {Wanted(id)}";

    // The number of players in the list makes SetState read WindowsGSM.cfg too
    private static void ShowPlayers(string id) => Core.Run(() => Core.Find(id).Maxplayers = "3/10");

    private static async Task LockedStop()
    {
        string id = Add(60, "autorestart=1");
        await Start(id);
        ShowPlayers(id);
        Answer answer;
        using (Lock(id)) { answer = await Stop(id); }
        Check(!answer.Done && Status(id) == "Started" && Processes(id) == 1 && Wanted(id) && Idle(id) && ServerCore.Metadata(id).StoppingProcess == null, "A stop that can't begin leaves the server as it was", Where(id));
        Check(Count(Log, id, "WindowsGSM.cfg") == 1, "And the log says why");
        Put(id, "crash");
        await Until(() => Count(Log, id, "Restart after a crash") == 1 && Idle(id), "the restart after the crash");
        Check(Processes(id) == 1, "It's still restarted after a crash", Where(id));
        Check((await Stop(id)).Done && Status(id) == "Stopped" && Processes(id) == 0 && !Wanted(id), "The next stop works", Where(id));

        await Start(id);
        using (Lock(id)) { await Restart(id); }
        Check(Status(id) == "Started" && Processes(id) == 1 && Wanted(id), "Neither does a restart that can't begin", Where(id));
        Check((await Kill(id)).Done, "Kill works after that");
        await Until(() => Processes(id) == 0, "the end after Kill");
        Check(Status(id) == "Stopped", "And ends the right one", Where(id));
    }

    // The restart schedule must not end with one that went wrong
    private static async Task LockedRestart()
    {
        string id = Add(61, "autorestart=1", "restartcrontab=1", "crontabformat=* * * * *");
        await Start(id);
        using (Lock(id)) { await Until(() => Count(Log, id, "WindowsGSM.cfg") > 0, "a planned restart that can't begin", 70); }
        await Until(() => Idle(id), "its end");
        Check(Status(id) == "Started" && Processes(id) == 1 && Wanted(id), "A planned restart that can't begin leaves the server as it was", Where(id));
        await Until(() => Count(Log, id, "Server: Restarted") > 0, "the next planned restart", 70);
        Check(true, "The next planned restart still comes");
        await Until(() => Idle(id), "its end");
        await Stop(id);
    }

    // Used to end WindowsGSM
    private static async Task LockedCrash()
    {
        string id = Add(62, "autorestart=1");
        await Start(id);
        ShowPlayers(id);
        using (Lock(id))
        {
            Put(id, "crash");
            await Until(() => Count(Log, id, "Server: Crashed") == 1, "the crash");
            await Task.Delay(2500);
        }
        await Until(() => Status(id) == "Started" && Idle(id), "the start after the crash");
        Check(Processes(id) == 1 && Core.Run(() => Core.Find(id).Maxplayers) == "10", "A crash while WindowsGSM.cfg is locked is one like any other", Where(id));
        await Stop(id);
    }

    // run.json could be written, the old file with the PID couldn't
    private static async Task NoPidFile()
    {
        string auto = Add(63, "autostart=1"), other = Add(64, "autorestart=1"), stopped = Add(65, "autostart=1");
        string[] all = { auto, other, stopped };
        await Start(stopped);
        string Blocked(string id) => ServerPath.GetServersCache(id, "pid.new");
        foreach (string id in all) { Directory.CreateDirectory(Blocked(id)); }
        await Start(auto);
        await Start(other);
        await Stop(stopped);
        foreach (string id in all) { Directory.Delete(Blocked(id)); }
        int pid = ServerCore.Metadata(auto).Process.Id;
        Reopen(Monday);
        await Task.Delay(2000);
        Check(Status(auto) == "Started" && ServerCore.Metadata(auto).Process?.Id == pid && Processes(auto) == 1, "Without the file with the PID a server is still picked up", Where(auto));
        Check(Status(other) == "Started" && Processes(other) == 1, "Also without Auto start", Where(other));
        Check(Status(stopped) == "Stopped" && Processes(stopped) == 0, "And one that was stopped stays off", Where(stopped));
        await Task.WhenAll(Stop(auto), Stop(other));
    }

    private static async Task SwitchedOffInLine()
    {
        string first = Add(66, "autostart=1"), second = Add(67, "autostart=1");
        await Task.WhenAll(Start(first), Start(second));
        Reopen(Monday, between: () =>
        {
            foreach (string id in new[] { first, second }) { EndProcess(id); }
            Put(first, "slow-start");
        });
        Check(Wanted(second), "A server that waits for its turn should run");
        Core.Run(() => ServerCore.Metadata(second).AutoStart = false);
        await Until(() => Status(first) == "Started" && Idle(first), "the first one");
        await Until(() => !Wanted(second), "the second one");
        Check(Status(second) == "Stopped" && Processes(second) == 0, "Auto start switched off in the meantime counts", Where(second));
        await Stop(first);
    }

    // It restarts with the update while the look for it still waits for Steam
    private static async Task UpdatedWhileAsking()
    {
        string id = Add(68, "autoupdate=1", "updateonstart=1");
        Core.UpdateIntervalMs = 1500;
        await Start(id);
        Put(id, "newest", "2");
        Put(id, "slow-answer");
        await Until(() => Has(id, "asked"), "the look for an update");
        await Restart(id);
        int starts = StandInGame.Calls.Count(call => call == id + " start");
        await Task.Delay(8000);
        int after = StandInGame.Calls.Count(call => call == id + " start");
        Check(File.ReadAllText(ServerPath.GetServersServerFiles(id, "version")) == "2" && after == starts, "An update that is already in doesn't restart the server again", $"{after - starts} more starts");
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

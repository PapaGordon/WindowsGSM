using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM;
using WindowsGSM.Core;
using WindowsGSM.Functions;

// One thread that does everything in turn, like the one of a window but without a window
sealed class CoreThread
{
    // WPF has a new one for everything it does. So what comes after an await waits in line, and something else can get in between.
    private sealed class Turn : SynchronizationContext
    {
        private readonly CoreThread _core;
        public Turn(CoreThread core) { _core = core; }
        public override void Post(SendOrPostCallback work, object state) => _core._work.Add(() => work(state));
        public override SynchronizationContext CreateCopy() => new Turn(_core);
    }

    private readonly BlockingCollection<Action> _work = new BlockingCollection<Action>();
    private readonly Thread _thread;
    public readonly ConcurrentQueue<Exception> Errors = new ConcurrentQueue<Exception>();

    public CoreThread()
    {
        _thread = new Thread(() =>
        {
            foreach (Action work in _work.GetConsumingEnumerable())
            {
                SynchronizationContext.SetSynchronizationContext(new Turn(this));
                try { work(); }
                catch (Exception e) { Errors.Enqueue(e); }
            }
        }) { IsBackground = true, Name = "Core" };
        _thread.Start();
    }

    public bool Here => Thread.CurrentThread == _thread;

    public void Post(Action work) => _work.Add(work);

    public void Do(Action work)
    {
        if (Here) { work(); return; }

        Exception error = null;
        using (var done = new ManualResetEventSlim())
        {
            _work.Add(() =>
            {
                try { work(); }
                catch (Exception e) { error = e; }
                finally { done.Set(); }
            });
            done.Wait();
        }
        if (error != null) { throw new InvalidOperationException(error.Message, error); }
    }
}

// The game. Files in the folder of the server tell it what to do.
public class StandInGame
{
    public const string FullName = "Stand-in [Test.cs]";
    public static readonly ConcurrentQueue<string> Calls = new ConcurrentQueue<string>();

    private readonly ServerConfig _config;
    public StandInGame(ServerConfig config) { _config = config; }

    public string Error, Notice;
    public string StartPath = "StandIn.exe";
    public bool AllowsEmbedConsole = true;
    public object QueryMethod = null;
    public int StopSeconds = 10;

    protected string In(string name) => ServerPath.GetServersServerFiles(_config.ServerID, name);
    private void Note(string text) => Calls.Enqueue($"{_config.ServerID} {text}");

    public string GetLocalBuild() => File.Exists(In("version")) ? File.ReadAllText(In("version")) : "1";
    public async Task<string> GetRemoteBuild()
    {
        // Only the first one who asks has to wait
        if (File.Exists(In("slow-answer")) && !File.Exists(In("asked")))
        {
            File.WriteAllText(In("asked"), "");
            await Task.Delay(6000);
        }
        return File.Exists(In("newest")) ? File.ReadAllText(In("newest")) : "1";
    }

    public async Task<Process> Update(bool validate = false, string custom = null)
    {
        Note("update");
        await Task.Delay(File.Exists(In("slow-update")) ? 3000 : 100);
        if (File.Exists(In("no-update"))) { Error = "No update today"; return null; }
        File.WriteAllText(In("version"), await GetRemoteBuild());
        return null;
    }

    public async Task<Process> Start()
    {
        Note("start");
        if (File.Exists(In("slow-start"))) { await Task.Delay(3000); }
        if (File.Exists(In("no-start"))) { Error = "No start today"; return null; }
        if (File.Exists(In("notice"))) { Notice = "Something to know"; }

        var p = new Process
        {
            StartInfo =
            {
                FileName = In(StartPath), WorkingDirectory = In(""), UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true
            },
            EnableRaisingEvents = true
        };
        p.OutputDataReceived += new ServerConsole(_config.ServerID).AddOutput;
        p.Start();
        p.BeginOutputReadLine();
        return p;
    }

    public Task Stop(Process p)
    {
        Note("stop");
        return Task.Run(() => p.StandardInput.WriteLine("stop"));
    }
}

// Has a log like DayZ and can end with the exit code of a kill
public class StandInDayZ : StandInGame
{
    public new const string FullName = "Stand-in DayZ [Test.cs]";
    public StandInDayZ(ServerConfig config) : base(config) { }

    private bool Has(string name) => File.Exists(In(name));
    private string Rpt(Process p) => In(Path.Combine("profile", $"DayZServer_{p.StartTime.Ticks}.RPT"));

    public new async Task<Process> Start()
    {
        Process p = await base.Start();
        // Files get a slightly older time than processes, up to 16 ms. The real one takes longer until it opens its log.
        await Task.Delay(200);
        Directory.CreateDirectory(In("profile"));
        File.WriteAllText(Rpt(p), "Mission read.\n");
        return p;
    }

    public new Task Stop(Process p)
    {
        if (Has("finishes")) { File.AppendAllText(Rpt(p), "--- " + DayZShutdown.Marker + " ---\n"); }
        if (Has("ended-here")) { return Task.Run(() => ServerStop.Kill(p)); }
        if (Has("ended-elsewhere")) { return Task.Run(() => p.Kill()); }
        return base.Stop(p);
    }
}

static class Bench
{
    public static CoreThread Thread;
    public static ServerCore Core;
    public static readonly ConcurrentQueue<string> Log = new ConcurrentQueue<string>();
    public static readonly ConcurrentQueue<string> States = new ConcurrentQueue<string>();
    public static int WrongThread;

    public static void Open()
    {
        foreach (string folder in new[] { "servers", "backups", "logs", "configs" })
        {
            string path = Path.Combine(MainWindow.WGSM_PATH, folder);
            if (Directory.Exists(path)) { Directory.Delete(path, true); }
        }
        ServerPath.CreateAndFixDirectories();

        Thread = new CoreThread();
        NewCore(null);
    }

    // As if WindowsGSM was closed and opened again. The servers run on.
    // goodbye: with its X. session: the time somebody signed in to Windows.
    // pickUp: gets the step that takes over the servers, to do something around it
    public static void Reopen(string session, bool goodbye = false, Action between = null, Action<Action> pickUp = null)
    {
        Thread.Do(() =>
        {
            Core.Closed = true;
            if (goodbye) { Core.SayGoodbye(); }
        });
        between?.Invoke();
        NewCore(session);
        Thread.Do(() =>
        {
            Core.LoadServers();
            if (pickUp == null) { Core.PickUpServers(); } else { pickUp(Core.PickUpServers); }
            Core.AutoStart();
        });
    }

    private static void NewCore(string session)
    {
        Thread.Do(() =>
        {
            Core = new ServerCore(Thread.Do, session);
            Core.Plugins = new List<PluginMetadata> { new PluginMetadata { IsLoaded = true, FullName = StandInGame.FullName, FileName = "Test.cs", Type = typeof(StandInGame) }, new PluginMetadata { IsLoaded = true, FullName = StandInDayZ.FullName, FileName = "Test.cs", Type = typeof(StandInDayZ) } };
            Core.Logged += line => { Look(); Log.Enqueue(line.Trim()); };
            Core.StateChanged += server => { Look(); States.Enqueue($"{server.ID} {server.Status}"); };
        });
    }

    private static void Look() { if (!Thread.Here) { Interlocked.Increment(ref WrongThread); } }

    // settings: key=value, on top of everything being off
    public static string Add(int id, params string[] settings)
    {
        string files = ServerPath.GetServersServerFiles(id.ToString());
        Directory.CreateDirectory(files);
        Directory.CreateDirectory(Path.GetDirectoryName(ServerPath.GetServersConfigs(id.ToString(), "WindowsGSM.cfg")));
        Directory.CreateDirectory(ServerPath.GetServersConfigs(id.ToString(), "Crontab")); // WindowsGSM makes one that only administrators can open
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Server"))) { File.Copy(file, Path.Combine(files, Path.GetFileName(file)), true); }

        var values = new Dictionary<string, string>
        {
            ["servergame"] = StandInGame.FullName, ["servername"] = "Server " + id, ["serverip"] = "127.0.0.1", ["serverport"] = (29000 + id).ToString(), ["serverqueryport"] = (29000 + id).ToString(),
            ["servermaxplayer"] = "10", ["autofirewall"] = "0", ["embedconsole"] = "1", ["cpupriority"] = "2", ["stoptimeout"] = "10"
        };
        foreach (string setting in settings) { values[setting.Split('=')[0]] = setting.Split('=')[1]; }
        File.WriteAllLines(ServerPath.GetServersConfigs(id.ToString(), "WindowsGSM.cfg"), values.Select(v => $"{v.Key}=\"{v.Value}\""));
        Core.Run(() => Core.LoadServers());
        return id.ToString();
    }

    // The server deletes some of these files itself, and two checks can write the same one
    public static void Put(string id, string name, string text = "")
    {
        for (int left = 50; ; left--)
        {
            try { File.WriteAllText(ServerPath.GetServersServerFiles(id, name), text); return; }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && left > 0) { System.Threading.Thread.Sleep(20); }
        }
    }
    public static void Remove(string id, string name) => File.Delete(ServerPath.GetServersServerFiles(id, name));
    public static bool Has(string id, string name) => File.Exists(ServerPath.GetServersServerFiles(id, name));

    // Gives a command the way the window does, on the thread of the core. The answer comes later.
    public static Task<Answer> Give(string id, Func<ServerTable, Task<Answer>> command) => Core.Run(() => command(Core.Find(id)));

    public static Task<Answer> Start(string id) => Give(id, s => Core.Start(s, Sender.Window));
    public static Task<Answer> Stop(string id) => Give(id, s => Core.Stop(s, Sender.Window));
    public static Task<Answer> Restart(string id) => Give(id, s => Core.Restart(s, Sender.Window));
    public static Task<Answer> Update(string id) => Give(id, s => Core.Update(s, Sender.Window));
    public static Task<Answer> Backup(string id) => Give(id, s => Core.Backup(s, Sender.Window));
    public static Task<Answer> Kill(string id) => Give(id, s => Task.FromResult(Core.Kill(s, Sender.Window)));

    public static string Status(string id) => Core.Run(() => Core.Find(id).Status);
    public static bool Idle(string id) => Core.Run(() => ServerCore.Metadata(id).Operation == null);

    private static IEnumerable<Process> StandIns() => Process.GetProcesses().Where(p => p.ProcessName.StartsWith("StandIn"));

    // Processes that run from the folder of this server
    public static int Processes(string id)
    {
        string folder = ServerPath.GetServersServerFiles(id);
        return StandIns().Count(p => { try { return p.MainModule.FileName.StartsWith(folder, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } });
    }

    public static async Task Until(Func<bool> check, string what, int seconds = 40)
    {
        var watch = Stopwatch.StartNew();
        while (!check())
        {
            if (watch.Elapsed.TotalSeconds > seconds) { throw new TimeoutException($"Waited {seconds} seconds in vain: {what}"); }
            await Task.Delay(30);
        }
    }

    public static int Count(IEnumerable<string> where, string id, string text) => where.Count(line => (line.Contains($"[#{id}]") || line.StartsWith(id + " ")) && line.Contains(text));

    public static void Close()
    {
        foreach (Process p in StandIns())
        {
            try { if (p.MainModule.FileName.StartsWith(MainWindow.WGSM_PATH, StringComparison.OrdinalIgnoreCase)) { p.Kill(); } } catch (Exception) { }
        }
    }
}

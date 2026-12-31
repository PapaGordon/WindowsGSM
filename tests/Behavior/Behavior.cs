// A game for tests. The server is a stand-in, and the plugin itself presses the buttons and writes down what WindowsGSM does.
// The same steps run with a released version and with the new one, see README.md.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Query;

namespace WindowsGSM.Plugins
{
    public class Behavior
    {
        public Plugin Plugin = new Plugin { name = "WindowsGSM.Behavior", author = "Test", description = "Stand-in", version = "1.0", url = "https://example.com", color = "#808080" };

        private readonly ServerConfig _serverData;
        public Behavior(ServerConfig serverData)
        {
            _serverData = serverData;
            Recorder.Attach();
        }

        public string Error, Notice;
        public string FullName = "Stand-in Server";
        public string StartPath = "StandIn.exe";
        public bool AllowsEmbedConsole = true;
        public int PortIncrements = 1;
        public object QueryMethod = new A2S();
        public string Port = "28000", QueryPort = "28000", Defaultmap = "map", Maxplayers = "10", Additional = "";
        public int StopSeconds = 15;
        public string WarnCommand = "say {message}";

        private string File_(string name) => ServerPath.GetServersServerFiles(_serverData.ServerID, name);
        private void Note(string text) => Recorder.Note(_serverData.ServerID, "call", $"{text} while {MainWindow._serverMetadata[int.Parse(_serverData.ServerID)].ServerStatus}");

        public void CreateServerCFG() { }
        public Task<Process> Install() => Task.FromResult<Process>(null);
        public bool IsInstallValid() => true;
        public bool IsImportValid(string path) => true;
        public string GetLocalBuild() => File.Exists(File_("version")) ? File.ReadAllText(File_("version")).Trim() : "1";
        public Task<string> GetRemoteBuild() => Task.FromResult(File.Exists(File_("newest")) ? File.ReadAllText(File_("newest")).Trim() : "1");

        public async Task<Process> Update(bool validate = false, string custom = null)
        {
            Note(validate ? "Update, all files" : "Update");
            await Task.Delay(File.Exists(File_("slow-update")) ? 8000 : 700);
            if (File.Exists(File_("no-update"))) { Error = "No update today"; return null; }
            File.WriteAllText(File_("version"), await GetRemoteBuild());
            return null;
        }

        public async Task<Process> Start()
        {
            Note($"Start with \"{_serverData.ServerParam}\"");
            if (File.Exists(File_("no-start"))) { Error = "No start today"; return null; }
            if (File.Exists(File_("notice"))) { Notice = "Something to know"; }

            var p = new Process
            {
                StartInfo =
                {
                    FileName = File_(StartPath),
                    Arguments = _serverData.ServerQueryPort,
                    WorkingDirectory = File_(""),
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };
            if (AllowsEmbedConsole)
            {
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardInput = p.StartInfo.RedirectStandardOutput = true;
                p.OutputDataReceived += new ServerConsole(_serverData.ServerID).AddOutput;
            }

            p.Start();
            if (AllowsEmbedConsole) { p.BeginOutputReadLine(); }
            return p;
        }

        public async Task Stop(Process p)
        {
            Note("Stop");
            await Task.Run(() => ServerStop.SendCommand(p, "stop"));
        }
    }

    // Writes one file per server: log lines, the status in the list, calls into the plugin and Discord alerts, in the order they happen
    public static class Recorder
    {
        public static readonly string Folder = Path.Combine(MainWindow.WGSM_PATH, "behavior");
        private static readonly object Lock = new object();
        private static readonly Dictionary<string, long> Read = new Dictionary<string, long>();
        private static readonly HashSet<ServerTable> Watched = new HashSet<ServerTable>();
        private static readonly Dictionary<string, int> Changes = new Dictionary<string, int>();
        private static bool _attached;

        public static MainWindow Window => (MainWindow)Application.Current.MainWindow;
        public static DataGrid Grid => (DataGrid)Window.FindName("ServerGrid");

        public static void Attach()
        {
            if (_attached || Application.Current?.MainWindow == null || !Application.Current.Dispatcher.CheckAccess() || Grid == null) { return; }
            _attached = true;

            Directory.CreateDirectory(Folder);
            // What the version before this one wrote was read by it
            foreach (string log in Logs()) { Read[log] = new FileInfo(log).Length; }

            ((INotifyCollectionChanged)Grid.Items).CollectionChanged += (s, e) => Watch();
            Watch();
            Task.Run(TakeAlerts);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (s, e) => { lock (Lock) { TakeLog(); } };
            timer.Start();
            WatchPauses();
            Window.Loaded += (s, e) => Director.Run();
        }

        // Two seconds without an answer end up in times.txt. All three at once is the machine, the window alone is WindowsGSM.
        private static void WatchPauses()
        {
            Dispatcher window = Application.Current.Dispatcher;
            var answered = new Dictionary<string, Func<Action, object>>
            {
                ["window"] = answer => window.BeginInvoke(answer),
                ["thread pool"] = answer => Task.Run(answer),
                ["machine"] = answer => { answer(); return null; }
            };
            foreach (var one in answered)
            {
                new Thread(() =>
                {
                    var done = new AutoResetEvent(false);
                    var watch = new Stopwatch();
                    while (true)
                    {
                        watch.Restart();
                        one.Value(() => done.Set());
                        done.WaitOne();
                        Thread.Sleep(100);
                        if (watch.ElapsedMilliseconds < 2000) { continue; }
                        lock (Lock) { File.AppendAllText(Path.Combine(Folder, "times.txt"), $"{DateTime.Now:HH:mm:ss.fff} PAUSE {one.Key}: {watch.ElapsedMilliseconds} ms{Environment.NewLine}"); }
                    }
                }) { IsBackground = true }.Start();
            }
        }

        private static void Watch()
        {
            foreach (ServerTable row in Grid.Items.OfType<ServerTable>())
            {
                if (!Watched.Add(row)) { continue; }
                if (row.Status != "Stopped") { Note(row.ID, "list", row.Status); }
                row.PropertyChanged += (s, e) => 
                {
                    if (e.PropertyName != nameof(ServerTable.Status)) { return; }
                    Changes[row.ID] = ChangesOf(row.ID) + 1;
                    Note(row.ID, "list", row.Status);
                };
            }
        }

        // How often the status in the list has changed
        public static int ChangesOf(string server) => Changes.TryGetValue(server, out int count) ? count : 0;

        public static void Note(string server, string kind, string text)
        {
            lock (Lock)
            {
                TakeLog();
                Write(server, kind, text);
            }
        }

        private static void Write(string server, string kind, string text)
        {
            text = text.Replace(MainWindow.WGSM_PATH, "<folder>").Replace(MainWindow.WGSM_VERSION, "<version>");
            text = Regex.Replace(text, @"planned restart at \d\d:\d\d", "planned restart at <time>");
            File.AppendAllText(Path.Combine(Folder, server + ".txt"), $"{kind,-8}{text}{Environment.NewLine}");
            File.AppendAllText(Path.Combine(Folder, "times.txt"), $"{DateTime.Now:HH:mm:ss.fff} #{server} {kind,-8}{text}{Environment.NewLine}");
        }

        private static IEnumerable<string> Logs() => Directory.Exists(ServerPath.GetLogs())
            ? Directory.GetFiles(ServerPath.GetLogs(), "L????????.log").OrderBy(name => name) : Enumerable.Empty<string>();

        private static void TakeLog()
        {
            foreach (string log in Logs())
            {
                Read.TryGetValue(log, out long from);
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length <= from) { continue; }
                    stream.Position = from;
                    string text = new StreamReader(stream, Encoding.UTF8).ReadToEnd();
                    int end = text.LastIndexOf('\n') + 1;
                    Read[log] = from + Encoding.UTF8.GetByteCount(text.Substring(0, end));
                    foreach (string line in text.Substring(0, end).Split('\n'))
                    {
                        Match m = Regex.Match(line.TrimEnd('\r'), @"^\[[^\]]+\]\[#(\d+)\] (.*)$");
                        if (m.Success) { Write(m.Groups[1].Value, "log", m.Groups[2].Value); }
                    }
                }
            }
        }

        // Discord's side of the alerts: http://localhost:8091/<server>
        private static void TakeAlerts()
        {
            var listener = new HttpListener();
            listener.Prefixes.Add("http://localhost:8091/");
            listener.Start();
            while (true)
            {
                HttpListenerContext call = listener.GetContext();
                string body = new StreamReader(call.Request.InputStream, Encoding.UTF8).ReadToEnd();
                try
                {
                    JObject message = JObject.Parse(body);
                    JToken embed = message["embeds"]?.First;
                    string fields = embed == null ? "" : string.Join(" | ", embed["fields"].Select(f => $"{f["name"]}: {f["value"]}")) + $" | {embed["author"]["name"]} | {embed["footer"]["text"]}";
                    Note(call.Request.Url.AbsolutePath.Trim('/'), "discord", $"{message["username"]} | {message["content"]} | {fields}");
                }
                catch (Exception e) { Note("0", "discord", e.Message); }
                call.Response.StatusCode = 204;
                call.Response.Close();
            }
        }
    }

    // Runs the steps, each server for itself and all at the same time
    public static class Director
    {
        private static readonly SemaphoreSlim OneQuestion = new SemaphoreSlim(1, 1);
        private static MainWindow Window => Recorder.Window;

        public static async void Run()
        {
            string phase = File.ReadAllText(Path.Combine(Recorder.Folder, "phase")).Trim();
            await Task.Delay(4000);
            var all = Scripts(phase).Where(s => Row(s.Key) != null).Select(s => Play(s.Key, s.Value)).ToList();
            await Task.WhenAll(all);
            await Task.Delay(1500);
            File.WriteAllText(Path.Combine(Recorder.Folder, "done"), "");

            // The next phase starts after the window was closed with its X
            if (phase == "2") { await new Server(30).Confirm(() => Window.Close()); }
        }

        private static async Task Play(int id, Func<Server, Task> script)
        {
            try { await script(new Server(id)); }
            catch (Exception e) { Recorder.Note(id.ToString(), "!!", e.Message); }
        }

        private static ServerTable Row(int id) => Recorder.Grid.Items.OfType<ServerTable>().FirstOrDefault(r => r.ID == id.ToString());

        // What one server goes through
        public class Server
        {
            private readonly int _id;
            private readonly string _name;
            private int _changes;
            public Server(int id) { _id = id; _name = id.ToString(); }

            public MainWindow.ServerMetadata Data => MainWindow._serverMetadata[_id];
            public string Status => Row(_id)?.Status ?? "not in the list";
            public void Note(string text) => Recorder.Note(_name, "", text);
            public void Title(string text) => Recorder.Note(_name, "==", text);

            private string Path_(string name) => ServerPath.GetServersServerFiles(_name, name);
            public void Put(string name, string text = "") => File.WriteAllText(Path_(name), text);
            public string Get(string name) => File.Exists(Path_(name)) ? File.ReadAllText(Path_(name)) : "nothing";
            public void Remove(string name) => File.Delete(Path_(name));

            public async Task Until(string what, Func<bool> check, int seconds = 90)
            {
                var watch = Stopwatch.StartNew();
                while (!check())
                {
                    if (watch.Elapsed.TotalSeconds > seconds) { throw new Exception($"Waited {seconds} seconds in vain: {what}. The list says {Status}."); }
                    await Task.Delay(50);
                }
            }

            // Shown in the list and really over: nothing happens for a moment
            public async Task Is(string status, int seconds = 90)
            {
                await Until(status, () => Status == status, seconds);
                await Quiet();
            }

            // Something happened since the last Quiet(). A quick restart is over before the next look at the list.
            public Task Changes(string what, int seconds = 90) => Until(what, () => Recorder.ChangesOf(_name) != _changes, seconds);

            public async Task Quiet(int milliseconds = 1500)
            {
                string file = Path.Combine(Recorder.Folder, _name + ".txt");
                long length = -1;
                while (length != new FileInfo(file).Length)
                {
                    length = new FileInfo(file).Length;
                    await Task.Delay(milliseconds);
                }
                _changes = Recorder.ChangesOf(_name);
            }

            public void Click(string button)
            {
                Recorder.Note(_name, ">", button);
                Recorder.Grid.SelectedItem = Row(_id);
                ((ButtonBase)Window.FindName("button_" + button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }

            public void Menu(params string[] path)
            {
                Recorder.Note(_name, ">", string.Join(" > ", path));
                Recorder.Grid.SelectedItem = Row(_id);
                ItemsControl menu = Find<System.Windows.Controls.Menu>(Window, m => m.Items.OfType<MenuItem>().Any(i => (string)i.Header == path[0]));
                foreach (string header in path) { menu = menu.Items.OfType<MenuItem>().First(i => i.Header as string == header); }
                menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            }

            // A click that asks first, and the answer. One at a time, there is only one window.
            public async Task Confirm(Action click)
            {
                await OneQuestion.WaitAsync();
                try
                {
                    click();
                    Button yes = null;
                    await Until("a question", () => (yes = Find<Button>(Window, b => b.Name == "PART_AffirmativeButton" && b.IsVisible)) != null, 20);
                    await Task.Delay(400);
                    yes.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    await Until("the question to go away", () => Find<Button>(Window, b => b.Name == "PART_AffirmativeButton" && b.IsVisible) == null, 20);
                    await Task.Delay(1000); // The gray behind it still fades. A new question in that moment, and MahApps can forget the answer to this one.
                }
                finally { OneQuestion.Release(); }
            }

            public async Task Start(int seconds = 90) { Click("Start"); await Is("Started", seconds); }
            public async Task Stop() { Click("Stop"); await Is("Stopped"); }
            public async Task Restart() { Click("Restart"); await Changes("the restart"); await Is("Started"); }

            // The way of the Discord bot, without Discord
            public async Task Discord(string what, params object[] more)
            {
                Recorder.Note(_name, ">", $"Discord: {what} {string.Join(" ", more)}");
                object target = Window.GetType().GetProperty("Core")?.GetValue(Window) ?? Window; // Up to 1.26 the window did this
                var method = target.GetType().GetMethod(what + "ServerById") ?? target.GetType().GetMethod(what + "ById");
                var values = new List<object> { _name };
                values.AddRange(more);
                Type sender = method.GetParameters()[values.Count].ParameterType;
                if (sender == typeof(string)) { values.Add("42"); values.Add("Admin"); } // Up to 1.26
                else { values.Add(sender.GetMethod("Discord").Invoke(null, new object[] { "42", "Admin" })); }
                while (values.Count < method.GetParameters().Length) { values.Add(method.GetParameters()[values.Count].DefaultValue); }
                object result = await (dynamic)method.Invoke(target, values.ToArray());
                if (result.GetType().GetField("Refused") != null)
                {
                    // Before, this was about the server: it's true if it runs, no matter who started it
                    result = (bool)((dynamic)result).Done || (what == "Start" && Status == "Started") || (what == "Stop" && Status == "Stopped");
                }
                Note($"Discord answer: {result}");
                await Quiet();
            }

            // Is the output of the run before still there?
            public void Mark() => Data.ServerConsole.Add("a line from before");
            public void Console() => Note(Data.ServerConsole.Get().Contains("a line from before") ? "The console still has its old lines" : "The console was cleared");

            public void Look()
            {
                string pid = Cache("pid");
                string process = "none";
                if (int.TryParse(pid, out int number) && number > 0) { try { process = Process.GetProcessById(number).HasExited ? "ended" : "running"; } catch (ArgumentException) { process = "gone"; } }
                string window = Cache("windowsIntPtr");
                Note($"Files: pid {(pid == "-1" ? pid : process)}, name \"{Cache("processName")}\", window {(window == "0" ? "0" : "known")}, state {Cache("state")}. {Data.ServerStatus}, crashes {Data.CrashGuard.Crashes}, short runs {Data.CrashGuard.QuickExits}, update waits {Data.UpdateWaiting}, backups {Backups().Length}, version {Get("version")}");
            }

            private string Cache(string name)
            {
                string file = Path.Combine(ServerPath.GetServersCache(_name), name);
                return File.Exists(file) ? File.ReadAllText(file).Trim() : "-";
            }

            public string[] Backups() => Directory.Exists(Path.Combine(MainWindow.WGSM_PATH, "backups", _name)) ? Directory.GetFiles(Path.Combine(MainWindow.WGSM_PATH, "backups", _name), "*.zip") : new string[0];

            // A restart by the schedule, so many full minutes from now
            public void Schedule(double minutes)
            {
                DateTime at = DateTime.Now.AddMinutes(minutes);
                string format = $"{at.Minute} {at.Hour} * * *";
                ServerConfig.SetSetting(_name, ServerConfig.SettingName.CrontabFormat, format);
                ServerConfig.SetSetting(_name, ServerConfig.SettingName.RestartCrontab, "1");
                Data.CrontabFormat = format;
                Data.RestartCrontab = true;
            }

            public async Task Runs(double seconds)
            {
                await Until("the run", () => DateTime.UtcNow - Data.StartedAt > TimeSpan.FromSeconds(seconds), (int)seconds + 30);
            }
        }

        private static T Find<T>(DependencyObject from, Func<T, bool> check) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(from, i);
                if (child is T match && check(match)) { return match; }
                if (Find(child, check) is T deeper) { return deeper; }
            }
            return null;
        }

        private static async Task AfterCrash(Server s, string end)
        {
            await s.Start(); s.Mark();
            s.Title("ends after more than a minute");
            await s.Runs(65); s.Put(end); await s.Changes("the end"); await s.Is("Started"); s.Console(); s.Look();
            s.Title("ends again right away");
            s.Put(end); await s.Changes("the end"); await s.Is("Started"); s.Look();
            s.Title("ends every time");
            s.Put("crash-soon"); await s.Is("Crashed", 240); s.Look(); s.Remove("crash-soon");
            s.Title("started by hand");
            await s.Start(); s.Look(); await s.Stop();
        }

        private static async Task UntilWaiting(Server s)
        {
            s.Put("players"); s.Put("newest", "2");
            await s.Start(); s.Schedule(35); s.Mark(); s.Look();
            await s.Until("the update that waits", () => s.Data.UpdateWaiting, 32 * 60); await s.Quiet(); s.Look();
        }

        private static Dictionary<int, Func<Server, Task>> Scripts(string phase)
        {
            if (phase == "2") { return Reopened(); }
            if (phase == "3") { return new Dictionary<int, Func<Server, Task>> { [30] = async s => { await s.Quiet(4000); s.Look(); }, [34] = async s => { await s.Quiet(4000); s.Look(); }, [35] = async s => { await s.Quiet(4000); s.Look(); }, [36] = async s => { await s.Quiet(4000); s.Look(); } }; }

            return new Dictionary<int, Func<Server, Task>>
            {
                [1] = async s =>
                {
                    s.Title("by hand, nothing switched on"); s.Mark(); await s.Start(); s.Console(); s.Look();
                    s.Mark(); await s.Restart(); s.Console(); s.Look();
                    await s.Stop(); s.Look();
                    await s.Confirm(() => s.Click("Update")); await s.Changes("the update"); await s.Is("Stopped");
                    await s.Confirm(() => s.Menu("Actions", "Update", "Check and repair files")); await s.Changes("the check"); await s.Is("Stopped");
                    await s.Confirm(() => s.Click("Backup")); await s.Changes("the backup"); await s.Is("Stopped"); s.Look();
                    await s.Start(); s.Click("Kill"); await s.Is("Stopped"); s.Look();
                },
                [2] = async s =>
                {
                    s.Title("by hand, backup and update on start"); s.Put("notice");
                    await s.Start(); s.Look(); s.Mark(); await s.Restart(); s.Console(); s.Look(); await s.Stop();
                },
                [3] = async s =>
                {
                    s.Title("with its own window"); await s.Start(); await s.Quiet(3000); s.Look(); await s.Restart(); await s.Quiet(3000); s.Look(); await s.Stop(); s.Look();
                },
                [4] = async s =>
                {
                    s.Title("schedule, everything on"); s.Put("notice"); await s.Start(); s.Mark(); s.Schedule(2);
                    await s.Changes("the schedule", 150); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [5] = async s =>
                {
                    s.Title("schedule with a warning, nothing else on"); s.Put("players"); await s.Start(); s.Mark(); s.Schedule(3);
                    await s.Changes("the schedule", 210); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [6] = async s => { s.Title("crash, everything on"); s.Put("notice"); await AfterCrash(s, "crash"); },
                [7] = async s =>
                {
                    s.Title("crash, no restart"); await s.Start(); s.Mark(); s.Put("crash"); await s.Is("Crashed"); s.Console(); s.Look();
                    await s.Start(); s.Look(); await s.Runs(65); s.Put("crash"); await s.Is("Crashed"); s.Look();
                },
                [8] = async s => { s.Title("closes itself, everything on"); await AfterCrash(s, "close"); },
                [9] = async s => { s.Title("closes itself, no restart"); await s.Start(); await s.Runs(65); s.Put("close"); await s.Is("Stopped"); s.Look(); },
                [10] = async s =>
                {
                    s.Title("hangs, everything on"); s.Put("notice"); await s.Start(); s.Mark();
                    await s.Until("players", () => Row(10).Maxplayers.Contains("/")); s.Put("hang");
                    await s.Changes("the hang", 420); s.Remove("hang"); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [11] = async s =>
                {
                    s.Title("hangs, no restart"); await s.Start();
                    await s.Until("players", () => Row(11).Maxplayers.Contains("/")); s.Put("hang"); await s.Is("Not responding", 420); s.Look();
                    s.Remove("hang"); await s.Is("Started"); s.Look(); await s.Stop();
                },
                [12] = async s =>
                {
                    s.Title("auto update, everything on"); s.Put("notice"); s.Put("newest", "2"); await s.Start(); s.Put("newest", "3"); s.Mark();
                    await s.Changes("the update", 32 * 60); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [13] = async s =>
                {
                    s.Title("auto update fails"); await s.Start(); s.Put("newest", "2"); s.Put("no-update"); s.Mark();
                    await s.Changes("the update", 32 * 60); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [14] = async s =>
                {
                    s.Title("an update waits for the schedule"); await UntilWaiting(s);
                    await s.Changes("the schedule", 420); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [15] = async s =>
                {
                    s.Title("an update waits, restart by hand"); await UntilWaiting(s); await s.Restart(); s.Console(); s.Look();
                    await s.Changes("the schedule", 420); await s.Is("Started"); s.Look(); await s.Stop();
                },
                [16] = async s =>
                {
                    s.Title("an update waits, crash"); await UntilWaiting(s); s.Put("crash"); await s.Changes("the end"); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [17] = async s =>
                {
                    s.Title("auto update with a warning"); s.Put("players"); await s.Start(); s.Put("newest", "2"); s.Mark();
                    await s.Changes("the update", 34 * 60); await s.Is("Started"); s.Console(); s.Look(); await s.Stop();
                },
                [18] = async s =>
                {
                    s.Title("does not start by hand"); s.Put("no-start"); s.Click("Start"); await s.Changes("the start"); await s.Is("Stopped"); s.Look();
                },
                [19] = async s =>
                {
                    s.Title("does not come back, with restart after a crash"); await s.Start(); s.Put("no-start"); s.Click("Restart"); await s.Is("Crashed", 120); s.Look();
                    s.Title("comes back on the second try"); s.Remove("no-start"); await s.Start(); s.Put("no-start"); s.Click("Restart");
                    await s.Until("the pause", () => s.Data.NextTry != null); s.Remove("no-start"); await s.Is("Started"); s.Look();
                    s.Title("killed between two tries"); s.Put("no-start"); s.Click("Restart"); await s.Until("the pause", () => s.Data.NextTry != null); s.Click("Kill"); await s.Is("Stopped"); s.Look();
                },
                [20] = async s => { s.Title("does not come back, no restart after a crash"); await s.Start(); s.Put("no-start"); s.Click("Restart"); await s.Is("Crashed"); s.Look(); },
                [22] = async s =>
                {
                    s.Title("does not stop"); s.Put("deaf"); await s.Start(); await s.Stop(); s.Look(); await s.Start(); await s.Restart(); s.Look();
                    s.Title("killed while it stops"); s.Click("Stop"); await Task.Delay(2500); s.Click("Kill"); await s.Is("Stopped"); s.Look();
                    s.Title("killed while it restarts"); await s.Start(); s.Click("Restart"); await Task.Delay(2500); s.Click("Kill"); await s.Is("Started"); s.Look(); s.Remove("deaf"); await s.Stop();
                },
                [24] = async s =>
                {
                    s.Title("from Discord"); await s.Discord("Start"); await s.Discord("Start"); await s.Discord("SendCommand", "hello"); s.Mark(); await s.Discord("Restart"); s.Console(); s.Look();
                    await s.Discord("Update"); await s.Discord("Backup"); await s.Discord("Stop"); await s.Discord("Stop"); await s.Discord("Restart"); await s.Discord("Update"); await s.Discord("Backup"); s.Look();
                },
                [25] = async s =>
                {
                    s.Title("while it is busy"); s.Put("slow-update"); Task update = s.Discord("Update"); await s.Until("the update", () => s.Status == "Updating");
                    await s.Discord("Start"); await s.Discord("Backup"); await s.Discord("Stop"); await update;
                },
                [26] = async s => { s.Title("the update on start fails"); s.Put("no-update"); await s.Start(); s.Look(); await s.Restart(); s.Look(); await s.Stop(); },
                [27] = async s =>
                {
                    s.Title("backup and restore"); s.Put("world", "first"); await s.Confirm(() => s.Click("Backup")); await s.Changes("the backup"); await s.Is("Stopped"); s.Put("world", "second");
                    s.Menu("Actions", "Restore backup"); await Task.Delay(500);
                    await s.Confirm(() => s.Click("RestoreBackup")); await s.Changes("the restore"); await s.Is("Stopped"); s.Note($"The world is the {s.Get("world")} one"); await s.Start(); await s.Stop();
                },
                [28] = async s =>
                {
                    s.Title("deleted"); await s.Start(); await s.Stop(); await s.Confirm(() => s.Menu("Servers", "Delete server")); await s.Until("the end", () => s.Status == "not in the list"); await s.Quiet();
                    s.Note($"The folder is {(Directory.Exists(ServerPath.GetServers("28")) ? "still there" : "gone")}");
                },
                // For the time after WindowsGSM is opened again
                [30] = async s => { s.Title("runs on"); await s.Start(); s.Look(); },
                [31] = async s => { s.Title("runs on, then crashes"); await s.Start(); s.Look(); },
                [32] = async s => { s.Title("ends meanwhile"); await s.Start(); s.Look(); },
                [33] = async s => { s.Title("ends meanwhile, with restart after a crash"); await s.Start(); s.Look(); },
                [34] = async s => { s.Title("stopped by hand, with auto start"); await s.Until("the auto start", () => s.Status == "Started", 200); await s.Quiet(); await s.Stop(); s.Look(); },
                [35] = async s => { s.Title("auto start, everything on"); await s.Until("the auto start", () => s.Status == "Started", 200); await s.Quiet(); s.Look(); },
                [36] = async s => { s.Title("gave up, with auto start"); await s.Until("the auto start", () => s.Status == "Started", 200); await s.Quiet(); s.Put("crash-soon"); await s.Is("Crashed", 240); s.Remove("crash-soon"); s.Look(); },
                [37] = async s => { s.Title("crashed, no restart, no auto start"); await s.Start(); s.Put("crash"); await s.Is("Crashed"); s.Look(); }
            };
        }

        private static Dictionary<int, Func<Server, Task>> Reopened()
        {
            return new Dictionary<int, Func<Server, Task>>
            {
                [30] = async s => { s.Title("opened again"); s.Look(); await s.Discord("SendCommand", "hello"); await s.Restart(); s.Look(); },
                [31] = async s => { s.Title("opened again"); await s.Quiet(); s.Look(); s.Put("crash"); await s.Changes("the end"); await s.Is("Started"); s.Look(); await s.Stop(); },
                [32] = async s => { s.Title("opened again"); await s.Quiet(); s.Look(); },
                [33] = async s => { s.Title("opened again"); await s.Quiet(4000); s.Look(); if (s.Status == "Started") { await s.Stop(); } },
                [34] = async s => { s.Title("opened again"); await s.Quiet(12000); s.Look(); if (s.Status == "Started") { await s.Stop(); } },
                [35] = async s => { s.Title("opened again"); await s.Quiet(); s.Look(); },
                [36] = async s => { s.Title("opened again"); await s.Quiet(12000); s.Look(); if (s.Status == "Started") { await s.Stop(); } },
                [37] = async s => { s.Title("opened again"); await s.Quiet(); s.Look(); }
            };
        }
    }
}

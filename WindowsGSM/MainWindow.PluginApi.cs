using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using WindowsGSM.Core;
using WindowsGSM.Functions;

namespace WindowsGSM
{
    // What plugins reach for in here. The names stay as they are, and so do the fields: some plugins look them up by name.
    public partial class MainWindow
    {
        public class ServerMetadata
        {
            public ServerStatus ServerStatus = ServerStatus.Stopped;
            public Operation Operation; // What is being done with the server right now, null if nothing is
            public RunState Run = new RunState(); // What the next start of WindowsGSM has to know
            public Process Process;
            public Process StoppingProcess; // Set while the server saves and closes
            public bool Crashed; // Shown in the list until the server is started again
            public bool NotResponding; // Runs, but has stopped answering queries
            public DateTime? StartedAt; // UTC, null when unknown
            public readonly CrashGuard CrashGuard = new CrashGuard();
            public readonly UpdateRetry UpdateRetry = new UpdateRetry();
            public CancellationTokenSource NextTry; // The pause before a server that didn't come up is started again. Kill ends it.
            public bool PickedUp; // Was already running when WindowsGSM started, so its console is out of reach
            public bool Ending; // Was already on its way down when WindowsGSM started, so its end is no crash
            public bool ExitCodeUnknown; // Picked up without a handle: Windows forgets how such a process ended
            public IntPtr MainWindow;
            public ServerConsole ServerConsole;

            // Basic Game Server Settings
            public bool AutoRestart;
            public bool RestartOnHang;
            public bool WarnPlayers;
            public int[] WarnMinutes = PlayerWarning.DefaultMinutes;
            public string WarnCommand;
            public bool AutoStart;
            public bool AutoUpdate;
            public bool UpdateOnStart;
            public bool CountingDown; // Players are being warned before an update restarts the server
            public bool UpdateWaiting; // An update that the next planned restart installs
            public bool BackupOnStart;
            public bool AutoFirewall = true;
            public readonly SemaphoreSlim FirewallLock = new SemaphoreSlim(1, 1);

            // Discord Alert Settings
            public bool DiscordAlert;
            public string DiscordMessage;
            public string DiscordWebhook;
            public bool AutoRestartAlert;
            public bool AutoStartAlert;
            public bool AutoUpdateAlert;
            public bool RestartCrontabAlert;
            public bool CrashAlert;
            public bool AutoIpUpdateAlert;
            public bool SkipUserSetup;
            public bool SendJoinCodeAlert;

            // Restart Crontab Settings
            public bool RestartCrontab;
            public string CrontabFormat;

            // Game Server Start Priority and Affinity
            public string CPUPriority;
            public string CPUAffinity;

            public bool EmbedConsole;
            public bool ShowConsole;
            public bool AutoScroll;
            public bool ConsoleDebug;

            // runtime only, to notice a changed public IP
            public string CurrentPublicIp;

            // For the pause between two alerts of the same kind
            public long LastAutoRestartAlert;
            public long LastCrashAlert;
            public ServerStatus LatestAlert = ServerStatus.Stopped;
        }

        public enum ServerStatus
        {
            Started = 0,
            Starting = 1,
            Stopped = 2,
            Stopping = 3,
            Restarted = 4,
            Restarting = 5,
            Updated = 6,
            Updating = 7,
            Backuped = 8,
            Backuping = 9,
            Restored = 10,
            Restoring = 11,
            Deleting = 12,
            Crashed = 13
        }

        public static readonly string WGSM_VERSION = "v" + string.Concat(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString());
        public static readonly int MAX_SERVER = 256;
        public static readonly string WGSM_PATH = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);

        public static readonly Dictionary<int, ServerMetadata> _serverMetadata = new Dictionary<int, ServerMetadata>();
        public ServerMetadata GetServerMetadata(object serverId) => _serverMetadata.TryGetValue(int.Parse(serverId.ToString()), out var s) ? s : null;

        public List<PluginMetadata> PluginsList => Core.Plugins;
        public ServerTable GetServerTableById(string serverId) => Core.Find(serverId);
        public static string GetPublicIP() => ServerCore.GetPublicIP();
        public void Log(string serverId, string logText, bool debug = false) => Core.Log(serverId, logText);
    }
}

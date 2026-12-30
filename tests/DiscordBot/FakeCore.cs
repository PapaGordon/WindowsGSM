// Stand-ins for the core and Windows, so that the bot runs without the program
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace System.Windows
{
    public class Application
    {
        public static Application Current { get; } = new Application();
        public static (Stream Stream, string Type) GetResourceStream(Uri uri) => (new MemoryStream(new byte[] { 1, 2, 3 }), "image/png");
    }
}

namespace WindowsGSM.GameServer.Query
{
    public struct PlayerData
    {
        public int Id;
        public string Name;
        public long Score;
        public TimeSpan? TimeConnected;
    }
}

namespace WindowsGSM.Functions
{
    static class ServerPath
    {
        public enum FolderName { Configs }
        public static readonly string Root = Directory.CreateTempSubdirectory("wgsm-bot-").FullName;
        public static string Get(FolderName folder, params string[] parts) => Path.Combine(new[] { Root, "configs" }.Concat(parts).ToArray());
    }

    class SystemMetrics
    {
        public double RAMTotalSize => 1;
        public long DiskTotalSize => 1;
        public void GetCPUStaticInfo() { }
        public void GetRAMStaticInfo() { }
        public void GetDiskStaticInfo() { }
        public double GetCPUUsage() => 10;
        public double GetRAMUsage() => 20;
        public double GetDiskUsage() => 30;
        public static string GetMemoryRatioString(double percent, double total) => "1/2 GB";
        public static string GetDiskRatioString(double percent, double total) => "1/2 GB";
    }
}

namespace WindowsGSM
{
    public class MainWindow
    {
        public enum ServerStatus { Started, Starting, Stopped, Stopping, Restarted, Restarting, Updated, Updating, Backuped, Backuping, Restored, Restoring, Deleting, Crashed }
        public class ServerMetadata { public ServerStatus ServerStatus; }
        public const string WGSM_VERSION = "v1";
        public static string WGSM_PATH => Functions.ServerPath.Root; // the bot's folder gets its limited rights here too
        public const int MAX_SERVER = 100;
    }
}

namespace WindowsGSM.Core
{
    public class ServerCore
    {
        public static readonly ServerCore Current = new ServerCore();

        public List<ServerTable> Servers { get; } = new List<ServerTable>();
        public readonly List<string> Actions = new List<string>();
        public readonly List<string> Log = new List<string>();
        public (bool, string) CommandResult = (true, "");
        public TaskCompletionSource BackupGate;
        public Operation Busy;
        public Answer Result; // Null: everything works

        public void Add(string id, string name, string status) =>
            Servers.Add(new ServerTable { ID = id, Name = name, Status = status, PlayerList = new List<GameServer.Query.PlayerData>() });

        public void Run(Action work) => work();
        public T Run<T>(Func<T> work) => work();
        public static string WhyNot(string id, Job job) => Operation.WhyNot(job, Metadata(id).ServerStatus, Current.Busy);
        public static string GetPublicIP() => "192.0.2.1";
        public void LogBot(string text) { lock (Log) { Log.Add(text); } }
        public ServerTable Find(string id) => Servers.FirstOrDefault(s => s.ID == id);
        public static MainWindow.ServerMetadata Metadata(ServerTable server) => Metadata(server.ID);
        public static MainWindow.ServerMetadata Metadata(string id) =>
            new MainWindow.ServerMetadata { ServerStatus = Current.Busy != null ? MainWindow.ServerStatus.Backuping : Current.Find(id).Status == "Started" ? MainWindow.ServerStatus.Started : MainWindow.ServerStatus.Stopped };
        public int RunningCount => Servers.Count(s => s.Status == "Started");
        public int PlayerCount => 0;

        private Answer Do(string action, string id, string status)
        {
            lock (Actions) { Actions.Add(action + " " + id); }
            if (status != null) { Find(id).Status = status; }
            return Result ?? Answer.Yes;
        }

        public Task<Answer> StartServerById(string id, Sender by) => Task.FromResult(Do("start", id, "Started"));
        public Task<Answer> StopServerById(string id, Sender by) => Task.FromResult(Do("stop", id, "Stopped"));
        public Task<Answer> RestartServerById(string id, Sender by) => Task.FromResult(Do("restart", id, null));
        public Task<Answer> UpdateServerById(string id, Sender by) => Task.FromResult(Do("update", id, null));
        public async Task<Answer> BackupServerById(string id, Sender by)
        {
            if (BackupGate != null) { await BackupGate.Task; }
            return Do("backup", id, null);
        }

        public Task<(bool Sent, string Answer)> SendCommandById(string id, string command, Sender by, int wait = 0)
        {
            if (id == "9") { throw new InvalidOperationException("broken on purpose"); }
            Do("send '" + command + "' wait " + wait, id, null);
            return Task.FromResult(CommandResult);
        }
    }
}

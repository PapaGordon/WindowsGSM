// Stand-ins for the window and Windows, so that the bot runs without the program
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
        public object MainWindow { get; set; }
        public Dispatcher Dispatcher { get; } = new Dispatcher();
        public static (Stream Stream, string Type) GetResourceStream(Uri uri) => (new MemoryStream(new byte[] { 1, 2, 3 }), "image/png");
    }

    public class Dispatcher
    {
        public void Invoke(Action action) => action();
        public T Invoke<T>(Func<T> action) => action();
        public Task InvokeAsync(Action action) { action(); return Task.CompletedTask; }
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
        public const string WGSM_VERSION = "v1";
        public static string WGSM_PATH => Functions.ServerPath.Root; // the bot's folder gets its limited rights here too
        public const int MAX_SERVER = 100;
        public class Grid { public List<ServerTable> Items { get; } = new List<ServerTable>(); }

        public readonly Grid ServerGrid = new Grid();
        public readonly List<string> Actions = new List<string>();
        public readonly List<string> Log = new List<string>();
        public (bool, string) CommandResult = (true, "");
        public TaskCompletionSource BackupGate;

        public void Add(string id, string name, string status) =>
            ServerGrid.Items.Add(new ServerTable { ID = id, Name = name, Status = status, PlayerList = new List<GameServer.Query.PlayerData>() });

        public static string GetPublicIP() => "192.0.2.1";
        public void DiscordBotLog(string text) { lock (Log) { Log.Add(text); } }
        public List<(string, string, string)> GetServerList() => ServerGrid.Items.Select(s => (s.ID, s.Status, s.Name)).ToList();
        public List<(string, string, string)> GetServerList(List<string> ids) => GetServerList().Where(s => DiscordBot.Permissions.CanControl(ids, s.Item1)).ToList();
        public bool IsServerExist(string id) => GetServerTableById(id) != null;
        public string GetServerName(string id) => GetServerTableById(id)?.Name ?? "";
        public ServerTable GetServerTableById(string id) => ServerGrid.Items.FirstOrDefault(s => s.ID == id);
        public ServerStatus GetServerStatus(string id) => GetServerTableById(id).Status == "Started" ? ServerStatus.Started : ServerStatus.Stopped;
        public int GetServerCount() => ServerGrid.Items.Count;
        public int GetStartedServerCount() => ServerGrid.Items.Count(s => s.Status == "Started");
        public int GetActivePlayers() => 0;

        private bool Do(string action, string id, string status)
        {
            lock (Actions) { Actions.Add(action + " " + id); }
            if (status != null) { GetServerTableById(id).Status = status; }
            return true;
        }

        public Task<bool> StartServerById(string id, string adminId, string adminName) => Task.FromResult(Do("start", id, "Started"));
        public Task<bool> StopServerById(string id, string adminId, string adminName) => Task.FromResult(Do("stop", id, "Stopped"));
        public Task<bool> RestartServerById(string id, string adminId, string adminName) => Task.FromResult(Do("restart", id, null));
        public Task<bool> UpdateServerById(string id, string adminId, string adminName) => Task.FromResult(Do("update", id, null));
        public async Task<bool> BackupServerById(string id, string adminId, string adminName)
        {
            if (BackupGate != null) { await BackupGate.Task; }
            return Do("backup", id, null);
        }

        public Task<(bool Sent, string Answer)> SendCommandById(string id, string command, string adminId, string adminName, int wait = 0)
        {
            if (id == "9") { throw new InvalidOperationException("broken on purpose"); }
            Do("send '" + command + "' wait " + wait, id, null);
            return Task.FromResult(CommandResult);
        }
    }
}

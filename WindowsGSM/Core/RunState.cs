using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using WindowsGSM.Functions;

namespace WindowsGSM.Core
{
    // servers\<ID>\cache\run.json: what the server should be doing and what it was doing. The next start of WindowsGSM goes by it.
    // The files pid, processName and state next to it are still written, up to 1.26 WindowsGSM only knows those.
    public sealed class RunState
    {
        private const int CurrentVersion = 1;
        public const string Updating = "update"; // For Operation
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public int Version = CurrentVersion;

        // Should it run? True from every start on, false once somebody stops it or WindowsGSM leaves it off after a crash.
        public bool Wanted;
        public string By, Reason;
        public DateTime? At;

        public string State;
        public DateTime? StateAt;

        public int? Pid;
        public string Process; // Stays when it ends
        public DateTime? Started; // By Windows, UTC. Together with the PID nobody else has that.

        public string Session; // When somebody signed in to Windows, see WindowsSession
        public bool Closed; // WindowsGSM was closed with its X, or stopped the server for that. Not if it ended or was swapped while servers ran.
        public string Operation; // What is being done with the server right now
        public bool ComesBack; // Only down for a restart, or because WindowsGSM is closing. Until the new process is there.
        public bool UpdateAgain; // WindowsGSM ended in the middle of an update, so the files may be a mix

        // Whoever closes WindowsGSM wants the servers off. Then only Auto start brings one back, also out of the middle of a restart.
        public bool StartsAgain(bool autoStart) => Wanted && ComesBack && (autoStart || !Closed);

        private static string FileOf(string serverId) => Path.Combine(ServerPath.GetServersCache(serverId), "run.json");

        // Null if there is none that can be read
        public static RunState Read(string serverId)
        {
            try
            {
                var state = JsonSerializer.Deserialize<RunState>(File.ReadAllText(FileOf(serverId)), Json);
                return state?.Version == CurrentVersion ? state : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { return null; }
        }

        // The other files are always written right before this one. Newer ones mean that a version up to 1.26 was here since then.
        // An older one with another PID couldn't be written, then this one is right.
        public static bool IsOutdated(string serverId, RunState run)
        {
            DateTime Written(string name) => File.GetLastWriteTimeUtc(Path.Combine(ServerPath.GetServersCache(serverId), name));
            DateTime written = File.GetLastWriteTimeUtc(FileOf(serverId));
            if (ServerCache.GetPID(serverId) != (run.Pid ?? -1) && Written("pid") > written) { return true; }
            return new[] { "state", "pid" }.Any(name => Written(name) > written.AddSeconds(5));
        }

        // Returns what went wrong, null if it was written
        public string Save(string serverId)
        {
            if (!Directory.Exists(ServerPath.GetServers(serverId))) { return null; } // Just deleted

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(ServerPath.GetServersCache(serverId));
                    SafeFile.Write(FileOf(serverId), JsonSerializer.Serialize(this, Json));
                    return null;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // A virus scanner can have it open for a moment
                    if (attempt == 3) { return e.Message; }
                    Thread.Sleep(20);
                }
            }
        }
    }
}

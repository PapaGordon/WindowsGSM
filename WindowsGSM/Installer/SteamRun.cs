using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace WindowsGSM.Installer
{
    // Watches one run of SteamCMD: ends it when it hangs, and reads in its output whether the update went in.
    // Without this a server stayed off for as long as SteamCMD waited for something, a Steam Guard code for example.
    public sealed class SteamRun
    {
        public const string HangingText = "SteamCMD did nothing for {0} minutes, so WindowsGSM ended it.";

        // Counts bytes instead of time, so a big download over a slow line is left alone.
        // Counts looks instead of the clock, so a PC that slept is no hang.
        public sealed class Progress
        {
            internal static int SecondsPerLook = 15;
            internal static int LooksWithout = 40; // 10 minutes
            public const ulong LeastBytes = 256 * 1024; // What SteamCMD sends just to stay logged in doesn't count

            private ulong _bytes;
            private int _looks;

            // bytes: everything read and written so far
            public bool Hangs(ulong bytes)
            {
                if (bytes >= _bytes + LeastBytes || bytes < _bytes)
                {
                    _bytes = bytes;
                    _looks = 0;
                    return false;
                }

                return ++_looks >= LooksWithout;
            }
        }

        // What SteamCMD writes, line by line
        public sealed class Result
        {
            private bool _confirmed;
            private bool _noDetails;
            private string _reason;

            public void Read(string line)
            {
                if (string.IsNullOrWhiteSpace(line)) { return; }

                if (Regex.IsMatch(line, @"Success!\s+App '\d+'", RegexOptions.IgnoreCase))
                {
                    _confirmed = true;
                    return;
                }

                // Right after updating itself SteamCMD knows nothing about the game yet
                if (line.Contains("(Missing configuration)") || line.Contains("Update complete, launching")) { _noDetails = true; }

                // The line of a login holds the account name, only the reason behind it is used
                var login = Regex.Match(line, @"(Logging in|Connecting anonymously|Waiting for user info).*(FAILED|ERROR)\s*\(([^)]*)\)", RegexOptions.IgnoreCase);
                if (login.Success) { _reason = $"SteamCMD could not log in ({login.Groups[3].Value})."; }
                else if (line.IndexOf("Error!", StringComparison.OrdinalIgnoreCase) is int start && start >= 0) { _reason = "SteamCMD: " + line.Substring(start).Trim(); }
            }

            // Asking again helps
            public bool AskAgain => !_confirmed && _noDetails;

            public string GetError(int? exitCode)
            {
                return _confirmed ? null : _reason ?? $"SteamCMD ended without installing the update{(exitCode.HasValue ? $" (exit code {exitCode})" : string.Empty)}.";
            }
        }

        private static readonly ConcurrentDictionary<string, SteamRun> Last = new ConcurrentDictionary<string, SteamRun>();

        private readonly Process _process;
        private readonly Result _result; // null when the output isn't read
        private volatile bool _hung;
        private static long _lastHang = long.MinValue;

        // Did any SteamCMD hang since then? Asking for the version runs one of its own.
        public static bool HungSince(long tickCount) => System.Threading.Interlocked.Read(ref _lastHang) >= tickCount;

        public static string Hanging => string.Format(HangingText, Progress.LooksWithout * Progress.SecondsPerLook / 60);

        private SteamRun(Process process, Result result)
        {
            _process = process;
            _result = result;
        }

        public static void Forget(string serverId) => Last.TryRemove(serverId, out _);

        // Null when the last update of this server went in, or didn't run through here
        public static string GetError(string serverId)
        {
            if (!Last.TryGetValue(serverId, out SteamRun run)) { return null; }
            if (run._hung) { return Hanging; }

            return run._result?.GetError(run.GetExitCode());
        }

        public static bool AskAgain(string serverId)
        {
            return Last.TryGetValue(serverId, out SteamRun run) && !run._hung && run._result != null && run._result.AskAgain;
        }

        private int? GetExitCode()
        {
            try { return _process.HasExited ? _process.ExitCode : (int?)null; }
            catch (InvalidOperationException) { return null; }
        }

        // Right after the start. serverId: null when nobody asks for the error later
        public static void Watch(Process process, string serverId = null, Result result = null)
        {
            var run = new SteamRun(process, result);
            if (serverId != null) { Last[serverId] = run; }

            // A job counts the bytes of all its processes. SteamCMD can start itself anew when it updates itself.
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            bool assigned = false;
            try { assigned = job != IntPtr.Zero && AssignProcessToJobObject(job, process.Handle); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { } // Already ended

            if (assigned) { _ = run.LookAfter(job); }
            else if (job != IntPtr.Zero) { CloseHandle(job); }
        }

        private async Task LookAfter(IntPtr job)
        {
            try
            {
                var progress = new Progress();
                while (true)
                {
                    await Task.Delay(Progress.SecondsPerLook * 1000).ConfigureAwait(false);
                    if (!TryGetBytes(job, out ulong bytes, out uint running) || running == 0) { return; }
                    if (!progress.Hangs(bytes)) { continue; }

                    _hung = true;
                    System.Threading.Interlocked.Exchange(ref _lastHang, Environment.TickCount64);
                    TerminateJobObject(job, 1);
                    return;
                }
            }
            finally
            {
                CloseHandle(job);
            }
        }

        internal static bool TryGetBytes(IntPtr job, out ulong bytes, out uint running)
        {
            bool ok = QueryInformationJobObject(job, BasicAndIoAccounting, out Accounting info, Marshal.SizeOf<Accounting>(), IntPtr.Zero);
            bytes = info.ReadBytes + info.WriteBytes + info.OtherBytes;
            running = info.ActiveProcesses;
            return ok;
        }

        private const int BasicAndIoAccounting = 8;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Accounting
        {
            public long TotalUserTime, TotalKernelTime, ThisPeriodUserTime, ThisPeriodKernelTime;
            public uint PageFaults, TotalProcesses, ActiveProcesses, TerminatedProcesses;
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(IntPtr job, int kind, out Accounting info, int size, IntPtr returned);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}

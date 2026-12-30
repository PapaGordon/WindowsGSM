// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// DayZ returns exit code -1 after a clean shutdown as well, so the code doesn't tell a shutdown from a crash.
    /// Its log does: after a shutdown the last line of the RPT file is "--- Termination successfully completed ---",
    /// after a crash the file ends with the crash report or in the middle of a line.
    /// </summary>
    public static class DayZShutdown
    {
        public const string Marker = "Termination successfully completed";

        // A log that was last written this long before the start still counts as written by this run: clocks and file times are not exact
        private static readonly TimeSpan Slack = TimeSpan.FromSeconds(5);

        // Without a known start time only a log that was written just now is taken
        private static readonly TimeSpan JustNow = TimeSpan.FromMinutes(2);

        private const int TailBytes = 4096;

        private static readonly Regex ProfilesOption = new Regex(
            @"(?:^|\s)(?:""-profiles=(?<a>[^""]*)""|-profiles=""(?<b>[^""]*)""|-profiles=(?<c>\S+))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>The built-in DayZ server and plugins for it</summary>
        public static bool AppliesTo(string game)
        {
            return game != null && game.IndexOf("DayZ", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The folder that -profiles names in the start parameters, "profile" in the server folder when there is none</summary>
        public static string ProfilesFolder(string serverFiles, string parameters)
        {
            string value = null;
            Match match = ProfilesOption.Match(parameters ?? string.Empty);
            if (match.Success)
            {
                value = match.Groups["a"].Success ? match.Groups["a"].Value : match.Groups["b"].Success ? match.Groups["b"].Value : match.Groups["c"].Value;
            }

            if (string.IsNullOrWhiteSpace(value)) { value = "profile"; }
            value = Environment.ExpandEnvironmentVariables(value); // Like the start of the server does
            try { return Path.IsPathRooted(value) ? value : Path.Combine(serverFiles, value); }
            catch (ArgumentException) { return Path.Combine(serverFiles, "profile"); }
        }

        /// <summary>The RPT file that was written last, null when none was written since the server started</summary>
        public static string NewestLog(string profiles, DateTime? startedAtUtc, DateTime nowUtc)
        {
            string newest = null;
            DateTime written = DateTime.MinValue;
            foreach (string file in LogFiles(profiles))
            {
                try
                {
                    DateTime time = File.GetLastWriteTimeUtc(file);
                    if (time > written) { newest = file; written = time; }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            if (newest == null) { return null; }
            DateTime earliest = startedAtUtc.HasValue ? startedAtUtc.Value - Slack : nowUtc - JustNow;
            return written >= earliest ? newest : null;
        }

        // DayZ writes into the profile folder itself, some setups into a folder below it
        private static List<string> LogFiles(string profiles)
        {
            var files = new List<string>();
            try
            {
                AddLogs(files, profiles);
                foreach (string child in Directory.GetDirectories(profiles))
                {
                    try
                    {
                        if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0) { AddLogs(files, child); }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            return files;
        }

        private static void AddLogs(List<string> files, string folder)
        {
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("DayZ", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".rpt", StringComparison.OrdinalIgnoreCase)) { files.Add(file); }
            }
        }

        /// <summary>True when the last line of the file says that the server finished its shutdown</summary>
        public static bool EndsWithMarker(string file)
        {
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long start = Math.Max(0, stream.Length - TailBytes);
                    stream.Seek(start, SeekOrigin.Begin);
                    var bytes = new byte[stream.Length - start];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int count = stream.Read(bytes, read, bytes.Length - read);
                        if (count <= 0) { break; }
                        read += count;
                    }

                    string[] lines = Encoding.UTF8.GetString(bytes, 0, read).Split('\n');
                    for (int i = lines.Length - 1; i >= 0; i--)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0) { continue; }
                        return line.IndexOf(Marker, StringComparison.Ordinal) >= 0;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return false;
        }

        /// <summary>
        /// True when the log of this run ends with a finished shutdown. Call it after the process has ended:
        /// by then everything the server wrote is in the file.
        /// </summary>
        public static bool EndedCleanly(string serverFiles, string parameters, DateTime? startedAtUtc)
        {
            string log = NewestLog(ProfilesFolder(serverFiles, parameters), startedAtUtc, DateTime.UtcNow);
            return log != null && EndsWithMarker(log);
        }
    }
}

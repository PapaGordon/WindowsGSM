// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// DayZ can return exit code -1 after a clean shutdown as well, so the code doesn't tell a shutdown from a crash.
    /// Its log does: after a shutdown the last line of the RPT file is "--- Termination successfully completed ---",
    /// after a crash the file ends with the crash report or in the middle of a line.
    /// </summary>
    public static class DayZShutdown
    {
        public const string Marker = "Termination successfully completed";

        // DayZ opens its log right after its start. A log that appears later than this belongs to something else.
        public static readonly TimeSpan FirstLog = TimeSpan.FromMinutes(1);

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

        /// <summary>
        /// The log of the run that started at the given time: the one RPT file that was created in the first minute after the start.
        /// A file that was there before belongs to an earlier run. Null when there is none, or more than one: two servers that
        /// share a profile folder can't be told apart, and then nothing is taken for granted.
        /// </summary>
        public static string RunLog(string profiles, DateTime startedAtUtc)
        {
            var created = new List<KeyValuePair<string, DateTime>>();
            try
            {
                foreach (string file in Directory.GetFiles(profiles))
                {
                    string name = Path.GetFileName(file);
                    if (!name.StartsWith("DayZ", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".rpt", StringComparison.OrdinalIgnoreCase)) { continue; }
                    try { created.Add(new KeyValuePair<string, DateTime>(file, File.GetCreationTimeUtc(file))); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            return PickRunLog(created, startedAtUtc);
        }

        /// <summary>The choice of <see cref="RunLog"/>, from the names and creation times of the RPT files in the profile folder</summary>
        public static string PickRunLog(IEnumerable<KeyValuePair<string, DateTime>> created, DateTime startedAtUtc)
        {
            string found = null;
            foreach (var file in created)
            {
                if (file.Value < startedAtUtc || file.Value > startedAtUtc + FirstLog) { continue; }
                if (found != null) { return null; }
                found = file.Key;
            }
            return found;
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
        /// by then everything the server wrote is in the file. Without a known start there is no telling which log
        /// belongs to this run, and the answer is no.
        /// </summary>
        public static bool EndedCleanly(string serverFiles, string parameters, DateTime? startedAtUtc)
        {
            if (!startedAtUtc.HasValue) { return false; }
            string log = RunLog(ProfilesFolder(serverFiles, parameters), startedAtUtc.Value);
            return log != null && EndsWithMarker(log);
        }
    }
}

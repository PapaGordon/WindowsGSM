// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    // DayZ can return exit code -1 after a clean shutdown too, so the code doesn't tell shutdown from crash.
    // The log does: after a shutdown the RPT file ends with "--- Termination successfully completed ---",
    // after a crash with the crash report or in the middle of a line.
    public static class DayZShutdown
    {
        public const string Marker = "Termination successfully completed";

        // DayZ opens its log right after the start. A log that shows up later belongs to something else.
        public static readonly TimeSpan FirstLog = TimeSpan.FromMinutes(1);

        private const int TailBytes = 4096;

        private static readonly Regex ProfilesOption = new Regex(
            @"(?:^|\s)(?:""-profiles=(?<a>[^""]*)""|-profiles=""(?<b>[^""]*)""|-profiles=(?<c>\S+))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // the built-in DayZ server and plugins for it
        public static bool AppliesTo(string game)
        {
            return game != null && game.IndexOf("DayZ", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // the folder -profiles names in the start parameters, "profile" in the server folder if there is none
        public static string ProfilesFolder(string serverFiles, string parameters)
        {
            string value = null;
            Match match = ProfilesOption.Match(parameters ?? string.Empty);
            if (match.Success)
            {
                value = match.Groups["a"].Success ? match.Groups["a"].Value : match.Groups["b"].Success ? match.Groups["b"].Value : match.Groups["c"].Value;
            }

            if (string.IsNullOrWhiteSpace(value)) { value = "profile"; }
            value = Environment.ExpandEnvironmentVariables(value); // like the server start does
            try { return Path.IsPathRooted(value) ? value : Path.Combine(serverFiles, value); }
            catch (ArgumentException) { return Path.Combine(serverFiles, "profile"); }
        }

        // The log of the run that started at this time: the one RPT file created in the first minute after the start.
        // A file from before belongs to an earlier run. Null if there is none, or more than one:
        // two servers sharing a profile folder can't be told apart.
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

        // what RunLog picks, from names and creation times of the RPT files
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

        // last line says the server finished its shutdown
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

        // True when the log of this run ends with a finished shutdown. Call after the process has ended,
        // then everything is in the file. No known start = no telling which log is ours, so no.
        public static bool EndedCleanly(string serverFiles, string parameters, DateTime? startedAtUtc)
        {
            if (!startedAtUtc.HasValue) { return false; }
            string log = RunLog(ProfilesFolder(serverFiles, parameters), startedAtUtc.Value);
            return log != null && EndsWithMarker(log);
        }
    }
}

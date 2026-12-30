using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    // Updates WindowsGSM itself. Looks for a release, loads and checks the new EXE. The swap is in AppUpdateWatcher.
    // Nothing here installs anything on its own, that always takes a click.
    public static class AppUpdate
    {
        public const string ExeName = "WindowsGSM.exe";

        // The tests put their own server here, but only in a build made for that.
        public static string Source = "https://api.github.com/repos/PapaGordon/WindowsGSM-Evolved/releases/latest";

        public class Release
        {
            public Version Version;
            public string Page;
            public string ExeUrl;
            public long ExeSize;
            public string ExeHash;   // from GitHub itself, null on an old release
            public string SumsUrl;
        }

        // What is going on, kept in update.json next to the EXE. The next version has to be able to read it too.
        public class State
        {
            public string From;
            public string To;
            public string FromHash;
            public string ToHash;
            public DateTime Time;
            public string Phase;        // Handover, Done, Failed
            public string Signal;       // name of the event the new version sets once its window is there
            public string Reason;       // what went wrong
            public List<string> Running = new List<string>(); // servers that were running at the handover
        }

        public const string Handover = "Handover", Done = "Done", Failed = "Failed";

        public static string Exe(string folder) => Path.Combine(folder, ExeName);
        public static string NewExe(string folder) => Exe(folder) + ".new";
        public static string OldExe(string folder) => Exe(folder) + ".old";
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
        private static string StateFile(string folder) => Path.Combine(folder, "update.json");

        // null without a release that can be installed
        public static Release Parse(string json)
        {
            JsonNode release = JsonNode.Parse(json);
            string tag = (string)release["tag_name"] ?? string.Empty;
            if (!Version.TryParse(tag.TrimStart('v'), out Version version)) { return null; }

            JsonNode exe = Asset(release, ExeName), sums = Asset(release, $"WindowsGSM-v{version}-SHA256SUMS.txt");
            if (exe == null || sums == null) { return null; }

            string digest = (string)exe["digest"];
            return new Release
            {
                Version = version,
                Page = (string)release["html_url"],
                ExeUrl = (string)exe["browser_download_url"],
                ExeSize = (long)exe["size"],
                ExeHash = digest != null && digest.StartsWith("sha256:", StringComparison.Ordinal) ? digest.Substring(7) : null,
                SumsUrl = (string)sums["browser_download_url"]
            };
        }

        private static JsonNode Asset(JsonNode release, string name)
        {
            return (release["assets"] as JsonArray)?.FirstOrDefault(a => (string)a["name"] == name);
        }

        // The newest release if it's newer than this version, otherwise null. Throws without internet.
        public static async Task<Release> Look(Version mine)
        {
            Release release = Parse(await Download.GetText(Source));
            return release != null && release.Version > mine ? release : null;
        }

        // Loads the new EXE next to the running one. It only stays there if everything fits.
        public static async Task Load(Release release, string folder, IProgress<double> progress, CancellationToken cancel)
        {
            string wanted = HashIn(await Download.GetText(release.SumsUrl), ExeName);
            if (wanted == null) { throw new InvalidDataException("The release has no checksum for WindowsGSM.exe."); }
            if (release.ExeHash != null && !Same(wanted, release.ExeHash)) { throw new InvalidDataException("GitHub and the checksum file don't agree about WindowsGSM.exe."); }

            await Download.ToFile(release.ExeUrl, NewExe(folder), file =>
            {
                if (new FileInfo(file).Length != release.ExeSize) { return "The download has the wrong size."; }
                return Same(Hash(file), wanted) ? null : "The download has the wrong checksum.";
            }, size => progress?.Report(release.ExeSize > 0 ? Math.Min(1, (double)size / release.ExeSize) : 0), cancel);
        }

        // the hash of a file in a list like "e959...dc69  WindowsGSM.exe"
        public static string HashIn(string sums, string name)
        {
            foreach (string line in (sums ?? string.Empty).Split('\n'))
            {
                string[] parts = line.Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[0].Length == 64 && parts[1].TrimStart(' ', '*') == name) { return parts[0]; }
            }
            return null;
        }

        public static string Hash(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = SHA256.Create())
            {
                return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
            }
        }

        public static bool Same(string hash, string other) => string.Equals(hash, other, StringComparison.OrdinalIgnoreCase);

        public static State ReadState(string folder)
        {
            try { return JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile(folder)), Json); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { return null; }
        }

        public static bool HasState(string folder) => File.Exists(StateFile(folder));

        public static void SaveState(string folder, State state)
        {
            // never half a file, even if the power goes
            string part = StateFile(folder) + ".part";
            File.WriteAllText(part, JsonSerializer.Serialize(state, Json));
            File.Move(part, StateFile(folder), true);
        }

        public static void DeleteState(string folder)
        {
            try { File.Delete(StateFile(folder)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        // Puts the new EXE in place and keeps the old one. There's a complete WindowsGSM.exe at any moment.
        // Only once the old version is closed, Windows doesn't replace a running EXE.
        public static void Swap(string folder, string toHash)
        {
            if (!Same(Hash(NewExe(folder)), toHash)) { throw new InvalidDataException("WindowsGSM.exe.new has changed since the download."); }
            File.Move(NewExe(folder), Exe(folder), true);
        }

        // Set as long as a window runs from WindowsGSM.exe.old, so that a second start of WindowsGSM.exe notices it.
        // The watcher runs from there too, but doesn't set it.
        public static string OldRuns(string folder)
        {
            return @"Local\WindowsGSM.Old." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.TrimEnd('\\').ToLowerInvariant())));
        }

        // back to the old one
        public static void SwapBack(string folder)
        {
            string part = Exe(folder) + ".part";
            File.Copy(OldExe(folder), part, true);
            File.Move(part, Exe(folder), true);
        }
    }
}

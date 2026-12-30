using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    // logs\history\<day>.jsonl: who did what with which server, one line each.
    // Names from Discord and from the console are in there. So other users of the PC can't read it, and it doesn't stay forever.
    // The same goes for the logs of the Discord bot, they say the same.
    public static class History
    {
        public const int DefaultDays = 90, MinimumDays = 1, MaximumDays = 730;

        public sealed class Entry
        {
            public string Time { get; set; }
            public int Server { get; set; }
            public string Name { get; set; }
            public string What { get; set; }
            public string By { get; set; }
            public string ById { get; set; } // Both only from Discord
            public string ByName { get; set; }
            public string Why { get; set; }
            public string Detail { get; set; } // The command, the backup
            public string Result { get; set; }
            public double? Seconds { get; set; }
        }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string GetFolder(string logs) => Path.Combine(logs, "history");

        // Returns what went wrong with the rights. Throws if the line can't be written.
        public static List<string> Write(string logs, Entry entry, DateTimeOffset now)
        {
            entry.Time = now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
            string folder = GetFolder(logs);
            var notices = new List<string>();
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                notices = PrivateFiles.KeepPrivate(folder); // Before the first line is in it
            }

            File.AppendAllText(Path.Combine(folder, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".jsonl"), JsonSerializer.Serialize(entry, Json) + "\n");
            return notices;
        }

        public static List<string> WriteBotLog(string logs, string line, DateTime now)
        {
            string file = Path.Combine(logs, $"L{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}-DiscordBot.log");
            var notices = new List<string>();
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(logs);
                File.WriteAllText(file, string.Empty);
                notices = PrivateFiles.KeepPrivate(file);
            }

            File.AppendAllText(file, line);
            return notices;
        }

        // Every bot log there is
        public static string[] GetBotLogs(string logs)
        {
            return Directory.Exists(logs) ? Directory.GetFiles(logs, "L*-DiscordBot.log").Where(file => GetDay(Path.GetFileName(file)) != null).ToArray() : new string[0];
        }

        private static readonly Regex Name = new Regex(@"^(?:(\d{4}-\d\d-\d\d)\.jsonl|L(\d{8})-DiscordBot\.log)$", RegexOptions.CultureInvariant);

        // From the name, a copy or a virus scanner can change the date of a file. Null if it isn't one of ours.
        private static DateTime? GetDay(string fileName)
        {
            Match match = Name.Match(fileName);
            if (!match.Success) { return null; }
            string day = (match.Groups[1].Value + match.Groups[2].Value).Replace("-", string.Empty);
            return DateTime.TryParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) ? date : null;
        }

        // Today is the first of the days that stay. Returns how many files are gone.
        public static int Clean(string logs, int days, DateTime today)
        {
            int deleted = 0;
            string folder = GetFolder(logs);
            IEnumerable<string> files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.jsonl").Where(file => GetDay(Path.GetFileName(file)) != null) : new string[0];
            foreach (string file in files.Concat(GetBotLogs(logs)))
            {
                if (GetDay(Path.GetFileName(file)) > today.Date.AddDays(-days)) { continue; }
                try
                {
                    File.Delete(file);
                    deleted++;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // Open somewhere, the next day tries again
            }
            return deleted;
        }

        private sealed class Settings
        {
            public int Days { get; set; }
        }

        // For how many days. Null if the file is there but doesn't say, then nothing may be deleted.
        public static int? ReadDays(string file, out string problem)
        {
            problem = null;
            if (!File.Exists(file)) { return DefaultDays; }

            try
            {
                int days = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), Json)?.Days ?? 0;
                if (days >= MinimumDays && days <= MaximumDays) { return days; }
                problem = $"\"days\" has to be a number from {MinimumDays} to {MaximumDays}.";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { problem = e.Message; }
            return null;
        }

        public static void SaveDays(string file, int days)
        {
            SafeFile.Write(file, JsonSerializer.Serialize(new Settings { Days = days }, Json));
        }
    }
}

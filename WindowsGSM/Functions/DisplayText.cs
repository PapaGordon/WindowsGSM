using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NCrontab;

namespace WindowsGSM.Functions
{
    // technical values to the words shown in the main window
    public static class DisplayText
    {
        private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");
        private static readonly string[] Days = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

        public const string NextRunFormat = "ddd, MMM d, h:mm tt";

        public static string Uptime(TimeSpan time)
        {
            if (time.TotalMinutes < 1) { return $"{Math.Max(0, (int)time.TotalSeconds)} s"; }
            if (time.TotalHours < 1) { return $"{time.Minutes} min"; }
            if (time.TotalDays < 1) { return $"{time.Hours} h {time.Minutes} min"; }
            return $"{(int)time.TotalDays} d {time.Hours} h";
        }

        private static readonly Regex Secret = new Regex(@"pass|pwd|-pw\b|token|secret|login|logon|adduser|auth|bearer|api.?key", RegexOptions.IgnoreCase);

        // A command for the log. If it could hold a password, only its first word: "rcon_password abc" -> "rcon_password ***"
        public static string Command(string command)
        {
            command = (command ?? string.Empty).Trim();
            if (!Secret.IsMatch(command)) { return command; }

            string name = Regex.Match(command, @"^[^\s=:""']+").Value;
            return name == command ? command : (name + " ***").TrimStart();
        }

        // "DayZ Dedicated Server [DAYZ.cs]" -> "DayZ"
        public static string Game(string fullName)
        {
            string name = fullName ?? string.Empty;
            int plugin = name.LastIndexOf(" [", StringComparison.Ordinal);
            if (plugin > 0 && name.EndsWith("]")) { name = name.Substring(0, plugin); }

            const string suffix = " Dedicated Server";
            return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - suffix.Length) : name;
        }

        public static string NextRun(string crontab, DateTime now)
        {
            return CrontabSchedule.TryParse(crontab)?.GetNextOccurrence(now).ToString(NextRunFormat, Culture) ?? string.Empty;
        }

        // Describes the usual restart schedules. Anything else is "Custom schedule", no guessing.
        public static string Schedule(string crontab)
        {
            if (string.IsNullOrWhiteSpace(crontab)) { return "No schedule set"; }
            if (CrontabSchedule.TryParse(crontab) == null) { return "Not a valid schedule"; }

            string[] part = crontab.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (part.Length != 5 || part[2] != "*" || part[3] != "*") { return "Custom schedule"; }

            bool daily = part[4] == "*";
            if (daily && part[1] == "*")
            {
                if (part[0] == "0") { return "Every hour"; }
                if (Step(part[0], 60, out int minutes)) { return minutes == 60 ? "Every hour" : minutes == 1 ? "Every minute" : $"Every {minutes} minutes"; }
            }

            if (daily && part[0] == "0" && Step(part[1], 24, out int hours))
            {
                return hours == 24 ? "Every day at 12:00 AM" : hours == 1 ? "Every hour" : $"Every {hours} hours";
            }

            if (!int.TryParse(part[0], out int minute)) { return "Custom schedule"; }

            var times = new List<string>();
            foreach (string hour in part[1].Split(','))
            {
                if (!int.TryParse(hour, out int value)) { return "Custom schedule"; }
                times.Add(DateTime.Today.AddHours(value).AddMinutes(minute).ToString("h:mm tt", Culture));
            }

            if (times.Count > 3) { return "Custom schedule"; }
            string at = times.Count == 1 ? times[0] : string.Join(", ", times.Take(times.Count - 1)) + " and " + times.Last();

            if (daily) { return $"Every day at {at}"; }
            return int.TryParse(part[4], out int day) && day >= 0 && day < Days.Length ? $"Every {Days[day]} at {at}" : "Custom schedule";
        }

        // "*/8" repeats evenly only when it divides the whole hour or day
        private static bool Step(string part, int whole, out int step)
        {
            step = 0;
            return part.StartsWith("*/") && int.TryParse(part.Substring(2), out step) && step > 0 && whole % step == 0;
        }
    }
}

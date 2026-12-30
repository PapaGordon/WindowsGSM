// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WindowsGSM.Functions
{
    /// <summary>Warnings before a planned restart. A game class (or plugin) names its chat command in the field WarnCommand, e.g. "say {message}".</summary>
    public static class PlayerWarning
    {
        // minutes before the restart, unless the server has its own
        public static readonly int[] DefaultMinutes = { 15, 5, 1 };

        public const int LongestMinutes = 120;
        public const int MostWarnings = 6;
        public const string DefaultText = "Server restarts in {minutes} minutes";

        // The times from the server's settings, like "30, 10, 1": longest first, each once.
        // Null if it can't be read that way. Empty = default.
        public static int[] ParseMinutes(string setting)
        {
            if (string.IsNullOrWhiteSpace(setting)) { return DefaultMinutes; }

            var minutes = new List<int>();
            foreach (string part in setting.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1 || number > LongestMinutes) { return null; }
                if (!minutes.Contains(number)) { minutes.Add(number); }
            }

            return minutes.Count == 0 || minutes.Count > MostWarnings ? null : minutes.OrderByDescending(m => m).ToArray();
        }

        // a value somebody broke by hand in the settings file counts as default
        public static int[] GetMinutes(string setting)
        {
            return ParseMinutes(setting) ?? DefaultMinutes;
        }

        // "15, 5 and 1 min before a restart", the line under the switch
        public static string Describe(int[] minutes)
        {
            string list = minutes.Length == 1
                ? minutes[0].ToString(CultureInfo.InvariantCulture)
                : string.Join(", ", minutes.Take(minutes.Length - 1)) + " and " + minutes[minutes.Length - 1];
            return list + " min before a restart";
        }

        // The warning that became due since the last look, or null. Late ones are skipped:
        // a server that starts 8 minutes before its restart tells nobody it's in 15.
        public static int? Due(DateTime lastLook, DateTime now, DateTime restart, int[] minutes)
        {
            int? due = null;
            foreach (int before in minutes.OrderByDescending(m => m))
            {
                DateTime at = restart.AddMinutes(-before);
                if (lastLook < at && at <= now && now < restart) { due = before; }
            }

            return due;
        }

        // command from the server's settings, else the game's. Empty if there is none.
        public static string GetTemplate(string setting, object gameServer)
        {
            return string.IsNullOrWhiteSpace(setting) ? GetDefaultTemplate(gameServer) : setting.Trim();
        }

        public static string GetDefaultTemplate(object gameServer)
        {
            var field = gameServer?.GetType().GetField("WarnCommand");
            return field != null && field.FieldType == typeof(string) ? (string)field.GetValue(gameServer) ?? string.Empty : string.Empty;
        }

        // What the players read. An own text takes {minutes}, without one it's the English sentence.
        public static string GetMessage(string text, int minutes)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return minutes == 1 ? "Server restarts in 1 minute" : DefaultText.Replace("{minutes}", minutes.ToString(CultureInfo.InvariantCulture));
            }

            return Plain(text).Replace("{minutes}", minutes.ToString(CultureInfo.InvariantCulture));
        }

        // An own text as it can stand inside a command. A line break would reach the server console as a second command,
        // a semicolon ends the command in Source games, a quotation mark ends the text in Project Zomboid.
        public static string Plain(string text)
        {
            return new string(text.Select(c => char.IsControl(c) ? ' ' : c == ';' ? ',' : c == '"' ? '\'' : c).ToArray()).Trim();
        }

        // The line for the server console: {message} is what the players read, {minutes} just the number.
        public static string Format(string template, string text, int minutes)
        {
            return template.Replace("{message}", GetMessage(text, minutes)).Replace("{minutes}", minutes.ToString(CultureInfo.InvariantCulture));
        }
    }
}

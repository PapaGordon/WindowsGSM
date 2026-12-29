// Made by PapaGordon
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The port a server answers the question for its players on. Most games take the query port from Edit config.
    /// Some decide it themselves. Their game class or plugin says so in a method <c>string GetQueryPort()</c>.
    /// </summary>
    public static class QueryPorts
    {
        /// <summary>The port the game names, or the saved query port when it names none</summary>
        public static string InUse(object gameServer, string queryPort)
        {
            try
            {
                var method = gameServer == null ? null : gameServer.GetType().GetMethod("GetQueryPort", Type.EmptyTypes);
                string named = method == null ? null : method.Invoke(gameServer, null) as string;
                return IsPort(named) ? named.Trim() : queryPort;
            }
            catch (Exception)
            {
                return queryPort;
            }
        }

        /// <summary>
        /// Rust does not take a query port that is its game port. A port in the start line wins,
        /// then the saved one, and when that is the game port, the next port.
        /// </summary>
        public static string Rust(string port, string queryPort, string startLine)
        {
            Match match = Regex.Match(startLine ?? string.Empty, @"[+-]server\.queryport\s+""?(\d+)", RegexOptions.IgnoreCase);
            if (match.Success && IsPort(match.Groups[1].Value)) { return match.Groups[1].Value; }

            if (IsPort(queryPort) && queryPort.Trim() != (port ?? string.Empty).Trim()) { return queryPort.Trim(); }

            int number;
            if (int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0 && number < 65535)
            {
                return (number + 1).ToString(CultureInfo.InvariantCulture);
            }

            return queryPort;
        }

        /// <summary>The number behind a key like <c>steamAuthPort = '27015'</c> in a settings file, or null</summary>
        public static string FromSetting(string text, string key)
        {
            Match match = Regex.Match(text ?? string.Empty, @"^[ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*'?(\d+)'?", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            return match.Success && IsPort(match.Groups[1].Value) ? match.Groups[1].Value : null;
        }

        private static bool IsPort(string value)
        {
            int number;
            return int.TryParse((value ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0 && number <= 65535;
        }
    }
}

// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// What an imported server has already set in its own files: port, slots, name, map.
    /// Some games get these values written into their files at every start. Without this class
    /// the first start after an import would write the values of a new server over them.
    /// A game class or a plugin names them in a method
    /// <c>Dictionary&lt;string, string&gt; GetImportedSettings(string serverFiles)</c>.
    /// </summary>
    public static class ImportedSettings
    {
        public const string Name = "name";
        public const string Port = "port";
        public const string QueryPort = "queryport";
        public const string MaxPlayers = "maxplayers";
        public const string Map = "map";

        /// <summary>The settings of a server after the import and what the log says about them</summary>
        public class Result
        {
            public string Name, Port, QueryPort, MaxPlayers, Map;
            public List<string> Notes = new List<string>();
        }

        /// <summary>What the game finds in the imported files. Empty when it names nothing or fails.</summary>
        public static Dictionary<string, string> Get(object gameServer, string serverFiles)
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var method = gameServer == null ? null : gameServer.GetType().GetMethod("GetImportedSettings", new[] { typeof(string) });
                var named = method == null ? null : method.Invoke(gameServer, new object[] { serverFiles }) as IEnumerable<KeyValuePair<string, string>>;
                if (named != null)
                {
                    foreach (var pair in named)
                    {
                        if (!string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value)) { found[pair.Key.Trim()] = pair.Value.Trim(); }
                    }
                }
            }
            catch (Exception)
            {
                // A file that cannot be read must not stop the import. The server then gets the values of a new one.
            }

            return found;
        }

        /// <summary>
        /// Puts the values from the imported files in the place of the values a new server would get.
        /// A port another server here already uses is not taken over.
        /// </summary>
        /// <param name="nameTyped">The user typed a name of their own instead of leaving the suggestion</param>
        public static Result Combine(IDictionary<string, string> found, Result fresh, bool nameTyped, ICollection<int> usedPorts)
        {
            var result = new Result { Name = fresh.Name, Port = fresh.Port, QueryPort = fresh.QueryPort, MaxPlayers = fresh.MaxPlayers, Map = fresh.Map };
            if (found == null || found.Count == 0) { return result; }

            var taken = new List<string>();
            int freshPort, freshQuery;
            int.TryParse(fresh.Port, out freshPort);
            int.TryParse(fresh.QueryPort, out freshQuery);

            int port = Number(found, Port, 65535);
            int query = Number(found, QueryPort, 65535);
            if (port > 0)
            {
                // Without a query port of its own the server keeps the distance a new server would have
                int wanted = query > 0 ? query : port + (freshQuery - freshPort);
                if (wanted < 1 || wanted > 65535) { wanted = port; }
                if (InUse(usedPorts, port) || InUse(usedPorts, wanted))
                {
                    result.Notes.Add("Port " + port.ToString(CultureInfo.InvariantCulture) + " from the files of this server is already taken by another server here. "
                        + "This one gets port " + fresh.Port + " and writes it into its files at the first start.");
                }
                else
                {
                    result.Port = port.ToString(CultureInfo.InvariantCulture);
                    result.QueryPort = wanted.ToString(CultureInfo.InvariantCulture);
                    taken.Add("port " + result.Port);
                    if (wanted != port) { taken.Add("query port " + result.QueryPort); }
                }
            }
            else if (query > 0)
            {
                if (InUse(usedPorts, query))
                {
                    result.Notes.Add("Query port " + query.ToString(CultureInfo.InvariantCulture) + " from the files of this server is already taken by another server here. "
                        + "This one gets query port " + fresh.QueryPort + " and writes it into its files at the first start.");
                }
                else
                {
                    result.QueryPort = query.ToString(CultureInfo.InvariantCulture);
                    taken.Add("query port " + result.QueryPort);
                }
            }

            int players = Number(found, MaxPlayers, int.MaxValue);
            if (players > 0)
            {
                result.MaxPlayers = players.ToString(CultureInfo.InvariantCulture);
                taken.Add(result.MaxPlayers + (players == 1 ? " slot" : " slots"));
            }

            string map;
            if (found.TryGetValue(Map, out map) && !string.IsNullOrWhiteSpace(map))
            {
                result.Map = map.Trim();
                taken.Add("map " + result.Map);
            }

            string name;
            if (found.TryGetValue(Name, out name) && !string.IsNullOrWhiteSpace(name) && !string.Equals(name.Trim(), fresh.Name, StringComparison.Ordinal))
            {
                if (nameTyped)
                {
                    result.Notes.Add("The files of this server call it \"" + name.Trim() + "\". At the first start they get the name entered here: \"" + fresh.Name + "\".");
                }
                else
                {
                    result.Name = name.Trim();
                    taken.Add("name \"" + result.Name + "\"");
                }
            }

            if (taken.Count > 0) { result.Notes.Insert(0, "Taken from the files of this server: " + string.Join(", ", taken) + "."); }
            return result;
        }

        /// <summary>Values from a Java properties file such as server.properties, by the names used here</summary>
        /// <param name="queryEnabledKey">The query port only counts when this switch stands on true</param>
        public static Dictionary<string, string> FromProperties(string path, string portKey, string queryPortKey, string maxPlayersKey, string queryEnabledKey = null)
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) { return found; }

            bool queryEnabled = queryEnabledKey == null;

            foreach (string line in File.ReadAllLines(path))
            {
                Match match = Regex.Match(line, @"^\s*([^#!=:\s][^=:\s]*)\s*[=:]\s*(.*?)\s*$");
                if (!match.Success) { continue; }
                string key = match.Groups[1].Value, value = match.Groups[2].Value;
                if (value.Length == 0) { continue; }
                if (key == portKey) { found[Port] = value; }
                else if (key == queryPortKey) { found[QueryPort] = value; }
                else if (key == maxPlayersKey) { found[MaxPlayers] = value; }
                else if (key == queryEnabledKey) { queryEnabled = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase); }
            }

            if (!queryEnabled) { found.Remove(QueryPort); }

            return found;
        }

        private static bool InUse(ICollection<int> usedPorts, int port)
        {
            return usedPorts != null && usedPorts.Contains(port);
        }

        private static int Number(IDictionary<string, string> found, string key, int max)
        {
            string text;
            int number;
            return found.TryGetValue(key, out text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= max ? number : 0;
        }
    }
}

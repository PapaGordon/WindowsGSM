// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>Saves outside the server folder, e.g. in the Windows user profile. A game class or plugin names the folders in a method <c>string[] GetSaveFolders()</c>, the backup takes them along while the backup config is still on its default.</summary>
    public static class SaveFolders
    {
        // the folders the game names that exist right now
        public static List<string> Get(object gameServer)
        {
            var folders = new List<string>();
            try
            {
                var method = gameServer?.GetType().GetMethod("GetSaveFolders", Type.EmptyTypes);
                if (method?.Invoke(gameServer, null) is IEnumerable<string> named)
                {
                    foreach (string folder in named)
                    {
                        if (string.IsNullOrWhiteSpace(folder)) { continue; }
                        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Trim())));
                        if (Directory.Exists(path) && !folders.Contains(path, StringComparer.OrdinalIgnoreCase)) { folders.Add(path); }
                    }
                }
            }
            catch (Exception)
            {
                // a plugin that fails here must not stop the backup of the server folder
            }

            return folders;
        }

        // What goes into the backup. A backup config changed by hand counts as it is.
        // serverFolder: the one that holds serverfiles. added: the folders that were added, to tell the admin.
        public static List<string> Combine(IReadOnlyList<string> configured, string serverFolder, IEnumerable<string> gameFolders, List<string> added)
        {
            var locations = configured.ToList();
            string standard = Path.Combine(serverFolder, "serverfiles");
            if (locations.Count == 0 || !IsInside(locations[0], standard) || !IsInside(standard, locations[0]) || locations.Skip(1).Any(location => !IsInside(location, serverFolder))) { return locations; }

            foreach (string folder in gameFolders)
            {
                if (locations.Any(location => IsInside(folder, location))) { continue; }
                locations.Add(folder);
                added.Add(folder);
            }

            return locations;
        }

        // Servers of the same game can share a save folder outside their own.
        // Returns the first folder that lies in one of the others or holds one of them, null if none.
        public static string FirstShared(IEnumerable<string> folders, IEnumerable<string> others)
        {
            var compare = others.ToList();
            return folders.FirstOrDefault(folder => compare.Any(other => IsInside(folder, other) || IsInside(other, folder)));
        }

        /// <summary>The value of a start parameter like <c>-name value</c>, <c>-name "a b"</c> or <c>-name=value</c>, null without it</summary>
        public static string GetParameter(string parameters, string name)
        {
            Match match = Regex.Match(parameters ?? string.Empty, "(?:^|\\s)\"?-" + Regex.Escape(name) + "(?:=|\\s+)(?:\"([^\"]+)\"|([^\\s\"]+))", RegexOptions.IgnoreCase);
            if (!match.Success) { return null; }
            return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        }

        private static bool IsInside(string path, string folder)
        {
            string Normalize(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(p))) + Path.DirectorySeparatorChar;
            return Normalize(path).StartsWith(Normalize(folder), StringComparison.OrdinalIgnoreCase);
        }
    }
}

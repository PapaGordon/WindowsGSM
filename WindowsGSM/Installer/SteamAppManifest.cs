// Made by PapaGordon
using System;
using System.IO;
using System.Text.RegularExpressions;
using WindowsGSM.Functions;

namespace WindowsGSM.Installer
{
    /// <summary>
    /// Reads the result of an update from steamapps/appmanifest_*.acf. SteamCMD can exit with 0 even when the update failed.
    /// </summary>
    public class SteamAppManifest
    {
        private const int StateUpdateRequired = 2;
        private const int StateFullyInstalled = 4;
        private const string ResultNoConnection = "6";

        private readonly string _path;
        private readonly string _retiredPath;

        public SteamAppManifest(string serverFiles, string appId)
        {
            _path = Path.Combine(serverFiles, "steamapps", $"appmanifest_{appId}.acf");
            _retiredPath = _path + ".old";
        }

        // Null for servers that don't come from SteamCMD.
        public static SteamAppManifest For(string serverId, object gameServer)
        {
            var type = gameServer.GetType();
            string appId = (type.GetProperty("AppId")?.GetValue(gameServer) ?? type.GetField("AppId")?.GetValue(gameServer)) as string;
            return string.IsNullOrWhiteSpace(appId) ? null : new SteamAppManifest(ServerPath.GetServersServerFiles(serverId), appId);
        }

        // Null when the app is fully installed or the manifest says nothing about it.
        public string GetUpdateError()
        {
            string text = Read();
            if (!int.TryParse(Value(text, "StateFlags"), out int state)) { return null; }
            if ((state & StateFullyInstalled) != 0 && (state & StateUpdateRequired) == 0) { return null; }

            string error = $"SteamCMD did not finish the update. Installed build: {Value(text, "buildid") ?? "none"}, available build: {Value(text, "TargetBuildID") ?? "unknown"}, state: {state}, result: {Value(text, "UpdateResult") ?? "unknown"}.";
            return IsStuck(text) ? error + " If this keeps happening, use Actions > Update > \"Check and repair files\"." : error;
        }

        // Steam needs the file list of the installed build for an update. For old builds it refuses to hand it out
        // and reports "No connection", so the update can never succeed. Without the manifest SteamCMD checks the
        // files on disk against the new build instead.
        public bool RetireIfStuck()
        {
            if (!IsStuck(Read())) { return false; }

            try
            {
                File.Move(_path, _retiredPath, true);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Puts the old manifest back when the repair never got as far as downloading anything.
        public void FinishRepair()
        {
            string text = Read();
            bool started = long.TryParse(Value(text, "BytesDownloaded"), out long bytes) && bytes > 0;
            bool installed = text != null && GetUpdateError() == null;

            try
            {
                if (!File.Exists(_retiredPath)) { return; }
                if (started || installed) { File.Delete(_retiredPath); }
                else { File.Move(_retiredPath, _path, true); }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The .old file is ignored by SteamCMD and can stay.
            }
        }

        private static bool IsStuck(string text)
        {
            string target = Value(text, "TargetBuildID");
            string installed = Value(text, "buildid");
            return Value(text, "UpdateResult") == ResultNoConnection
                && int.TryParse(Value(text, "StateFlags"), out int state) && (state & StateUpdateRequired) != 0
                && !string.IsNullOrEmpty(installed) && installed != "0"
                && !string.IsNullOrEmpty(target) && target != "0" && target != installed;
        }

        private string Read()
        {
            try { return File.Exists(_path) ? File.ReadAllText(_path) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        private static string Value(string text, string key)
        {
            if (text == null) { return null; }
            var match = Regex.Match(text, "^\\s*\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value : null;
        }
    }
}

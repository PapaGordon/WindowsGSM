using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace WindowsGSM.Installer
{
    // Hands SteamCMD the password in a small script file. A command line can be seen in Task Manager, and programs that log every start keep it.
    // The file is gone as soon as SteamCMD has read it. Until then only administrators, Windows itself and whoever runs WindowsGSM get in.
    public static class SteamLogin
    {
        private static string Folder => ServerPath.GetBin("steamcmd", "login");
        private static readonly TimeSpan Longest = TimeSpan.FromHours(1);
        private static readonly TimeSpan AfterExit = TimeSpan.FromMinutes(1);

        // The part of the command line that logs in
        public static string GetCommand(string username, string password)
        {
            string file = Write($"login \"{username}\" \"{password}\"");
            // Some drives have no rights at all. Everybody could read the file there, so that would be worse.
            return file == null ? $"+login \"{username}\" \"{password}\"" : $"+runscript \"{file}\"";
        }

        private static string Write(string line)
        {
            DeleteOld(Longest);
            string file = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                Directory.CreateDirectory(Folder);
                if (PrivateFiles.KeepPrivate(Folder).Count > 0) { return null; }
                File.WriteAllText(file, line + "\r\n", new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Delete(file);
                return null;
            }

            // A plugin can run SteamCMD itself, then nobody says when it's done
            _ = Task.Delay(Longest).ContinueWith(_ => Delete(file));
            return file;
        }

        // Before the start: takes the file away once SteamCMD logs in or has nothing more to say.
        // A fresh SteamCMD updates itself first and can go on as a new process, so the end of the first one says little.
        public static void Watch(Process steamCMD)
        {
            string parameters = steamCMD.StartInfo.Arguments;
            if (GetFile(parameters) == null) { return; }

            steamCMD.EnableRaisingEvents = true;
            steamCMD.Exited += (sender, e) => Task.Delay(AfterExit).ContinueWith(_ => Forget(parameters));
            steamCMD.OutputDataReceived += (sender, e) => Read(steamCMD, e.Data);
        }

        // Every line that SteamCMD writes, and null after the last one
        public static void Read(Process steamCMD, string line)
        {
            if (line == null || line.Contains("Logging in", StringComparison.OrdinalIgnoreCase)) { Forget(steamCMD.StartInfo.Arguments); }
        }

        public static void Forget(string parameters)
        {
            if (GetFile(parameters) is string file) { Delete(file); }
        }

        private static string GetFile(string parameters)
        {
            Match script = Regex.Match(parameters ?? string.Empty, "\\+runscript \"([^\"]+)\"");
            return script.Success && string.Equals(Path.GetDirectoryName(script.Groups[1].Value), Folder, StringComparison.OrdinalIgnoreCase) ? script.Groups[1].Value : null;
        }

        // Left behind when WindowsGSM or the computer went off in between
        public static void DeleteOld(TimeSpan age)
        {
            try
            {
                if (!Directory.Exists(Folder)) { return; }
                foreach (string file in Directory.GetFiles(Folder, "*.txt"))
                {
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) >= age) { Delete(file); }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private static void Delete(string file)
        {
            try { File.Delete(file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // DeleteOld tries again
        }
    }
}

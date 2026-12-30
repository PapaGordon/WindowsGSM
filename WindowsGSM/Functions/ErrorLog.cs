using System;
using System.IO;

namespace WindowsGSM.Functions
{
    // Everything about an error nobody thought of. The log of WindowsGSM only gets the message.
    static class ErrorLog
    {
        // Returns what to add to the message
        public static string Save(Exception e)
        {
            try
            {
                Directory.CreateDirectory(ServerPath.GetLogs());
                string file = $"ERROR_{DateTime.Now:yyyyMMdd}.log";
                File.AppendAllText(ServerPath.GetLogs(file), $"[{DateTime.Now:MM/dd/yyyy-HH:mm:ss}] {e}{Environment.NewLine}{Environment.NewLine}");
                return $" Details are in logs\\{file}.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return string.Empty; }
        }
    }
}

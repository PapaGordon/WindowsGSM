using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    // Who did what with a server, see Functions\History.cs
    public partial class ServerCore
    {
        public static string HistorySettings => ServerPath.Get(ServerPath.FolderName.Configs, "history.json");

        private bool _historyFailed;
        private DateTime _historyCleaned;

        public void Record(ServerTable server, string what, Sender by, string result, string why = null, string detail = null, TimeSpan? took = null)
        {
            try
            {
                List<string> notices = History.Write(ServerPath.GetLogs(), new History.Entry
                {
                    Server = int.Parse(server.ID),
                    Name = server.Name,
                    What = what,
                    By = by.Kind,
                    ById = by.Id,
                    ByName = by.Name,
                    Why = string.IsNullOrWhiteSpace(why) ? null : why,
                    Detail = string.IsNullOrWhiteSpace(detail) ? null : detail,
                    Result = result,
                    Seconds = took == null ? null : Math.Round(took.Value.TotalSeconds, 1)
                }, DateTimeOffset.Now);
                _historyFailed = false;
                notices.ForEach(notice => Log("System", $"[NOTICE] {notice}"));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                if (!_historyFailed) { Log("System", $"[NOTICE] The history couldn't be written. {e.Message}"); }
                _historyFailed = true;
            }
        }

        // When WindowsGSM opens and then once a day
        public async void StartHistoryCleanup()
        {
            while (!Closed)
            {
                if (_historyCleaned != DateTime.Today)
                {
                    _historyCleaned = DateTime.Today;
                    int? days = History.ReadDays(HistorySettings, out string problem);
                    if (days == null)
                    {
                        Log("System", $"[NOTICE] No old history or Discord bot log is deleted, because configs\\history.json can't be used. {problem}");
                    }
                    else
                    {
                        try { await Task.Run(() => History.Clean(ServerPath.GetLogs(), days.Value, DateTime.Today)); }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log("System", $"[NOTICE] Old history couldn't be deleted. {e.Message}"); }
                    }
                }
                await Task.Delay(TimeSpan.FromMinutes(10));
            }
        }
    }
}

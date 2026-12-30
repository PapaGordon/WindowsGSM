using System;
using WindowsGSM.Functions;

// When a crashed server restarts, gets a backup or stays off
static class CrashGuardChecks
{
    static int _failed;

    static int Main()
    {
        var guard = new CrashGuard();
        Check(guard.MayRestart, "a server without a crash may start");

        guard.ReportCrash(TimeSpan.FromHours(9));
        Check(guard.MayRestart && guard.MayBackup, "first crash after a long run: restart with backup");
        guard.ReportCrash(TimeSpan.FromSeconds(20));
        Check(guard.MayRestart && !guard.MayBackup, "second crash in a row: restart without backup");
        guard.ReportCrash(TimeSpan.FromSeconds(20));
        Check(!guard.MayRestart && !guard.MayBackup, "third crash in a row: stays off");

        guard.Reset();
        guard.ReportCrash(TimeSpan.FromSeconds(20));
        Check(guard.MayRestart && guard.MayBackup, "a start by hand begins a new row");

        guard = new CrashGuard();
        for (int i = 0; i < 20; i++) guard.ReportCrash(TimeSpan.FromHours(2));
        Check(guard.MayRestart, "many crashes with long runs between them never stop the restarts");

        // A big modpack that crashes at the end of loading
        guard = new CrashGuard();
        for (int i = 0; i < 3; i++) guard.ReportCrash(TimeSpan.FromMinutes(6));
        Check(!guard.MayRestart, "slow starts that crash each time are a row too");

        guard = new CrashGuard();
        for (int i = 0; i < 5; i++) guard.ReportCrash(null);
        Check(guard.MayRestart, "an unknown run time never keeps a server off");

        // A server that shuts itself down
        Check(CrashGuard.IsCleanExit(0, TimeSpan.FromHours(8)), "exit code 0 after a long run is a shutdown, not a crash");
        Check(CrashGuard.IsCleanExit(0, null), "also when the run time is unknown");
        Check(CrashGuard.Explain(-1073741515).Contains("DLL") && CrashGuard.Explain(-1073741515).Contains(@"Engine\Extras\Redist"), "a missing DLL is named");
        Check(CrashGuard.Explain(0) == null && CrashGuard.Explain(null) == null && CrashGuard.Explain(-1073741819) == null, "other exit codes get no hint");
        Check(!CrashGuard.IsCleanExit(0, TimeSpan.FromSeconds(59)), "exit code 0 right after the start is a failed start");
        Check(!CrashGuard.IsCleanExit(1, TimeSpan.FromHours(8)) && !CrashGuard.IsCleanExit(-1073741819, TimeSpan.FromHours(8)), "any other exit code is a crash");
        Check(!CrashGuard.IsCleanExit(null, TimeSpan.FromHours(8)), "an unknown exit code is a crash");
        Check(CrashGuard.RanLongEnough(TimeSpan.FromMinutes(1)) && CrashGuard.RanLongEnough(null) && !CrashGuard.RanLongEnough(TimeSpan.FromSeconds(59)), "a shutdown that the log shows also needs a minute of running");

        guard = new CrashGuard();
        for (int i = 0; i < 20; i++) guard.ReportCleanExit(TimeSpan.FromHours(3));
        Check(guard.MayRestart && guard.MayBackup, "a server with its own restart schedule goes on forever");
        guard = new CrashGuard();
        guard.ReportCleanExit(TimeSpan.FromMinutes(2));
        Check(guard.MayRestart && guard.MayBackup, "the first quick shutdown: restart with backup");
        for (int i = 0; i < 3; i++) guard.ReportCleanExit(TimeSpan.FromMinutes(2));
        Check(guard.MayRestart && !guard.MayBackup, "the fourth in a row: restart without backup");
        guard.ReportCleanExit(TimeSpan.FromMinutes(2));
        Check(!guard.MayRestart, "the fifth in a row: stays off");
        guard.Reset();
        Check(guard.MayRestart, "and may start again by hand");

        CheckHangWatch();

        Console.WriteLine(_failed == 0 ? "All checks passed" : _failed + " checks failed");
        return _failed == 0 ? 0 : 1;
    }

    static void CheckHangWatch()
    {
        var start = new DateTime(2026, 12, 28, 20, 0, 0, DateTimeKind.Utc);

        var watch = new HangWatch();
        Check(Ask(watch, start, 0, 60, false) == null, "a server that never answered is not reported");

        watch = new HangWatch();
        watch.Report(true, start);
        Check(Ask(watch, start, 1, 14, false) == null, "less than 5 minutes without an answer is fine");
        Check(watch.Report(true, start.AddSeconds(290)) == HangWatch.Change.None, "an answer before the limit starts the time again");
        int? reported = Ask(watch, start.AddSeconds(290), 1, 60, false);
        Check(reported == 15, "reported once after exactly 5 minutes");
        Check(watch.NotResponding && Ask(watch, start.AddHours(1), 1, 60, false) == null, "a hanging server is not reported again");
        Check(watch.Report(true, start.AddHours(3)) == HangWatch.Change.RespondingAgain && !watch.NotResponding, "the first answer after a hang is reported");
        Check(watch.Report(true, start.AddHours(3)) == HangWatch.Change.None, "further answers are not reported");

        watch = new HangWatch();
        watch.Report(true, start);
        Check(watch.Report(false, start.AddHours(8)) == HangWatch.Change.None, "one missed answer after the PC slept is not a hang");
    }

    // One question every 20 seconds, returns the number of the question with a report
    static int? Ask(HangWatch watch, DateTime start, int first, int last, bool answered)
    {
        int? reported = null;
        for (int i = first; i <= last; i++)
        {
            if (watch.Report(answered, start.AddSeconds(i * 20)) == HangWatch.Change.None) continue;
            if (reported != null) return -1;
            reported = i;
        }
        return reported;
    }

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + text);
        if (!ok) _failed++;
    }
}

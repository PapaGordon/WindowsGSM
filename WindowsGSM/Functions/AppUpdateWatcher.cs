using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace WindowsGSM.Functions
{
    // The few seconds without WindowsGSM. This runs in the old version (WindowsGSM.exe.old), without a window.
    // It waits until WindowsGSM is closed, puts the new EXE in place and starts it.
    // If the new one doesn't come up, the old one comes back.
    public static class AppUpdateWatcher
    {
        public const string Argument = "/UpdateWatch";

        // The game servers go on without WindowsGSM, but nobody restarts one that crashes. So not longer than this.
        public static TimeSpan ForNewVersion = TimeSpan.FromMinutes(2);
        public static TimeSpan ForOldVersion = TimeSpan.FromMinutes(1);

        // args: /UpdateWatch <process id of the old version> <event that says the watcher is there>
        public static int Run(string[] args, string folder)
        {
            if (args.Length < 3 || !int.TryParse(args[1], out int oldId)) { return 2; }

            AppUpdate.State state = AppUpdate.ReadState(folder);
            if (state == null || state.Phase != AppUpdate.Handover) { return 2; }

            using (var signal = new EventWaitHandle(false, EventResetMode.ManualReset, state.Signal))
            {
                Process old = null;
                try { old = Process.GetProcessById(oldId); }
                catch (ArgumentException) { }

                // Nobody waits for the watcher anymore, so nothing gets swapped
                if (!EventWaitHandle.TryOpenExisting(args[2], out EventWaitHandle here)) { return 2; }
                using (here) { here.Set(); }

                // Its window is closed by now. Whatever still hangs there, two at once would start servers twice.
                Try(() =>
                {
                    if (old == null || old.WaitForExit((int)ForOldVersion.TotalMilliseconds)) { return; }
                    old.Kill();
                    old.WaitForExit();
                });

                string wrong = StartNew(folder, state, signal);
                if (wrong == null) { return 0; }

                GoBack(folder, state, wrong);
                return 1;
            }
        }

        // null if the new version runs, otherwise what went wrong
        private static string StartNew(string folder, AppUpdate.State state, EventWaitHandle signal)
        {
            try { Patiently(() => AppUpdate.Swap(folder, state.ToHash)); }
            catch (Exception e) { return e.Message; }

            Process p;
            try { p = Start(AppUpdate.Exe(folder), folder); }
            catch (Exception e) { return $"The new version doesn't start. {e.Message}"; }

            var time = Stopwatch.StartNew();
            while (time.Elapsed < ForNewVersion)
            {
                if (signal.WaitOne(250)) { return null; }
                if (p.HasExited) { return $"The new version closed right after starting (exit code {p.ExitCode})."; }
            }

            // it may have finished in the last moment
            if (signal.WaitOne(0)) { return null; }
            try { p.Kill(); p.WaitForExit(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            return $"The new version didn't open its window within {ForNewVersion.TotalMinutes:0} minutes.";
        }

        private static void GoBack(string folder, AppUpdate.State state, string reason)
        {
            state = AppUpdate.ReadState(folder) ?? state; // the list of running servers is written last

            // Every step for itself. Whatever goes wrong here, at the end some WindowsGSM has to run.
            bool back = Try(() => Patiently(() =>
            {
                // Without the swap the old EXE is still in place. A virus scanner can also have taken the new one away.
                bool there = File.Exists(AppUpdate.Exe(folder)) && AppUpdate.Same(AppUpdate.Hash(AppUpdate.Exe(folder)), state.FromHash);
                if (!there) { AppUpdate.SwapBack(folder); }
            }));
            Try(() => File.Delete(AppUpdate.NewExe(folder)));

            state.Phase = AppUpdate.Failed;
            state.Reason = reason;
            Try(() => Patiently(() => AppUpdate.SaveState(folder, state)));

            // The copy is the old version too. It has to be told that this watcher, the same file, is no second WindowsGSM.
            if (!back || !Try(() => Start(AppUpdate.Exe(folder), folder))) { Start(AppUpdate.OldExe(folder), folder, "/ForceStart"); }
        }

        private static bool Try(Action step)
        {
            try { step(); return true; }
            catch (Exception) { return false; }
        }

        private static Process Start(string exe, string folder, string arguments = "")
        {
            // Not through the shell. The rights are there already, so Windows doesn't ask.
            return Process.Start(new ProcessStartInfo(exe, arguments) { WorkingDirectory = folder, UseShellExecute = false });
        }

        // A virus scanner likes to hold a new file for a moment
        private static void Patiently(Action action)
        {
            for (int left = 20; ; left--)
            {
                try { action(); return; }
                catch (Exception e) when (left > 0 && (e is IOException || e is UnauthorizedAccessException) && !(e is FileNotFoundException)) { Thread.Sleep(500); }
            }
        }
    }
}

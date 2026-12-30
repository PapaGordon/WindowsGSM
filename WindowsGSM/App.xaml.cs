using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace WindowsGSM
{
    public partial class App : Application
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private static EventWaitHandle _fromOld; // held until this window is gone

        protected override void OnStartup(StartupEventArgs e)
        {
            // the task scheduler starts us in system32
            Directory.SetCurrentDirectory(WindowsGSM.MainWindow.WGSM_PATH);

            string folder = WindowsGSM.MainWindow.WGSM_PATH, oldRuns = Functions.AppUpdate.OldRuns(folder);
            bool forceStart = false, showCrashHint = false;
            foreach (string arg in e.Args)
            {
                switch (arg)
                {
                    case "/ForceStart": forceStart = true; break;
                    case "/ShowCrashHint": showCrashHint = true; break;
                }
            }

            if (!forceStart)
            {
                if (EventWaitHandle.TryOpenExisting(oldRuns, out EventWaitHandle running))
                {
                    running.Dispose();
                    System.Media.SystemSounds.Beep.Play();
                    MessageBox.Show("Another instance is already running", $"{AppInfo.ShortName} already running", MessageBoxButton.OK, MessageBoxImage.Warning);
                    Process.GetCurrentProcess().Kill();
                }

                // other running instances of this EXE
                var wgsm = (from p in Process.GetProcesses()
                            where ((Predicate<Process>)(p_ =>
                            {
                                try
                                {
                                    return p_.MainModule.FileName.Equals(Process.GetCurrentProcess().MainModule.FileName);
                                }
                                catch
                                {
                                    return false;
                                }
                            }))(p)
                            select p).ToList();

                // show the one that's already open
                foreach (var process in wgsm)
                {
                    if (process.Id != Process.GetCurrentProcess().Id)
                    {
                        System.Media.SystemSounds.Beep.Play();
                        MessageBox.Show("Another instance is already running", $"{AppInfo.ShortName} already running", MessageBoxButton.OK, MessageBoxImage.Warning);
                        SetForegroundWindow(process.MainWindowHandle);
                        Process.GetCurrentProcess().Kill();
                    }
                }
            }

            if (string.Equals(Environment.ProcessPath, Functions.AppUpdate.OldExe(folder), StringComparison.OrdinalIgnoreCase))
            {
                _fromOld = new EventWaitHandle(false, EventResetMode.ManualReset, oldRuns);
            }

            AppDomain.CurrentDomain.UnhandledException += async (s, args) =>
            {
                string version = string.Concat(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString().Reverse().Skip(2).Reverse());
                string logPath = Path.Combine(Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName), "logs");
                Directory.CreateDirectory(logPath);

                string logFile = Path.Combine(logPath, $"CRASH_{DateTime.Now.ToString("yyyyMMdd")}.log");
                File.AppendAllText(logFile, $"{AppInfo.Name} v{version}\n\n" + args.ExceptionObject);
#if !DEBUG
                RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM");
                if (key != null && (key.GetValue("RestartOnCrash") ?? false).ToString() == "True")
                {
                    Process p = new Process
                    {
                        StartInfo =
                        {
                            WorkingDirectory = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName),
                            FileName = "cmd.exe",
                            Arguments = $"/C echo {AppInfo.ShortName} will auto restart after 10 seconds... & echo Close this windows to cancel... & ping 0 -w 1000 -n 10 > NUL & start WindowsGSM.exe /ForceStart /ShowCrashHint",
                            UseShellExecute = false
                        }
                    };
                    p.Start();
                    Process.GetCurrentProcess().Kill();
                }
#endif
            };

            // One failed click or timer must not take the whole program down, nobody would watch the servers then.
            // Not before the window is there, and not when it goes on and on.
            MainWindow shown = null;
            DateTime minute = DateTime.MinValue;
            int errors = 0;
            DispatcherUnhandledException += (s, args) =>
            {
                if (shown == null) { return; }
                if (DateTime.UtcNow - minute > TimeSpan.FromMinutes(1)) { minute = DateTime.UtcNow; errors = 0; }
                if (++errors > 10) { return; }

                args.Handled = true;
                string details = "";
                try
                {
                    string file = $"ERROR_{DateTime.Now:yyyyMMdd}.log";
                    File.AppendAllText(Functions.ServerPath.GetLogs(file), $"[{DateTime.Now:MM/dd/yyyy-HH:mm:ss}] {args.Exception}{Environment.NewLine}{Environment.NewLine}");
                    details = $" Details are in logs\\{file}.";
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }

                try { shown.Log("System", $"[ERROR] {args.Exception.Message}{details}"); }
                catch { } // The log itself can be what failed
            };

            Functions.ServerStop.AllowCtrlCForServers();

            MainWindow mainwindow = new MainWindow(showCrashHint);

            if (mainwindow.MahAppSwitch_MinimizeOnStart.IsOn)
            {
                mainwindow.Hide();
            }
            else
            {
                mainwindow.Show();
            }
            shown = mainwindow;
        }
    }
}

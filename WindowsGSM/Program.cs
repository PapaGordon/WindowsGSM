using System;

namespace WindowsGSM
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // WindowsGSM.exe.old puts a new version in place, no window for that
            if (args.Length > 0 && args[0] == Functions.AppUpdateWatcher.Argument)
            {
                Environment.Exit(Functions.AppUpdateWatcher.Run(args, WindowsGSM.MainWindow.WGSM_PATH));
            }

            App.Main();
        }
    }
}

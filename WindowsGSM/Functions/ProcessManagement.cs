// Made by PapaGordon
using System;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    public static class ProcessManagement
    {
        // Plugins that use this: the original WindowsGSM has no SendStopSignal, users need Raziel7893's fork or Evolved.
        // Sends a graceful shutdown signal. Most servers close cleanly on it, hopefully with a save
        // (they need that for OS reboots anyway).
        public static bool SendStopSignal(Process p)
        {
            if (!ServerStop.SendCtrlC(p)) return false;
            ServerStop.WaitForExit(p, 10000);
            return true;
        }

        // Asks the process to close, kills it only if it can't be asked. MainWindow.Server_BeginStop waits for the exit.
        public static void StopProcess(Process p)
        {
            ServerStop.RequestOrKill(p);
        }

        public static async Task<string> GetCommandLineByApproximatePath(string path)
        {
            return await Task.Run(() =>
            {
                try
                {
                    string query = $"SELECT CommandLine FROM Win32_Process WHERE ExecutablePath LIKE '%{path.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("'", @"\'")}%'";
                    using (ManagementObjectSearcher mos = new ManagementObjectSearcher(query))
                    using (ManagementObjectCollection moc = mos.Get())
                    {
                        return (from mo in moc.Cast<ManagementObject>() select mo["CommandLine"]).First().ToString();
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.Message);
                    return null;
                }
            });
        }
    }
}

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
        //If you use that in plugins, make sure to mention that the users NEED to use WGSM versions based on this fork
        //sends a gracefull shutdown signal to the given process.
        //this should work for most if not all servers to close cleanly with hopefully a save before (most servers implement that to be compatible with OS reboots and stuff)
        public static bool SendStopSignal(Process p)
        {
            if (!ServerStop.SendCtrlC(p)) return false;
            ServerStop.WaitForExit(p, 10000);
            return true;
        }

        //Asks the process to close and only kills it if it can't be asked. MainWindow.Server_BeginStop waits for the exit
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

// Made by PapaGordon
using System;
using System.IO;
using System.Security;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The scheduled task behind "Start with Windows", set up through the Task Scheduler interface of Windows.
    /// The command schtasks can't change everything: a task it creates is ended by Windows after three days.
    /// </summary>
    internal static class Autostart
    {
        private const string TaskName = "WindowsGSM"; // Existing installations have a task with this name
        private const int CreateOrUpdate = 6;
        private const int InteractiveToken = 3;
        private const int NotFound = unchecked((int)0x80070002);

        public static void Set(bool enable, string program)
        {
            dynamic folder = GetRootFolder();
            if (enable)
            {
                folder.RegisterTask(TaskName, GetDefinition(program, Environment.UserDomainName + "\\" + Environment.UserName), CreateOrUpdate, null, null, InteractiveToken, null);
                return;
            }

            try { folder.DeleteTask(TaskName, 0); }
            catch (Exception e) when (e is FileNotFoundException || e.HResult == NotFound) { }
        }

        private static dynamic GetRootFolder()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service.GetFolder("\\");
        }

        // PT0S: no time limit. The battery settings matter for a laptop or a server with a UPS.
        internal static string GetDefinition(string program, string user)
        {
            return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    <LogonTrigger>
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <Delay>PT10S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{SecurityElement.Escape(program)}</Command>
    </Exec>
  </Actions>
</Task>";
        }
    }
}

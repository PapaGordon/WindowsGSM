// Made by PapaGordon
using System.Diagnostics;

namespace WindowsGSM.Functions
{
    /// <summary>For games whose console output can also be read from a file</summary>
    public interface IConsoleResume
    {
        /// <summary>Continues the output of a server that was already running when WindowsGSM started. False if this server writes no such file.</summary>
        bool ResumeConsole(Process process);
    }
}

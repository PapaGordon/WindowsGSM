// Made by PapaGordon
using System.Diagnostics;

namespace WindowsGSM.Functions
{
    /// <summary>For games whose console output can also be read from a file</summary>
    public interface IConsoleResume
    {
        /// <summary>Continues the output of a server that was already running when WindowsGSM started</summary>
        /// <returns>false if this server doesn't write such a file</returns>
        bool ResumeConsole(Process process);
    }
}

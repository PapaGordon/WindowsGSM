using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace WindowsGSM.Functions
{
    // When somebody signed in to Windows. It stays the same until they sign out or the PC restarts, so it tells
    // "WindowsGSM was opened again" from "the PC was off". The uptime can't, it runs on over a shutdown with fast startup.
    public static class WindowsSession
    {
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
        private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);

        private const int CurrentSession = -1;
        private const int SessionInfo = 24; // WTSSessionInfo
        private const int LogonTimeAt = 200, InfoSize = 216; // in WTSINFOW

        // Null if Windows doesn't say
        public static string GetLogonTime()
        {
            try
            {
                if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, SessionInfo, out IntPtr buffer, out int bytes)) { return null; }
                try
                {
                    long time = bytes >= InfoSize ? Marshal.ReadInt64(buffer, LogonTimeAt) : 0;
                    return time > 0 ? DateTime.FromFileTimeUtc(time).ToString("o", CultureInfo.InvariantCulture) : null;
                }
                finally { WTSFreeMemory(buffer); }
            }
            catch (Exception) { return null; }
        }
    }
}

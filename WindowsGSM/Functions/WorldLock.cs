using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowsGSM.Functions
{
    // Minecraft runs in a java.exe from outside the server folder, so one that was left over isn't found by its path.
    // It keeps session.lock in its world open for as long as it runs, and Windows knows who has a file open.
    // It's only named, never ended here. Whoever started it may want to save first.
    public static class WorldLock
    {
        // "java (process 1234)", null if no Java has a world of this server open
        public static string FindHolder(string serverFiles)
        {
            if (!Directory.Exists(serverFiles)) { return null; }

            try
            {
                foreach (string world in Directory.EnumerateDirectories(serverFiles))
                {
                    string file = Path.Combine(world, "session.lock");
                    string holder = File.Exists(file) ? FindJava(file) : null;
                    if (holder != null) { return holder; }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }

            return null;
        }

        private static string FindJava(string file)
        {
            var key = new StringBuilder(33);
            if (RmStartSession(out uint session, 0, key) != 0) { return null; }
            try
            {
                if (RmRegisterResources(session, 1, new[] { file }, 0, IntPtr.Zero, 0, null) != 0) { return null; }

                uint count = 16, reasons = 0;
                var users = new ProcessInfo[count];
                if (RmGetList(session, out _, ref count, users, ref reasons) != 0) { return null; }

                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        // A virus scanner or a backup can have it open too, that's no server
                        using (var process = System.Diagnostics.Process.GetProcessById(users[i].Id))
                        {
                            if (process.ProcessName.StartsWith("java", StringComparison.OrdinalIgnoreCase)) { return $"{process.ProcessName} (process {process.Id})"; }
                        }
                    }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { } // Just ended
                }

                return null;
            }
            finally { RmEndSession(session); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessInfo
        {
            public int Id;
            public System.Runtime.InteropServices.ComTypes.FILETIME Started;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string ServiceName;
            public int Kind;
            public uint Status, TerminalSession;
            [MarshalAs(UnmanagedType.Bool)] public bool Restartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint session, int flags, StringBuilder key);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(uint session, uint files, string[] names, uint processes, IntPtr noProcesses, uint services, string[] serviceNames);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] ProcessInfo[] users, ref uint reasons);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint session);
    }
}

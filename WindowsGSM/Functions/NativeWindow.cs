using System;
using System.Runtime.InteropServices;

namespace WindowsGSM.Functions
{
    // The windows of the servers, straight from Windows
    internal static class NativeWindow
    {
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, WindowShowStyle nCmdShow);

        [DllImport("user32.dll")]
        public static extern int SetWindowText(IntPtr hWnd, string windowName);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    }

    internal enum WindowShowStyle : uint
    {
        Hide = 0,
        ShowNormal = 1,
        Show = 5,
        Minimize = 6,
        ShowMinNoActivate = 7
    }
}

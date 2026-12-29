# Made by PapaGordon
# Prints the last lines a hidden server console shows. Runs as its own process,
# because a process can only look at one console at a time.
param([Parameter(Mandatory)][int]$ProcessId, [int]$Lines = 14)

Add-Type @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class ConsoleScreen {
    [StructLayout(LayoutKind.Sequential)] struct Point { public short X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Box { public short Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public Point Size; public Point Cursor; public ushort Colors; public Box Window; public Point Largest; }
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll")] static extern bool GetConsoleScreenBufferInfo(IntPtr screen, out Info info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool ReadConsoleOutputCharacter(IntPtr screen, [Out] char[] text, uint length, Point from, out uint read);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static string[] Read(uint processId, int lines) {
        var result = new List<string>();
        FreeConsole();
        if (!AttachConsole(processId)) { result.Add("(no console, error " + Marshal.GetLastWin32Error() + ")"); return result.ToArray(); }
        IntPtr screen = CreateFile("CONOUT$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        Info info;
        if (screen == new IntPtr(-1) || !GetConsoleScreenBufferInfo(screen, out info)) { FreeConsole(); result.Add("(console can't be read)"); return result.ToArray(); }
        for (int y = info.Cursor.Y; y >= 0 && result.Count < lines; y--) {
            var text = new char[info.Size.X]; uint read;
            ReadConsoleOutputCharacter(screen, text, (uint)text.Length, new Point { X = 0, Y = (short)y }, out read);
            string line = new string(text, 0, (int)read).TrimEnd();
            if (line.Length > 0) result.Insert(0, line);
        }
        CloseHandle(screen);
        FreeConsole();
        return result.ToArray();
    }
}
'@

[ConsoleScreen]::Read([uint32]$ProcessId, $Lines) | Where-Object { $_ -notmatch 'password|token|secret|key' } | ForEach-Object { $_.Substring(0, [math]::Min(190, $_.Length)) }

// Made by PapaGordon
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Asks a server to close and leaves it the time to save.
    /// MainWindow.Server_BeginStop does the waiting and only ends the process after the time limit.
    /// </summary>
    public static class ServerStop
    {
        public const int DefaultSeconds = 60;
        public const int MinimumSeconds = 10;
        public const int MaximumSeconds = 1800;

        // Time a server always gets after its stop command, however long saving took before
        public const int MinimumAfterStopMs = 10000;

        // Longest time a stop function may run beyond the limit
        public const int HangingStopMs = 240000;

        // WindowsGSM can only be attached to one console at a time, so stops of several servers take turns here
        public static readonly object ConsoleLock = new object();

        // Longest time an attach waits for a server that is just being started
        private const int StartWaitMs = 10000;
        private static int _starting;

        /// <summary>
        /// A new process gets the console that WindowsGSM is attached to at that moment, and would later receive the CTRL+C meant for the other server.
        /// So a start waits until WindowsGSM is attached to nothing, and nothing attaches while a start runs. Dispose the result after the start.
        /// </summary>
        public static IDisposable BeginStart()
        {
            lock (ConsoleLock) { _starting++; }
            return new StartScope();
        }

        /// <summary>For the window: waits without blocking it</summary>
        public static System.Threading.Tasks.Task<IDisposable> BeginStartAsync() => System.Threading.Tasks.Task.Run(() => BeginStart());

        private sealed class StartScope : IDisposable
        {
            private int _ended;
            public void Dispose() { if (Interlocked.Exchange(ref _ended, 1) == 0) { Interlocked.Decrement(ref _starting); } }
        }

        /// <summary>Call inside <see cref="ConsoleLock"/> before attaching to a console. A start that hangs is not waited for forever.</summary>
        public static void WaitForStarts()
        {
            for (int waited = 0; Volatile.Read(ref _starting) > 0 && waited < StartWaitMs; waited += 50) { Thread.Sleep(50); }
        }

        // The event has to reach all processes of that console while WindowsGSM ignores it and is attached
        private const int DeliveryMs = 1500;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint processId);

        [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
        private static extern bool FreeConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCtrlHandler(ConsoleCtrlDelegate handler, bool add);

        private delegate bool ConsoleCtrlDelegate(uint ctrlType);

        // A handler of our own instead of SetConsoleCtrlHandler(null, true): Windows passes that ignore flag on to
        // new processes, and a server started in this moment would never react to CTRL+C.
        private static readonly ConsoleCtrlDelegate IgnoreHandler = ctrlType => ctrlType == 0;

        /// <summary>Clears an ignore flag that WindowsGSM itself was started with, otherwise all servers would inherit it.</summary>
        public static void AllowCtrlCForServers()
        {
            SetConsoleCtrlHandler(null, false);
        }

        /// <summary>
        /// Time limit for a stop. The setting of the server counts first, then the field StopSeconds
        /// of the game class (plugins can have one too), then the default.
        /// </summary>
        public static int GetSeconds(string setting, object gameServer)
        {
            int seconds;
            if (int.TryParse(setting, out seconds) && seconds > 0)
                return Math.Min(MaximumSeconds, Math.Max(MinimumSeconds, seconds));

            return GetDefaultSeconds(gameServer);
        }

        /// <summary>
        /// How long a stop function may wait by itself, so that the time limit of the server holds:
        /// the time it wants, but never more than the limit less the time every server gets after the stop command.
        /// </summary>
        public static int GetWaitMs(string setting, object gameServer, int wantedMs)
        {
            return Math.Max(1000, Math.Min(wantedMs, GetSeconds(setting, gameServer) * 1000 - MinimumAfterStopMs));
        }

        public static int GetDefaultSeconds(object gameServer)
        {
            var field = gameServer == null ? null : gameServer.GetType().GetField("StopSeconds");
            if (field != null && field.FieldType == typeof(int))
                return Math.Min(MaximumSeconds, Math.Max(MinimumSeconds, (int)field.GetValue(gameServer)));

            return DefaultSeconds;
        }

        /// <summary>Sends CTRL+C to the console of the server. True when it was sent or the server is already closed.</summary>
        public static bool SendCtrlC(Process process)
        {
            lock (ConsoleLock)
            {
                bool attached = false, ignored = false;
                try
                {
                    if (process == null || process.HasExited)
                        return true;

                    WaitForStarts();
                    attached = AttachConsole((uint)process.Id);
                    if (!attached)
                        return false;

                    ignored = SetConsoleCtrlHandler(IgnoreHandler, true);
                    if (!ignored || !GenerateConsoleCtrlEvent(0, 0))
                        return false;

                    Thread.Sleep(DeliveryMs);
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return HasExited(process);
                }
                catch (Win32Exception)
                {
                    return false;
                }
                catch (DllNotFoundException)
                {
                    return false; // Tests outside Windows
                }
                finally
                {
                    if (attached)
                        FreeConsole();
                    if (ignored)
                        SetConsoleCtrlHandler(IgnoreHandler, false);
                }
            }
        }

        [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
        private struct InputRecord
        {
            [FieldOffset(0)] public ushort EventType;
            [FieldOffset(4)] public int KeyDown;
            [FieldOffset(8)] public ushort RepeatCount;
            [FieldOffset(10)] public ushort VirtualKeyCode;
            [FieldOffset(12)] public ushort VirtualScanCode;
            [FieldOffset(14)] public char Character;
            [FieldOffset(16)] public uint ControlKeyState;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool WriteConsoleInputW(IntPtr input, InputRecord[] records, uint length, out uint written);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern short VkKeyScanW(char character);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyW(uint code, uint mapType);

        /// <summary>The key presses for a line of text and Enter, as a keyboard would deliver them to a console.</summary>
        public static ushort[][] KeysFor(string line, Func<char, short> keyOf)
        {
            var keys = new System.Collections.Generic.List<ushort[]>();
            foreach (char character in line + "\r")
            {
                short key = character == '\r' ? (short)0x0D : keyOf(character);
                ushort code = key == -1 ? (ushort)0 : (ushort)(key & 0xFF);
                ushort shift = key != -1 && (key & 0x100) != 0 ? (ushort)0x10 : (ushort)0;
                keys.Add(new ushort[] { 1, code, character, shift });
                keys.Add(new ushort[] { 0, code, character, shift });
            }
            return keys.ToArray();
        }

        /// <summary>
        /// Types a line into the console of the server as key presses. Some consoles read the keyboard themselves
        /// and never see text that is only posted to their window. False when the console could not be reached.
        /// </summary>
        public static bool TypeIntoConsole(Process process, string line)
        {
            lock (ConsoleLock)
            {
                bool attached = false;
                IntPtr input = new IntPtr(-1);
                try
                {
                    if (process == null || process.HasExited)
                        return false;

                    WaitForStarts();
                    attached = AttachConsole((uint)process.Id);
                    if (!attached)
                        return false;

                    input = CreateFileW("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (input == new IntPtr(-1))
                        return false;

                    ushort[][] keys = KeysFor(line, VkKeyScanW);
                    var records = new InputRecord[keys.Length];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        records[i] = new InputRecord
                        {
                            EventType = 1,
                            KeyDown = keys[i][0],
                            RepeatCount = 1,
                            VirtualKeyCode = keys[i][1],
                            VirtualScanCode = (ushort)MapVirtualKeyW(keys[i][1], 0),
                            Character = (char)keys[i][2],
                            ControlKeyState = keys[i][3]
                        };
                    }

                    uint written;
                    return WriteConsoleInputW(input, records, (uint)records.Length, out written) && written == records.Length;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
                catch (Win32Exception)
                {
                    return false;
                }
                catch (DllNotFoundException)
                {
                    return false; // Tests outside Windows
                }
                catch (EntryPointNotFoundException)
                {
                    return false;
                }
                finally
                {
                    if (input != new IntPtr(-1))
                        CloseHandle(input);
                    if (attached)
                        FreeConsole();
                }
            }
        }

        private delegate bool WindowCallback(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, System.Text.StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        private const uint WM_CLOSE = 0x0010;
        private const uint GW_OWNER = 4;

        // The windows WindowsGSM has found for its servers, by process id. It hides them, and Windows only finds visible windows.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, IntPtr> Windows = new System.Collections.Concurrent.ConcurrentDictionary<int, IntPtr>();

        /// <summary>Keeps the window of a server so that it is still found after it was hidden</summary>
        public static void RememberWindow(Process process, IntPtr window)
        {
            try
            {
                if (process != null && window != IntPtr.Zero) { Windows[process.Id] = window; }
            }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// The window of the server that takes its commands and its close button, also when WindowsGSM has hidden it.
        /// Zero when the server has none.
        /// </summary>
        public static IntPtr FindWindow(Process process)
        {
            try
            {
                if (process == null || process.HasExited) { return IntPtr.Zero; }
                int id = process.Id;

                // What the process object still knows. A refresh would lose a hidden window.
                IntPtr known = process.MainWindowHandle;
                if (BelongsTo(known, id)) { return known; }

                if (Windows.TryGetValue(id, out known) && BelongsTo(known, id)) { return known; }

                // A console window belongs to the server even while it is hidden. Other hidden windows are helpers of Windows and get nothing.
                IntPtr console = IntPtr.Zero, visible = IntPtr.Zero;
                EnumWindows((window, parameter) =>
                {
                    if (!BelongsTo(window, id) || GetWindow(window, GW_OWNER) != IntPtr.Zero) { return true; }

                    var name = new System.Text.StringBuilder(64);
                    GetClassName(window, name, name.Capacity);
                    if (name.ToString() == "ConsoleWindowClass") { console = window; return false; }
                    if (visible == IntPtr.Zero && IsWindowVisible(window)) { visible = window; }
                    return true;
                }, IntPtr.Zero);

                return console != IntPtr.Zero ? console : visible;
            }
            catch (InvalidOperationException) { return IntPtr.Zero; }
            catch (Win32Exception) { return IntPtr.Zero; }
            catch (DllNotFoundException) { return IntPtr.Zero; } // Tests outside Windows
            catch (EntryPointNotFoundException) { return IntPtr.Zero; }
        }

        // Hidden windows of servers without a console that close the server cleanly when they are asked to close
        private static readonly string[] QuitWindows = { "Unity.BatchModeWindow", "Conan Exiles Control Window" };

        /// <summary>
        /// The window that gets the close request. Servers of some engines run without a console and without a visible window,
        /// but keep a hidden one that shuts the server down in order. Zero when there is none.
        /// </summary>
        public static IntPtr FindWindowToClose(Process process)
        {
            IntPtr window = FindWindow(process);
            if (window != IntPtr.Zero) { return window; }

            try
            {
                if (process == null || process.HasExited) { return IntPtr.Zero; }
                int id = process.Id;

                EnumWindows((candidate, parameter) =>
                {
                    if (!BelongsTo(candidate, id) || GetWindow(candidate, GW_OWNER) != IntPtr.Zero) { return true; }

                    var name = new System.Text.StringBuilder(64);
                    GetClassName(candidate, name, name.Capacity);
                    if (Array.IndexOf(QuitWindows, name.ToString()) < 0) { return true; }

                    window = candidate;
                    return false;
                }, IntPtr.Zero);

                return window;
            }
            catch (InvalidOperationException) { return IntPtr.Zero; }
            catch (Win32Exception) { return IntPtr.Zero; }
            catch (DllNotFoundException) { return IntPtr.Zero; } // Tests outside Windows
            catch (EntryPointNotFoundException) { return IntPtr.Zero; }
        }

        private static bool BelongsTo(IntPtr window, int processId)
        {
            if (window == IntPtr.Zero || !IsWindow(window)) { return false; }

            uint owner;
            GetWindowThreadProcessId(window, out owner);
            return owner == (uint)processId;
        }

        /// <summary>CTRL+C first, otherwise the close button of the window. False when neither is possible.</summary>
        public static bool Request(Process process)
        {
            if (SendCtrlC(process))
                return true;

            try
            {
                if (process.HasExited)
                    return true;

                // Process.CloseMainWindow only knows visible windows, and WindowsGSM hides the window of its servers
                IntPtr window = FindWindowToClose(process);
                return window != IntPtr.Zero && PostMessage(window, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            catch (InvalidOperationException)
            {
                return HasExited(process);
            }
            catch (DllNotFoundException)
            {
                return false; // Tests outside Windows
            }
        }

        /// <summary>Types the stop command into the console window. Without a window the server gets CTRL+C.</summary>
        public static void SendToWindow(Process process, string command)
        {
            IntPtr window = FindWindow(process);
            if (window == IntPtr.Zero)
                RequestOrKill(process);
            else
                ServerConsole.SendMessageToMainWindow(window, command);
        }

        /// <summary>
        /// Sends a command the way the server takes it: through its input if WindowsGSM shows its console, otherwise through its window.
        /// A server that WindowsGSM picked up while it was running has lost its input. Without a window it gets CTRL+C.
        /// </summary>
        public static void SendCommand(Process process, string command)
        {
            bool hasInput;
            try { hasInput = process.StartInfo.RedirectStandardInput; }
            catch (InvalidOperationException) { hasInput = false; } // Not started by this WindowsGSM

            if (hasInput)
                process.StandardInput.WriteLine(command);
            else
                SendToWindow(process, command);
        }

        /// <summary>For servers that take neither CTRL+C nor a close button there is nothing to wait for.</summary>
        public static void RequestOrKill(Process process)
        {
            if (!Request(process))
                Kill(process);
        }

        // Processes that WindowsGSM ended itself. Tells them apart from a server that ends itself with the same exit code.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Process, object> Ended = new System.Runtime.CompilerServices.ConditionalWeakTable<Process, object>();

        public static void Kill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    Ended.GetValue(process, key => new object());
                }
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }

        /// <summary>True when the server closed within the time.</summary>
        public static bool WaitForExit(Process process, int milliseconds)
        {
            try { return process == null || process.WaitForExit(milliseconds); }
            catch (InvalidOperationException) { return true; }
            catch (Win32Exception) { return false; }
        }

        public static bool HasExited(Process process)
        {
            try { return process == null || process.HasExited; }
            catch (InvalidOperationException) { return true; }
            catch (Win32Exception) { return false; }
        }

        /// <summary>Null when Windows no longer knows it, for example for a server that ended before WindowsGSM looked</summary>
        public static int? GetExitCode(Process process)
        {
            try { return process != null && process.HasExited ? process.ExitCode : (int?)null; }
            catch (InvalidOperationException) { return null; }
            catch (Win32Exception) { return null; }
        }

        /// <summary>
        /// True when the stop did not end the way the server ends itself: something ended its process.
        /// A game class whose server leaves with exit code -1 after its own stop command (Rust does, after it has saved)
        /// says so with the field QuitExitCode. Then only a kill by WindowsGSM counts.
        /// </summary>
        public static bool WasForced(Process process, object gameServer)
        {
            if (!WasKilled(process)) { return false; }

            object unused;
            if (Ended.TryGetValue(process, out unused)) { return true; }

            var field = gameServer == null ? null : gameServer.GetType().GetField("QuitExitCode");
            return !(field != null && field.FieldType == typeof(int) && (int)field.GetValue(gameServer) == -1);
        }

        /// <summary>
        /// True for a game that can only be ended: no console, no command, no window that takes a close request.
        /// Its game class says so with the field EndsWithoutShutdown. The log then names that instead of warning about a failed shutdown.
        /// </summary>
        public static bool EndsWithoutShutdown(object gameServer)
        {
            var field = gameServer == null ? null : gameServer.GetType().GetField("EndsWithoutShutdown");
            return field != null && field.FieldType == typeof(bool) && (bool)field.GetValue(gameServer);
        }

        /// <summary>
        /// Some servers finish their shutdown, close their log and then never end their program.
        /// A game class or plugin that knows this says so with a method bool HasShutDown(DateTime stopRequestedUtc).
        /// </summary>
        public static bool SaysItHasShutDown(object gameServer, DateTime stopRequestedUtc)
        {
            try
            {
                var method = gameServer == null ? null : gameServer.GetType().GetMethod("HasShutDown", new[] { typeof(DateTime) });
                return method != null && method.ReturnType == typeof(bool) && (bool)method.Invoke(gameServer, new object[] { stopRequestedUtc });
            }
            catch (Exception)
            {
                return false; // A broken plugin must not turn a stop into a kill
            }
        }

        /// <summary>
        /// True when a program started from this file is running. For servers that consist of a console program and the game
        /// it starts: when the game is gone, the server has shut down, even if the console program stays open.
        /// A process that can't be looked at counts as running.
        /// </summary>
        public static bool RunsFrom(string file)
        {
            foreach (Process process in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(file)))
            {
                try
                {
                    if (process.HasExited) { continue; }
                    if (string.Equals(process.MainModule.FileName, file, StringComparison.OrdinalIgnoreCase)) { return true; }
                }
                catch (InvalidOperationException) { } // Ended in this moment
                catch (Win32Exception) { return true; }
                catch (NotSupportedException) { return true; }
                finally { process.Dispose(); }
            }

            return false;
        }

        /// <summary>True when the log was written after the stop was asked for and its last lines contain the text.</summary>
        public static bool LogEndsWith(string file, string text, DateTime stopRequestedUtc)
        {
            try
            {
                var info = new System.IO.FileInfo(file);
                if (!info.Exists || info.LastWriteTimeUtc < stopRequestedUtc.AddSeconds(-2)) { return false; }

                using (var stream = new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                {
                    stream.Seek(-Math.Min(stream.Length, 2048), System.IO.SeekOrigin.End);
                    using (var reader = new System.IO.StreamReader(stream))
                    {
                        return reader.ReadToEnd().IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
            }
            catch (System.IO.IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>Process.Kill ends a process with exit code -1. Shows when a game class or plugin ended the server itself.</summary>
        public static bool WasKilled(Process process)
        {
            try { return process != null && process.HasExited && process.ExitCode == -1; }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WindowsGSM.Functions
{
    public class ServerConsole
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private const int WM_KEYDOWN = 0x0100;
        private const int WM_CHAR = 0x0102;
        private const int WM_GETTEXT = 0x000D;
        private const int WM_GETTEXTLENGTH = 0x000E;

        private const int MAX_LINE = ConsoleLines.MaxLines;
        private readonly ConsoleLines _consoleList = new ConsoleLines();
        private readonly List<string> _recorderConsoleList = new List<string>();
        private bool _recording;
        private readonly string _serverId;
        private int _lineNumber = 0;

        public string JoinCodeLine = "";

        public ConsoleLines Lines => _consoleList;

        public ServerConsole(string serverId)
        {
            _serverId = serverId;
        }

        public ServerConsole(int serverId)
        {
            _serverId = serverId.ToString();
        }

        public async void AddOutput(object sender, DataReceivedEventArgs args)
        {
            AddOutputLine(args.Data);
        }

        // Native logs and redirected streams share the same output path.
        public void AddOutputLine(string line)
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                // A line can still be on its way when its server is no longer known
                MainWindow.ServerMetadata known;
                if (int.TryParse(_serverId, out int id) && MainWindow._serverMetadata.TryGetValue(id, out known))
                {
                    known.ServerConsole.Add(line);
                }
            });
        }

        // players who joined before WindowsGSM was opened
        public void KnowPlayers(IEnumerable<string> names)
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                MainWindow.ServerMetadata known;
                if (!int.TryParse(_serverId, out int id) || !MainWindow._serverMetadata.TryGetValue(id, out known)) { return; }
                foreach (string name in names) { known.ServerConsole.Lines.KnowPlayer(name); }
            });
        }

        public async void Input(Process process, string text, IntPtr mainWindow)
        {
            if (!process.HasExited)
            {
                bool redirectStandardInput = false;
                try
                {
                    redirectStandardInput = process.StartInfo.RedirectStandardInput;
                }
                catch (Exception) { }
                if (redirectStandardInput)
                {
                    try
                    {
                        process.StandardInput.WriteLine(text);
                        Add(text);
                    }
                    catch
                    {
                    }
                }
                else
                {
                    await Task.Run(() =>
                    {
                        if (!process.HasExited && process.ProcessName == "7DaysToDieServer")
                        {
                            SetForegroundWindow(mainWindow);
                            var current = GetForegroundWindow();
                            var wgsmWindow = Process.GetCurrentProcess().MainWindowHandle;
                            if (current != wgsmWindow)
                            {
                                SendWaitToMainWindow("{TAB}");
                                SendWaitToMainWindow(text);
                                SendWaitToMainWindow("{TAB}");
                                SendWaitToMainWindow(text);
                                SendWaitToMainWindow("{ENTER}");
                                SetForegroundWindow(wgsmWindow);
                            }
                        }
                        else
                        {
                            SendMessageToMainWindow(mainWindow, text);
                        }
                    });
                }
            }
        }

        public void Clear()
        {
            _consoleList.Clear();
        }

        public string Get()
        {
            return _consoleList.ToString();
        }

        public string GetPreviousCommand()
        {
            --_lineNumber;
            return (_consoleList.Count == 0) ? string.Empty : _consoleList[GetLineNumber()];
        }

        public string GetNextCommand()
        {
            ++_lineNumber;
            return (_consoleList.Count == 0) ? string.Empty : _consoleList[GetLineNumber()];
        }

        public int GetLineNumber()
        {
            if (_lineNumber < 0)
            {
                _lineNumber = 0;
            }
            else if (_lineNumber >= _consoleList.Count)
            {
                _lineNumber = (_consoleList.Count <= 0) ? 0 : _consoleList.Count - 1;
            }

            return _lineNumber;
        }

        public void Add(string text)
        {
            text = ConsoleLines.WithoutTerminalCodes(text);

            if (_serverId == "0")
            {
                _lineNumber = _consoleList.Count + 1;

                if (_consoleList.Count > 0 && text == _consoleList[_consoleList.Count - 1])
                {
                    return;
                }
            }

            lock (_recorderConsoleList)
            {
                if (_recording)
                {
                    _recorderConsoleList.Add(text);

                    if (_recorderConsoleList.Count > MAX_LINE)
                    {
                        _recorderConsoleList.RemoveAt(0);
                    }
                }
            }

            //check for known join codes
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (text.Contains("join code", StringComparison.InvariantCultureIgnoreCase) || text.Contains("joincode", StringComparison.InvariantCultureIgnoreCase))
            {
                JoinCodeLine = text;
                SendWebhookAsync(text);
            }

            _consoleList.Add(text);
        }

        public async Task SendWebhookAsync(string text)
        {
            await System.Windows.Application.Current.Dispatcher.Invoke(async () =>
            {
                MainWindow WindowsGSM = (MainWindow)System.Windows.Application.Current.MainWindow;
                if (WindowsGSM.IsServerExist(_serverId))
                {
                    MainWindow.ServerStatus serverStatus = WindowsGSM.GetServerStatus(_serverId);
                    var server = WindowsGSM.GetServerTableById(_serverId);
                    if (WindowsGSM.GetServerMetadata(_serverId).DiscordAlert && JoinCodeAlertsEnabled(WindowsGSM))
                    {
                        var webhook = new DiscordWebhook(WindowsGSM.GetServerMetadata(_serverId).DiscordWebhook, WindowsGSM.GetServerMetadata(_serverId).DiscordMessage, WindowsGSM.GetServerMetadata(_serverId).SkipUserSetup);
                        await webhook.SendPlain($"Server {_serverId}, {server.Name}:  Join Code Found: {text}");
                    }
                }
            });
        }

        public static async void SendToProcess(Process process, string text, IntPtr mainWindow)
        {
            if (!process.HasExited)
            {
                bool redirectStandardInput = false;
                try
                {
                    redirectStandardInput = process.StartInfo.RedirectStandardInput;
                }
                catch (Exception) { }
                if (redirectStandardInput)
                {
                    try
                    {
                        process.StandardInput.WriteLine(text);
                    }
                    catch
                    {
                    }
                }
                else
                {
                    await Task.Run(() =>
                    {
                        if (!process.HasExited && process.ProcessName == "7DaysToDieServer")
                        {
                            SetForegroundWindow(mainWindow);
                            var current = GetForegroundWindow();
                            var wgsmWindow = Process.GetCurrentProcess().MainWindowHandle;
                            if (current != wgsmWindow)
                            {
                                SendWaitToMainWindow("{TAB}");
                                SendWaitToMainWindow(text);
                                SendWaitToMainWindow("{TAB}");
                                SendWaitToMainWindow(text);
                                SendWaitToMainWindow("{ENTER}");
                                SetForegroundWindow(wgsmWindow);
                            }
                        }
                        else
                        {
                            SendMessageToMainWindow(mainWindow, text);
                        }
                    });
                }
            }
        }

        public static void SendMessageToMainWindow(IntPtr hWnd, string message)
        {
            // PostMessage loses repeated chars: send 1111111, the window may get 1111 or 11111
            for (int i = 0; i < message.Length; i++)
            {
                // so a None key goes in between
                if (i > 0 && message[i] == message[i - 1])
                {
                    PostMessage(hWnd, WM_KEYDOWN, (IntPtr)Keys.None, (IntPtr)0);
                }

                PostMessage(hWnd, WM_CHAR, (IntPtr)message[i], (IntPtr)0);
            }

            PostMessage(hWnd, WM_KEYDOWN, (IntPtr)Keys.Enter, (IntPtr)(0 << 29 | 0));
        }

        public static void SetMainWindow(IntPtr hWnd)
        {
            SetForegroundWindow(hWnd);
        }

        public static void SendWaitToMainWindow(string keys)
        {
            try
            {
                SendKeys.SendWait(keys);
            }
            catch
            {
                /*
                    System.ComponentModel.Win32Exception (0x80004005): Access is denied
                    at System.Windows.Forms.SendKeys.SendInput(Byte[] oldKeyboardState, Queue previousEvents)
                    at System.Windows.Forms.SendKeys.Send(String keys, Control control, Boolean wait)
                    at System.Windows.Forms.SendKeys.SendWait(String keys)

                    This error may happen in Windows Server R2, UAC problem, not sure how to fix

                    https://github.com/WindowsGSM/WindowsGSM/issues/14
                */
            }
        }

        public void StartRecorder()
        {
            lock (_recorderConsoleList)
            {
                _recorderConsoleList.Clear();
                _recording = true;
            }
        }

        public string StopRecorder()
        {
            lock (_recorderConsoleList)
            {
                _recording = false;
                var text = string.Join(Environment.NewLine, _recorderConsoleList);
                _recorderConsoleList.Clear();
                return text;
            }
        }

        private bool JoinCodeAlertsEnabled(MainWindow WindowsGSM)
        {
            return (WindowsGSM.GetServerMetadata(_serverId).SendJoinCodeAlert);
        }
    }
}

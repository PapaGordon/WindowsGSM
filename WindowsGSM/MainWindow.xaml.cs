// Made by PapaGordon
using ControlzEx.Theming;
using LiveCharts;
using LiveCharts.Wpf;
using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using Microsoft.Win32;
using NCrontab;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WindowsGSM.DiscordBot;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Query;
using WindowsGSM.Installer;
using Label = System.Windows.Controls.Label;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;

namespace WindowsGSM
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : MetroWindow
    {
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, WindowShowStyle nCmdShow);

        [DllImport("user32.dll")]
        private static extern int SetWindowText(IntPtr hWnd, string windowName);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        private static class RegistryKeyName
        {
            public const string HardWareAcceleration = "HardWareAcceleration";
            public const string UIAnimation = "UIAnimation";
            public const string DarkTheme = "DarkTheme";
            public const string StartOnBoot = "StartOnBoot";
            public const string MinimizedOnStart = "MinimizeOnStart";
            public const string RestartOnCrash = "RestartOnCrash";
            public const string ThemeColor = "DonorColor"; // Value name from the original, kept so a chosen color survives
            public const string SendStatistics = "SendStatistics";
            public const string Height = "Height";
            public const string Width = "Width";
            public const string DiscordBotAutoStart = "DiscordBotAutoStart";
            public const string ListShare = "ListShare";
        }

        public class ServerMetadata
        {
            public ServerStatus ServerStatus = ServerStatus.Stopped;
            public Process Process;
            public Process StoppingProcess; // Set while the server saves and closes
            public bool Crashed; // Shown in the list until the server is started again
            public bool NotResponding; // Runs, but has stopped answering queries
            public DateTime? StartedAt; // UTC, null when unknown
            public readonly CrashGuard CrashGuard = new CrashGuard();
            public bool PickedUp; // Was already running when WindowsGSM started, so its console is out of reach
            public bool ExitCodeUnknown; // Picked up without a handle: Windows forgets how such a process ended
            public IntPtr MainWindow;
            public ServerConsole ServerConsole;

            // Basic Game Server Settings
            public bool AutoRestart;
            public bool RestartOnHang;
            public bool WarnPlayers;
            public int[] WarnMinutes = PlayerWarning.DefaultMinutes;
            public string WarnCommand;
            public bool AutoStart;
            public bool AutoUpdate;
            public bool UpdateOnStart;
            public bool UpdateWaiting; // An update that the next planned restart installs
            public bool BackupOnStart;
            public bool AutoFirewall = true;
            public readonly SemaphoreSlim FirewallLock = new SemaphoreSlim(1, 1);

            // Discord Alert Settings
            public bool DiscordAlert;
            public string DiscordMessage;
            public string DiscordWebhook;
            public bool AutoRestartAlert;
            public bool AutoStartAlert;
            public bool AutoUpdateAlert;
            public bool RestartCrontabAlert;
            public bool CrashAlert;
            public bool AutoIpUpdateAlert;
            public bool SkipUserSetup;
            public bool SendJoinCodeAlert;

            // Restart Crontab Settings
            public bool RestartCrontab;
            public string CrontabFormat;

            // Game Server Start Priority and Affinity
            public string CPUPriority;
            public string CPUAffinity;

            public bool EmbedConsole;
            public bool ShowConsole;
            public bool AutoScroll;

            //runntime member to determine if public Ip changed
            public string CurrentPublicIp;

            // For the pause between two alerts of the same kind
            public long LastAutoRestartAlert;
            public long LastCrashAlert;
            public ServerStatus LatestAlert = ServerStatus.Stopped;
        }

        private enum WindowShowStyle : uint
        {
            Hide = 0,
            ShowNormal = 1,
            Show = 5,
            Minimize = 6,
            ShowMinNoActivate = 7
        }

        public enum ServerStatus
        {
            Started = 0,
            Starting = 1,
            Stopped = 2,
            Stopping = 3,
            Restarted = 4,
            Restarting = 5,
            Updated = 6,
            Updating = 7,
            Backuped = 8,
            Backuping = 9,
            Restored = 10,
            Restoring = 11,
            Deleting = 12,
            Crashed = 13
        }

        public static readonly string WGSM_VERSION = "v" + string.Concat(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString());
        public static readonly int MAX_SERVER = 256;
        public static readonly string WGSM_PATH = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
        public static readonly string DEFAULT_THEME = "Cyan";

        // {0} name, {1} version, {2} original project, {3} parent fork, {4} this project
        private const string ABOUT_TEXT = "{0} {1}\n\n" +
            "Built on WindowsGSM by TatLead and the fork by Raziel7893.\nDeveloped further by MeFriendos.\n\n" +
            "Original project: {2}\n" +
            "Parent fork: {3}\n" +
            "This version: {4}\n\n" +
            "Free software under the MIT License.";

        private const string CLOSE_NOW_TITLE = "Servers are still closing";
        private const string CLOSE_NOW_TEXT = "WindowsGSM closes as soon as these servers are done:\n\n{0}\n\nClose WindowsGSM now without waiting?";
        private const string CLOSE_BUSY_TITLE = "Still working";
        private const string CLOSE_BUSY_TEXT = "WindowsGSM is still working on these servers:\n\n{0}\n\nClosing now cuts this off, and server files or a backup can end up incomplete. Close anyway?";
        private const string CLOSE_RUNNING_TITLE = "Servers running";
        private const string CLOSE_RUNNING_ONE_TEXT = "One server is running and will be stopped.\nClose anyway?";
        private const string CLOSE_RUNNING_TEXT = "{0} servers are running and will be stopped.\nClose anyway?";

        // {0} seconds
        private const string STOP_WAITING_TEXT = "[NOTICE] Waiting for the server to save and close (time limit: {0} seconds)";
        private const string STOP_TIMEOUT_TEXT = "[NOTICE] The server did not close within {0} seconds, so WindowsGSM ended its process. Changes since the last save may be lost.";
        private const string STOP_LEFT_OPEN_TEXT = "[NOTICE] The server finished shutting down, but its program stayed open. WindowsGSM closed it.";
        private const string STOP_ENDED_TEXT = "[NOTICE] This game has no way to shut down in order, so WindowsGSM ended its process.";
        private const string STOP_KILLED_TEXT = "[NOTICE] The server did not shut down normally. Its process was ended by force. Changes since the last save may be lost.";

        private readonly NotifyIcon notifyIcon;
        private Process Installer;

        public static readonly Dictionary<int, ServerMetadata> _serverMetadata = new Dictionary<int, ServerMetadata>();
        public ServerMetadata GetServerMetadata(object serverId) => _serverMetadata.TryGetValue(int.Parse(serverId.ToString()), out var s) ? s : null;

        public List<PluginMetadata> PluginsList = new List<PluginMetadata>();

        private readonly List<System.Windows.Controls.CheckBox> _checkBoxes = new List<System.Windows.Controls.CheckBox>();

        private readonly DiscordBot.Bot g_DiscordBot = new DiscordBot.Bot();

        private const long _webhookThresholdTimeInMs = 6000 * 5;

        // MahApps fills the area behind an open panel with the text color, which is white in the dark theme
        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (GetTemplateChild("PART_FlyoutModal") is System.Windows.Shapes.Shape behindPanel)
            {
                behindPanel.Fill = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
            }

            // Since .NET 10 MahApps can't move the window by itself, see WindowMover
            WindowMover.AttachWindow(this);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            HwndSource source = (HwndSource)PresentationSource.FromVisual(this);
            source.AddHook(new HwndSourceHook(HandleMessages));
        }

        private bool _closing; // The servers are being stopped, then the window closes itself
        private bool _closed;

        protected override async void OnClosing(CancelEventArgs e)
        {
            if (e.Cancel || _closed)
            {
                return;
            }

            e.Cancel = true;

            var dialog = await this.GetCurrentDialogAsync<BaseMetroDialog>();
            if (dialog != null && (ShowDialogsOverTitleBar || !dialog.DialogSettings.OwnerCanCloseWithDialog))
            {
                return;
            }

            var servers = ServerGrid.Items.Cast<ServerTable>().ToList();
            if (_closing)
            {
                string waiting = string.Join("\n", servers.Where(s => GetServerMetadata(s.ID).ServerStatus != ServerStatus.Stopped).Select(s => $"{s.Name} ({s.Status})"));
                if (await Ask(CLOSE_NOW_TITLE, string.Format(CLOSE_NOW_TEXT, waiting), "Close now", "Keep waiting", true))
                {
                    await CloseNow();
                }
                return;
            }

            var busy = servers.Where(s => IsWorkingOnFiles(GetServerMetadata(s.ID).ServerStatus)).ToList();
            if (busy.Count > 0)
            {
                string names = string.Join("\n", busy.Select(s => $"{s.Name} ({s.Status})"));
                if (!await Ask(CLOSE_BUSY_TITLE, string.Format(CLOSE_BUSY_TEXT, names), "Close anyway", "Keep open", true))
                {
                    return;
                }
            }

            int running = servers.Count(s => GetServerMetadata(s.ID).ServerStatus == ServerStatus.Started);
            if (running > 0)
            {
                string message = running == 1 ? CLOSE_RUNNING_ONE_TEXT : string.Format(CLOSE_RUNNING_TEXT, running);
                if (!await Ask(CLOSE_RUNNING_TITLE, message, "Stop and close", "Cancel"))
                {
                    return;
                }
            }

            _closing = true;
            do
            {
                await StoppAllServers();

                // A server may still be starting, or stopping since before the click
                await Task.Delay(500);
            }
            while (ServerGrid.Items.Cast<ServerTable>().Any(s => GetServerMetadata(s.ID).ServerStatus != ServerStatus.Stopped && !busy.Contains(s)));

            await CloseNow();
        }

        /// <summary>
        /// A question with buttons that say what they do. The message boxes of Windows put "Ja" and "Nein" under an English question.
        /// </summary>
        /// <param name="careful">Enter answers with no</param>
        private async Task<bool> Ask(string title, string text, string yes, string no, bool careful = false)
        {
            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = yes,
                NegativeButtonText = no,
                DefaultButtonFocus = careful ? MessageDialogResult.Negative : MessageDialogResult.Affirmative,
                CustomResourceDictionary = Functions.DialogLook.WideButtons(this)
            };
            return await this.ShowMessageAsync(title, text, MessageDialogStyle.AffirmativeAndNegative, settings) == MessageDialogResult.Affirmative;
        }

        private static bool IsWorkingOnFiles(ServerStatus status)
        {
            return status == ServerStatus.Updating || status == ServerStatus.Backuping || status == ServerStatus.Restoring || status == ServerStatus.Deleting;
        }

        private async Task CloseNow()
        {
            if (_closed) { return; }
            _closed = true;

            // A maximized or minimized window keeps the size it had before
            Rect size = WindowState == WindowState.Normal ? new Rect(0, 0, Width, Height) : RestoreBounds;
            if (!size.IsEmpty && size.Width > 0 && size.Height > 0)
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
                {
                    key?.SetValue(RegistryKeyName.Height, size.Height.ToString(CultureInfo.InvariantCulture));
                    key?.SetValue(RegistryKeyName.Width, size.Width.ToString(CultureInfo.InvariantCulture));
                }
            }

            // Otherwise the icon stays in the system tray until the mouse moves over it
            notifyIcon.Visible = false;
            notifyIcon.Dispose();

            try { await Task.WhenAny(g_DiscordBot.Stop(), Task.Delay(3000)); }
            catch (Exception) { }

            System.Windows.Application.Current.Shutdown();
        }

        public async Task StoppAllServers()
        {
            var stopTasks = new List<Task>();
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    stopTasks.Add(GameServer_Stop(server));
                }
            }

            if (stopTasks.Any())
            {
                await Task.WhenAll(stopTasks);
            }
        }

        private IntPtr HandleMessages(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 0x0112 == WM_SYSCOMMAND, 'Window' command message.
            // 0xF020 == SC_MINIMIZE, command to minimize the window.
            if (msg == 0x0112 && ((int)wParam & 0xFFF0) == 0xF020)
            {
                // Cancel the minimize.
                NotifyIcon_MouseClick(null, null);
                handled = true;
            }

            return IntPtr.Zero;
        }

        public MainWindow(bool showCrashHint)
        {
            //Add SplashScreen
            var splashScreen = new SplashScreen("Images/SplashScreen.png");
            splashScreen.Show(false, true);

            InitializeComponent();
            this.SourceInitialized += new EventHandler(OnSourceInitialized);

            Title = $"{AppInfo.Name} {WGSM_VERSION}";
            ApplyAppName();

            //Close SplashScreen
            splashScreen.Close(new TimeSpan(0, 0, 1));

            // Add all themes to comboBox_Themes
            ThemeManager.Current.Themes.Select(t => Path.GetExtension(t.Name).Trim('.')).Distinct().OrderBy(x => x).ToList().ForEach(delegate (string name) { comboBox_Themes.Items.Add(name); });

            for (int i = 0; i <= 5; i++)
            {
                comboBox_ProcessPriority.Items.Add(Functions.CPU.Priority.GetPriorityByInteger(i));
            }

            // Set up _serverMetadata
            for (int i = 0; i <= MAX_SERVER; i++)
            {
                _serverMetadata[i] = new ServerMetadata
                {
                    ServerStatus = ServerStatus.Stopped,
                    ServerConsole = new ServerConsole(i)
                };
            }

            var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM");
            if (key == null)
            {
                key = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\WindowsGSM");
                key.SetValue(RegistryKeyName.HardWareAcceleration, "True");
                key.SetValue(RegistryKeyName.UIAnimation, "True");
                key.SetValue(RegistryKeyName.DarkTheme, "False");
                key.SetValue(RegistryKeyName.StartOnBoot, "False");
                key.SetValue(RegistryKeyName.MinimizedOnStart, "False");
                key.SetValue(RegistryKeyName.RestartOnCrash, "False");
                key.SetValue(RegistryKeyName.ThemeColor, DEFAULT_THEME);
                key.SetValue(RegistryKeyName.Height, Height);
                key.SetValue(RegistryKeyName.Width, Width);
                key.SetValue(RegistryKeyName.DiscordBotAutoStart, "False");
            }

            RemoveOldReporting();

            MahAppSwitch_HardWareAcceleration.IsOn = (key.GetValue(RegistryKeyName.HardWareAcceleration) ?? true).ToString() == "True";
            MahAppSwitch_UIAnimation.IsOn = (key.GetValue(RegistryKeyName.UIAnimation) ?? true).ToString() == "True";
            MahAppSwitch_DarkTheme.IsOn = (key.GetValue(RegistryKeyName.DarkTheme) ?? false).ToString() == "True";
            // Loading the setting must not rewrite the scheduled task on every start
            MahAppSwitch_StartOnBoot.Toggled -= StartOnLogin_IsCheckedChanged;
            MahAppSwitch_StartOnBoot.IsOn = (key.GetValue(RegistryKeyName.StartOnBoot) ?? false).ToString() == "True";
            MahAppSwitch_StartOnBoot.Toggled += StartOnLogin_IsCheckedChanged;
            MahAppSwitch_MinimizeOnStart.IsOn = (key.GetValue(RegistryKeyName.MinimizedOnStart) ?? false).ToString() == "True";
            MahAppSwitch_RestartOnCrash.IsOn = (key.GetValue(RegistryKeyName.RestartOnCrash) ?? false).ToString() == "True";
            MahAppSwitch_DiscordBotAutoStart.IsOn = (key.GetValue(RegistryKeyName.DiscordBotAutoStart) ?? false).ToString() == "True";
            string color = (key.GetValue(RegistryKeyName.ThemeColor) ?? string.Empty).ToString();
            comboBox_Themes.SelectionChanged -= ComboBox_Themes_SelectionChanged;
            comboBox_Themes.SelectedItem = comboBox_Themes.Items.Contains(color) ? color : DEFAULT_THEME;
            comboBox_Themes.SelectionChanged += ComboBox_Themes_SelectionChanged;

            //double.parse can throw when the user changes locale after WindowsGsm setup
            //Height = (key.GetValue(RegistryKeyName.Height) == null) ? Height : double.Parse(key.GetValue(RegistryKeyName.Height).ToString());
            //Width = (key.GetValue(RegistryKeyName.Width) == null) ? Width : double.Parse(key.GetValue(RegistryKeyName.Width).ToString());
            var regValue = 0.0;
            if (InvariantTryParse((key.GetValue(RegistryKeyName.Height) ?? string.Empty).ToString(), out regValue) && regValue > 0)
                Height = regValue;
            if (InvariantTryParse((key.GetValue(RegistryKeyName.Width) ?? string.Empty).ToString(), out regValue) && regValue > 0)
                Width = regValue;
            if (InvariantTryParse((key.GetValue(RegistryKeyName.ListShare) ?? string.Empty).ToString(), out regValue) && regValue > 0 && regValue < 1)
            {
                row_list.Height = new GridLength(regValue, GridUnitType.Star);
                row_details.Height = new GridLength(1 - regValue, GridUnitType.Star);
            }
            key.Close();

            RenderOptions.ProcessRenderMode = MahAppSwitch_HardWareAcceleration.IsOn ? System.Windows.Interop.RenderMode.Default : System.Windows.Interop.RenderMode.SoftwareOnly;
            WindowTransitionsEnabled = MahAppSwitch_UIAnimation.IsOn;
            ThemeManager.Current.ChangeTheme(this, $"{(MahAppSwitch_DarkTheme.IsOn ? "Dark" : "Light")}.{comboBox_Themes.SelectedItem}");
            ApplyHomeColors(MahAppSwitch_DarkTheme.IsOn);
            //Not required - it is set in windows settings
            //SetStartOnBoot(MahAppSwitch_StartOnBoot.IsChecked ?? false);
            if (MahAppSwitch_DiscordBotAutoStart.IsOn)
            {
                switch_DiscordBot.IsOn = true;
            }

            // Add items to Set Affinity Flyout
            for (int i = 0; i < Environment.ProcessorCount; i++)
            {
                StackPanel stackPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(15, 0, 0, 0)
                };

                _checkBoxes.Add(new System.Windows.Controls.CheckBox());
                _checkBoxes[i].Focusable = false;
                var label = new Label
                {
                    Content = $"CPU {i}",
                    Padding = new Thickness(0, 5, 0, 5)
                };

                stackPanel.Children.Add(_checkBoxes[i]);
                stackPanel.Children.Add(label);
                StackPanel_SetAffinity.Children.Add(stackPanel);
            }

            // Add click listener on each checkBox
            foreach (var checkBox in _checkBoxes)
            {
                checkBox.Click += (sender, e) =>
                {
                    var server = (ServerTable)ServerGrid.SelectedItem;
                    if (server == null) { return; }

                CheckPrioity:
                    string priority = string.Empty;
                    for (int i = _checkBoxes.Count - 1; i >= 0; i--)
                    {
                        priority += (_checkBoxes[i].IsChecked ?? false) ? "1" : "0";
                    }

                    if (!priority.Contains("1"))
                    {
                        checkBox.IsChecked = true;
                        goto CheckPrioity;
                    }

                    textBox_SetAffinity.Text = Functions.CPU.Affinity.GetAffinityValidatedString(priority);

                    _serverMetadata[int.Parse(server.ID)].CPUAffinity = priority;
                    ServerConfig.SetSetting(server.ID, "cpuaffinity", priority);

                    if (GetServerMetadata(server.ID).Process != null && !GetServerMetadata(server.ID).Process.HasExited)
                    {
                        _serverMetadata[int.Parse(server.ID)].Process.ProcessorAffinity = Functions.CPU.Affinity.GetAffinityIntPtr(priority);
                    }
                };
            }

            notifyIcon = new NotifyIcon
            {
                BalloonTipTitle = AppInfo.Name,
                BalloonTipText = $"{AppInfo.ShortName} is running in the background",
                Text = AppInfo.Name,
                BalloonTipIcon = ToolTipIcon.Info,
                Visible = true
            };

            notifyIcon.Icon = new System.Drawing.Icon(System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Images/WindowsGSM-Icon.ico")).Stream, System.Windows.Forms.SystemInformation.SmallIconSize);
            notifyIcon.BalloonTipClicked += OnBalloonTipClick;
            notifyIcon.MouseClick += NotifyIcon_MouseClick;


            ServerPath.CreateAndFixDirectories();

            LoadPlugins(shouldAwait: false).GetAwaiter().GetResult();
            AddGamesToComboBox();

            ServerConfig.SaveFailed = (serverId, error) => Dispatcher.Invoke(() => Log(serverId, error));
            _ = Task.Run(() => DirectoryManagement.DeleteLeftovers(Path.Combine(WGSM_PATH, "servers")));

            LoadServerTable();

            if (ServerGrid.Items.Count > 0)
            {
                ServerGrid.SelectedItem = ServerGrid.Items[0];
            }

            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                var lastState = ServerCache.GetState(server.ID);
                if (lastState == ServerCache.State.Crashed) { SetServerStatus(server, "Crashed"); }

                int pid = ServerCache.GetPID(server.ID);
                if (pid != -1)
                {
                    Process p = null;
                    try
                    {
                        p = Process.GetProcessById(pid);
                    }
                    catch (ArgumentException)
                    {
                        // No such process
                    }

                    string pName = ServerCache.GetProcessName(server.ID);
                    if (p != null && !string.IsNullOrWhiteSpace(pName) && p.ProcessName == pName)
                    {
                        _serverMetadata[int.Parse(server.ID)].Process = p;
                        _serverMetadata[int.Parse(server.ID)].PickedUp = true;
                        _serverMetadata[int.Parse(server.ID)].StartedAt = GetStartTime(p);
                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Started;
                        SetServerStatus(server, "Started");

                        _serverMetadata[int.Parse(server.ID)].MainWindow = ServerCache.GetWindowsIntPtr(server.ID);
                        ServerStop.RememberWindow(p, _serverMetadata[int.Parse(server.ID)].MainWindow);

                        // Windows only keeps the exit code of a process as long as somebody holds on to it.
                        // Without this, a crash of a picked up server would look like a clean exit with code 0.
                        try
                        {
                            _ = p.SafeHandle;
                            _serverMetadata[int.Parse(server.ID)].ExitCodeUnknown = false;
                        }
                        catch (Exception)
                        {
                            _serverMetadata[int.Parse(server.ID)].ExitCodeUnknown = true;
                        }

                        p.Exited += (sender, e) => OnGameServerExited(server, p);
                        ResumeConsole(server, p);

                        StartAutoUpdateCheck(server);
                        StartRestartCrontabCheck(server);
                        StartQuery(server);
                    }
                    else if (lastState == ServerCache.State.Running)
                    {
                        // Nobody saw how it ended: a crash, a shutdown by the game itself or a restart of the computer
                        SetServerStatus(server, "Stopped");
                        Log(server.ID, "[NOTICE] The server was running when WindowsGSM was last open. It has ended since then.");
                    }
                }
            }

            if (showCrashHint)
            {
                string logFile = $"CRASH_{DateTime.Now:yyyyMMdd}.log";
                Log("System", $"{AppInfo.ShortName} crashed unexpectedly, please view the crash log {logFile}");
            }

            AutoStartServer();

            StartConsoleRefresh();

            StartServerTableRefresh();

            StartDashBoardRefresh();

            StartAutpIpUpdate();
        }

        /// <summary>
        /// Some games write their console into a file. For them the output goes on after WindowsGSM was restarted,
        /// and commands reach the console window.
        /// </summary>
        private void ResumeConsole(ServerTable server, Process p)
        {
            try
            {
                var config = new ServerConfig(server.ID);
                if (config.EmbedConsole && GameServer.Data.Class.Get(server.Game, config, PluginsList) is IConsoleResume game && game.ResumeConsole(p))
                {
                    _serverMetadata[int.Parse(server.ID)].PickedUp = false;
                }
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The console output could not be continued. {e.Message}");
            }
        }

        public void AddGamesToComboBox()
        {
            comboBox_InstallGameServer.Items.Clear();
            comboBox_ImportGameServer.Items.Clear();

            //Add games to ComboBox
            SortedList sortedList = new SortedList();
            List<DictionaryEntry> gameName = GameServer.Data.Icon.ResourceManager.GetResourceSet(System.Globalization.CultureInfo.CurrentUICulture, true, true).Cast<DictionaryEntry>().ToList();
            gameName.ForEach(delegate (DictionaryEntry entry) { sortedList.Add(entry.Key, $"/WindowsGSM;component/{entry.Value}"); });
            int pluginLoaded = 0;
            PluginsList.ForEach(delegate (PluginMetadata plugin)
            {
                if (plugin.IsLoaded && !GameServer.Data.BuiltInServers.Contains(plugin.FullName) && !sortedList.ContainsKey(plugin.FullName))
                {
                    pluginLoaded++;
                    sortedList.Add(plugin.FullName, plugin.GameImage == PluginManagement.DefaultPluginImage ? plugin.GameImage.Replace("pack://application:,,,", "/WindowsGSM;component") : plugin.GameImage);
                }
            });

            for (int i = 0; i < sortedList.Count; i++)
            {
                var row = new Images.Row
                {
                    Image = sortedList.GetByIndex(i).ToString(),
                    Name = sortedList.GetKey(i).ToString()
                };

                // A game whose server is no longer delivered can't be installed anew. A folder that exists can still be imported.
                if (!Functions.RetiredGames.Contains(row.Name))
                    comboBox_InstallGameServer.Items.Add(row);
                comboBox_ImportGameServer.Items.Add(row);
            }

            label_GameServerCount.Content = $"{comboBox_InstallGameServer.Items.Count} game servers supported";
        }

        public async Task LoadPlugins(bool shouldAwait = true)
        {
            var pm = new PluginManagement();
            PluginsList = await pm.LoadPlugins(shouldAwait);

            int loadedCount = 0;
            PluginsList.ForEach(delegate (PluginMetadata plugin)
            {
                try
                {
                    if (plugin.IsLoaded) { ShowPlugin(plugin); }
                }
                catch (Exception e)
                {
                    // One broken plugin must not keep WindowsGSM from starting
                    plugin.IsLoaded = false;
                    plugin.Error = e.ToString();
                }

                if (plugin.IsLoaded)
                {
                    loadedCount++;
                    return;
                }

                Directory.CreateDirectory(ServerPath.GetLogs(ServerPath.FolderName.Plugins));
                string logFile = ServerPath.GetLogs(ServerPath.FolderName.Plugins, $"{plugin.FileName}.log");
                try { File.WriteAllText(logFile, plugin.Error); } catch (IOException) { }
                Log("Plugins", $"{plugin.FileName} failed to load. See the log: {logFile.Replace(WGSM_PATH, string.Empty)}");
            });

            AddGamesToComboBox();

            Label_PluginInstalled.Content = PluginsList.Count.ToString();
            Label_PluginLoaded.Content = loadedCount.ToString();
            Label_PluginFailed.Content = (PluginsList.Count - loadedCount).ToString();

            Log("Plugins", $"Installed: {PluginsList.Count}, Loaded: {loadedCount}, Failed: {PluginsList.Count - loadedCount}");
        }

        private void ShowPlugin(PluginMetadata plugin)
        {
            var converter = new BrushConverter();
            Brush brush;
            try
            {
                brush = (Brush)converter.ConvertFromString(plugin.Plugin.color);
            }
            catch
            {
                brush = Brushes.DimGray;
            }

            var borderBase = new Border
            {
                BorderBrush = brush,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6),
                Margin = new Thickness(10, 0, 10, 10)
            };
            borderBase.SetResourceReference(Border.BackgroundProperty, "Home.ButtonFill");
            DockPanel.SetDock(borderBase, Dock.Top);
            var dockPanelBase = new DockPanel();
            var gameImage = new Border
            {
                BorderBrush = Brushes.White,
                Background = new ImageBrush
                {
                    Stretch = Stretch.Fill,
                    ImageSource = plugin.GameImage == PluginManagement.DefaultPluginImage ? PluginManagement.GetDefaultPluginBitmapSource() : new BitmapImage(new Uri(plugin.GameImage))
                },
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(10),
                Width = 63,
                Height = 63,
                MinWidth = 63,
                MinHeight = 63,
                Margin = new Thickness(0, 0, 10, 0)
            };
            dockPanelBase.Children.Add(gameImage);

            var dockPanel = new DockPanel { Margin = new Thickness(0, 0, 3, 0) };
            DockPanel.SetDock(dockPanel, Dock.Top);
            var label = new Label { Content = $"v{plugin.Plugin.version}", Padding = new Thickness(0) };
            DockPanel.SetDock(label, Dock.Right);
            dockPanel.Children.Add(label);
            label = new Label { Content = plugin.Plugin.name.Split('.').Last(), Padding = new Thickness(0), FontSize = 14, FontWeight = FontWeights.Bold };
            DockPanel.SetDock(label, Dock.Left);
            dockPanel.Children.Add(label);
            dockPanelBase.Children.Add(dockPanel);

            var textBlock = new TextBlock { Text = plugin.Plugin.description };
            DockPanel.SetDock(textBlock, Dock.Top);
            dockPanelBase.Children.Add(textBlock);

            var stackPanelBase = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
            var authorImage = new Border
            {
                Background = new ImageBrush
                {
                    Stretch = Stretch.Fill,
                    ImageSource = plugin.AuthorImage == PluginManagement.DefaultUserImage ? PluginManagement.GetDefaultUserBitmapSource() : new BitmapImage(new Uri(plugin.AuthorImage))
                },
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(30),
                Padding = new Thickness(10),
                Width = 25,
                Height = 25,
                Margin = new Thickness(0, 0, 5, 0)
            };
            stackPanelBase.Children.Add(authorImage);
            var stackPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            label = new Label { Content = plugin.Plugin.author, Padding = new Thickness(0) };
            DockPanel.SetDock(label, Dock.Top);
            stackPanel.Children.Add(label);
            label = new Label { Content = "•", Padding = new Thickness(0), Margin = new Thickness(5, 0, 5, 0) };
            DockPanel.SetDock(label, Dock.Top);
            stackPanel.Children.Add(label);
            textBlock = new TextBlock();
            var hyperlink = new Hyperlink(new Run(plugin.Plugin.url));
            hyperlink.SetResourceReference(TextElement.ForegroundProperty, "Home.Info");
            try
            {
                hyperlink.NavigateUri = new Uri(plugin.Plugin.url);
                hyperlink.RequestNavigate += Hyperlink_RequestNavigate;
            }
            catch { }

            textBlock.Inlines.Add(hyperlink);
            stackPanel.Children.Add(textBlock);
            stackPanelBase.Children.Add(stackPanel);
            dockPanelBase.Children.Add(stackPanelBase);

            borderBase.Child = dockPanelBase;
            StackPanel_PluginList.Children.Add(borderBase);
        }

        private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to open link: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void ImportPlugin_Click(object sender, RoutedEventArgs e)
        {
            // If a server is installing or import => return
            if (progressbar_InstallProgress.IsIndeterminate || progressbar_ImportProgress.IsIndeterminate)
            {
                MessageBox.Show($"{AppInfo.ShortName} is installing or importing a server. Try again when it has finished.", "Please wait", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string pluginsDir = ServerPath.GetPlugins();

            System.Windows.Forms.OpenFileDialog ofd = new System.Windows.Forms.OpenFileDialog();
            ofd.Filter = "zip files (*.zip)|*.zip";
            ofd.InitialDirectory = pluginsDir;

            DialogResult dr = ofd.ShowDialog();
            if (dr == System.Windows.Forms.DialogResult.OK)
            {
                Button_ImportPlugin.IsEnabled = false;
                ProgressRing_LoadPlugins.Visibility = Visibility.Visible;
                Label_PluginInstalled.Content = "-";
                Label_PluginLoaded.Content = "-";
                Label_PluginFailed.Content = "-";
                StackPanel_PluginList.Children.Clear();

                try
                {
                    int files = PluginPackage.Unpack(ofd.FileName, pluginsDir);
                    if (files == 0)
                    {
                        MessageBox.Show("This ZIP file contains no WindowsGSM plugin. A plugin is a folder whose name ends in .cs.", "Import failed", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"The plugin could not be imported.\n\nDetails: {ex.Message}", "Import failed", MessageBoxButton.OK, MessageBoxImage.Error);
                }

                await Task.Delay(500);
                await LoadPlugins();
                LoadServerTable();

                Button_ImportPlugin.IsEnabled = true;
                ProgressRing_LoadPlugins.Visibility = Visibility.Collapsed;
            }
        }

        private async void RefreshPlugins_Click(object sender, RoutedEventArgs e)
        {
            // If a server is installing or import => return
            if (progressbar_InstallProgress.IsIndeterminate || progressbar_ImportProgress.IsIndeterminate)
            {
                MessageBox.Show($"{AppInfo.ShortName} is installing or importing a server. Try again when it has finished.", "Please wait", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            Button_RefreshPlugins.IsEnabled = false;
            ProgressRing_LoadPlugins.Visibility = Visibility.Visible;
            Label_PluginInstalled.Content = "-";
            Label_PluginLoaded.Content = "-";
            Label_PluginFailed.Content = "-";
            StackPanel_PluginList.Children.Clear();

            await Task.Delay(500);
            await LoadPlugins();
            LoadServerTable();

            Button_RefreshPlugins.IsEnabled = true;
            ProgressRing_LoadPlugins.Visibility = Visibility.Collapsed;
        }

        // Running tasks keep the row of their server, so reloading the list must not replace it
        private readonly Dictionary<string, ServerTable> _rows = new Dictionary<string, ServerTable>();

        public void LoadServerTable()
        {
            var selectedrow = (ServerTable)ServerGrid.SelectedItem;
            ServerGrid.Items.Clear();

            //Add server to datagrid
            for (int i = 1; i <= MAX_SERVER; i++)
            {
                string serverid_path = Path.Combine(WGSM_PATH, "servers", i.ToString());
                if (!Directory.Exists(serverid_path)) { continue; }

                string configpath = ServerPath.GetServersConfigs(i.ToString(), "WindowsGSM.cfg");
                if (!File.Exists(configpath)) { continue; }

                var serverConfig = new ServerConfig(i.ToString());

                //If Game server not exist return
                if (GameServer.Data.Class.Get(serverConfig.ServerGame, pluginList: PluginsList) == null) { continue; }

                string status;
                switch (GetServerMetadata(i).ServerStatus)
                {
                    case ServerStatus.Started: status = GetServerMetadata(i).NotResponding ? "Not responding" : "Started"; break;
                    case ServerStatus.Starting: status = "Starting"; break;
                    case ServerStatus.Stopped: status = GetServerMetadata(i).Crashed ? "Crashed" : "Stopped"; break;
                    case ServerStatus.Stopping: status = "Stopping"; break;
                    case ServerStatus.Restarted: status = "Restarted"; break;
                    case ServerStatus.Restarting: status = "Restarting"; break;
                    case ServerStatus.Updated: status = "Updated"; break;
                    case ServerStatus.Updating: status = "Updating"; break;
                    case ServerStatus.Backuped: status = "Backed up"; break;
                    case ServerStatus.Backuping: status = "Backing up"; break;
                    case ServerStatus.Restored: status = "Restored"; break;
                    case ServerStatus.Restoring: status = "Restoring"; break;
                    case ServerStatus.Deleting: status = "Deleting"; break;
                    default:
                        {
                            _serverMetadata[i].ServerStatus = ServerStatus.Stopped;
                            status = "Stopped";
                            break;
                        }
                }

                try
                {
                    string icon = GameServer.Data.Icon.ResourceManager.GetString(GameServer.Data.BuiltInServers.GetName(serverConfig.ServerGame));
                    if (icon == null)
                    {
                        PluginsList.ForEach(delegate (PluginMetadata plugin)
                        {
                            if (plugin.FullName == serverConfig.ServerGame && plugin.IsLoaded)
                            {
                                icon = plugin.GameImage == PluginManagement.DefaultPluginImage
                                    ? plugin.GameImage.Replace("pack://application:,,,", "/WindowsGSM;component")
                                    : plugin.GameImage;
                            }
                        });
                    }
                    if (icon == null)
                    {
                        icon = PluginManagement.DefaultPluginImage.Replace("pack://application:,,,", "/WindowsGSM;component");
                    }

                    string serverId = i.ToString();
                    string pidString = string.Empty;

                    try
                    {
                        pidString = Process.GetProcessById(ServerCache.GetPID(serverId)).Id.ToString();
                    }
                    catch { }

                    if (!_rows.TryGetValue(serverId, out ServerTable server) || server.Game != serverConfig.ServerGame)
                    {
                        server = new ServerTable { ID = serverId, Game = serverConfig.ServerGame };
                        _rows[serverId] = server;
                    }

                    server.PID = pidString;
                    server.Icon = icon;
                    server.Status = status;
                    server.Name = serverConfig.ServerName;
                    server.IP = serverConfig.ServerIP;
                    server.Port = serverConfig.ServerPort;
                    server.QueryPort = serverConfig.ServerQueryPort;
                    server.Defaultmap = serverConfig.ServerMap;
                    if (GetServerMetadata(i).ServerStatus != ServerStatus.Started || string.IsNullOrEmpty(server.Maxplayers) || !server.Maxplayers.Contains('/'))
                    {
                        server.Maxplayers = serverConfig.ServerMaxPlayer;
                    }

                    SaveServerConfigToServerMetadata(i, serverConfig);
                    ServerGrid.Items.Add(server);

                    if (selectedrow != null)
                    {
                        if (selectedrow.ID == server.ID)
                        {
                            ServerGrid.SelectedItem = server;
                        }
                    }
                }
                catch
                {
                    // ignore
                }
            }

            grid_action.Visibility = (ServerGrid.Items.Count != 0) ? Visibility.Visible : Visibility.Hidden;
            label_select.Visibility = grid_action.Visibility == Visibility.Hidden ? Visibility.Visible : Visibility.Hidden;
            RefreshSummary();
        }

        private void SaveServerConfigToServerMetadata(object serverId, ServerConfig serverConfig)
        {
            int i = int.Parse(serverId.ToString());

            // Basic Game Server Settings
            _serverMetadata[i].AutoRestart = serverConfig.AutoRestart;
            _serverMetadata[i].AutoStart = serverConfig.AutoStart;
            _serverMetadata[i].AutoUpdate = serverConfig.AutoUpdate;
            _serverMetadata[i].UpdateOnStart = serverConfig.UpdateOnStart;
            _serverMetadata[i].BackupOnStart = serverConfig.BackupOnStart;
            _serverMetadata[i].RestartOnHang = serverConfig.RestartOnHang;
            _serverMetadata[i].WarnPlayers = serverConfig.WarnPlayers;
            _serverMetadata[i].WarnMinutes = PlayerWarning.GetMinutes(serverConfig.WarnMinutes);
            _serverMetadata[i].WarnCommand = serverConfig.WarnCommand;
            _serverMetadata[i].AutoFirewall = serverConfig.AutoFirewall;

            // Discord Alert Settings
            _serverMetadata[i].DiscordAlert = serverConfig.DiscordAlert;
            _serverMetadata[i].DiscordMessage = serverConfig.DiscordMessage;
            _serverMetadata[i].DiscordWebhook = serverConfig.DiscordWebhook;
            _serverMetadata[i].AutoRestartAlert = serverConfig.AutoRestartAlert;
            _serverMetadata[i].AutoStartAlert = serverConfig.AutoStartAlert;
            _serverMetadata[i].AutoUpdateAlert = serverConfig.AutoUpdateAlert;
            _serverMetadata[i].AutoIpUpdateAlert = serverConfig.AutoIpUpdate;
            _serverMetadata[i].SkipUserSetup = serverConfig.SkipUserSetup;
            _serverMetadata[i].RestartCrontabAlert = serverConfig.RestartCrontabAlert;
            _serverMetadata[i].CrashAlert = serverConfig.CrashAlert;
            _serverMetadata[i].SendJoinCodeAlert = serverConfig.SendJoinCodeAlert;

            // Restart Crontab Settings
            _serverMetadata[i].RestartCrontab = serverConfig.RestartCrontab;
            _serverMetadata[i].CrontabFormat = serverConfig.CrontabFormat;

            // Game Server Start Priority and Affinity
            _serverMetadata[i].CPUPriority = serverConfig.CPUPriority;
            _serverMetadata[i].CPUAffinity = serverConfig.CPUAffinity;

            _serverMetadata[i].EmbedConsole = serverConfig.EmbedConsole;
            _serverMetadata[i].ShowConsole = serverConfig.ShowConsole;
            _serverMetadata[i].AutoScroll = serverConfig.AutoScroll;
        }

        private async void AutoStartServer()
        {
            foreach (ServerTable server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                int serverId = int.Parse(server.ID);

                if (GetServerMetadata(serverId).AutoStart && GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped)
                {
                    await GameServer_Start(server, " | Auto start");

                    if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                    {
                        if (GetServerMetadata(serverId).DiscordAlert && GetServerMetadata(serverId).AutoStartAlert)
                        {
                            var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
                            await webhook.Send(server.ID, server.Game, "Started | Auto start", server.Name, server.IP, server.Port);
                            GetServerMetadata(serverId).LatestAlert = GetServerMetadata(serverId).ServerStatus;
                        }
                    }
                }
            }
        }


        private async Task SendCurrentPublicIPs()
        {
            // Only ask ipinfo.io when a server uses the alert
            if (!_serverMetadata.Values.Any(m => m.DiscordAlert && m.AutoIpUpdateAlert)) { return; }

            string currentPublicIp = await Task.Run(() => GetPublicIP());
            if (string.IsNullOrWhiteSpace(currentPublicIp)) { return; }

            foreach (ServerTable server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                try
                {
                    int serverId = int.Parse(server.ID);
                    Process p = GetServerMetadata(server.ID).Process;
                    if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started || GetServerMetadata(server.ID).ServerStatus == ServerStatus.Starting)
                    {

                        if (GetServerMetadata(serverId).DiscordAlert && GetServerMetadata(server.ID).AutoIpUpdateAlert)
                        {
                            if (_serverMetadata[serverId].CurrentPublicIp == string.Empty || _serverMetadata[serverId].CurrentPublicIp != currentPublicIp)
                            {
                                var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
                                await webhook.Send(server.ID, server.Game, "Current public IP", server.Name, currentPublicIp, server.Port);
                                _serverMetadata[serverId].CurrentPublicIp = currentPublicIp;
                            }
                        }
                    }
                }
                catch (Exception) { }
            }
        }

        private async void StartServerTableRefresh()
        {
            while (true)
            {
                await Task.Delay(60 * 1000);
                RefreshSortedList();
            }
        }

        private ConsoleView _consoleView;

        private async void StartConsoleRefresh()
        {
            _consoleView = new ConsoleView(console);
            for (int pass = 0; ; pass++)
            {
                await Task.Delay(100);
                var row = (ServerTable)ServerGrid.SelectedItem;
                if (row != null)
                {
                    var metadata = GetServerMetadata(int.Parse(row.ID));
                    _consoleView.Show(metadata.ServerConsole.Lines, metadata.AutoScroll);
                }
                RefreshConsoleHint();

                // Once a second: how the lines of each game are sorted, and the numbers in the list and above the console
                if (pass % 10 != 0) { continue; }

                // The list shows the errors that are news: the ones that came since the console of that server was last on screen.
                // A window that is minimized or hidden shows no console, so nothing counts as seen then.
                bool looking = console.IsVisible && WindowState != WindowState.Minimized;
                foreach (ServerTable server in ServerGrid.Items.Cast<ServerTable>())
                {
                    ConsoleLines lines = GetServerMetadata(server.ID).ServerConsole.Lines;
                    lines.Rules = ConsoleRules.For(server.Game);
                    if (looking && ReferenceEquals(server, row)) { lines.Seen(); }
                    server.Errors = lines.NewErrors;
                }

                ConsoleLines shown = row == null ? null : GetServerMetadata(row.ID).ServerConsole.Lines;
                textBlock_ConsoleErrors.Text = ServerTable.ErrorCount(shown?.Errors ?? 0);
                textBlock_ConsoleWarnings.Text = ServerTable.ErrorCount(shown?.Warnings ?? 0);
            }
        }

        private void ConsoleFilter_Checked(object sender, RoutedEventArgs e)
        {
            // The first button is checked while the window is still being built
            if (_consoleView == null) { return; }

            _consoleView.Filter = ReferenceEquals(sender, filter_ConsoleErrors) ? ConsoleKind.Error
                : ReferenceEquals(sender, filter_ConsoleWarnings) ? ConsoleKind.Warning
                : ReferenceEquals(sender, filter_ConsoleNetwork) ? ConsoleKind.Network
                : ReferenceEquals(sender, filter_ConsolePlayers) ? ConsoleKind.Player
                : ConsoleKind.Other;
        }

        private void Textbox_ConsoleSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_consoleView != null) { _consoleView.Search = textbox_ConsoleSearch.Text; }
            if (button_ConsoleSearchClear != null) { button_ConsoleSearchClear.Visibility = textbox_ConsoleSearch.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        private void Textbox_ConsoleSearch_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Escape || textbox_ConsoleSearch.Text.Length == 0) { return; }

            textbox_ConsoleSearch.Clear();
            e.Handled = true;
        }

        private void Button_ConsoleSearchClear_Click(object sender, RoutedEventArgs e)
        {
            textbox_ConsoleSearch.Clear();
            textbox_ConsoleSearch.Focus();
        }

        private async void StartDashBoardRefresh()
        {
            var system = new SystemMetrics();
            try
            {
                // Get CPU info and Set
                await Task.Run(() => system.GetCPUStaticInfo());
                dashboard_cpu_type.Content = system.CPUType;

                // Get RAM info and Set
                await Task.Run(() => system.GetRAMStaticInfo());
                dashboard_ram_type.Content = system.RAMType;

                // Get Disk info and Set
                await Task.Run(() => system.GetDiskStaticInfo());
                dashboard_disk_name.Content = $"({system.DiskName})";
                dashboard_disk_type.Content = system.DiskType;
            }
            catch (Exception e)
            {
                Log("0", $"Failed to refresh the dashboard: {e.Message}");
            }

            string lastError = null;
            while (true)
            {
                try
                {
                    dashboard_cpu_bar.Value = await Task.Run(() => system.GetCPUUsage());
                    dashboard_cpu_bar.Value = (dashboard_cpu_bar.Value > 100.0) ? 100.0 : dashboard_cpu_bar.Value;
                    dashboard_cpu_usage.Content = $"{dashboard_cpu_bar.Value}%";

                    dashboard_ram_bar.Value = await Task.Run(() => system.GetRAMUsage());
                    dashboard_ram_bar.Value = (dashboard_ram_bar.Value > 100.0) ? 100.0 : dashboard_ram_bar.Value;
                    dashboard_ram_usage.Content = $"{string.Format("{0:0.00}", dashboard_ram_bar.Value)}%";
                    dashboard_ram_ratio.Content = SystemMetrics.GetMemoryRatioString(dashboard_ram_bar.Value, system.RAMTotalSize);

                    dashboard_disk_bar.Value = await Task.Run(() => system.GetDiskUsage());
                    dashboard_disk_bar.Value = (dashboard_disk_bar.Value > 100.0) ? 100.0 : dashboard_disk_bar.Value;
                    dashboard_disk_usage.Content = $"{string.Format("{0:0.00}", dashboard_disk_bar.Value)}%";
                    dashboard_disk_ratio.Content = SystemMetrics.GetDiskRatioString(dashboard_disk_bar.Value, system.DiskTotalSize);

                    dashboard_servers_bar.Value = ServerGrid.Items.Count * 100.0 / MAX_SERVER;
                    dashboard_servers_bar.Value = (dashboard_servers_bar.Value > 100.0) ? 100.0 : dashboard_servers_bar.Value;
                    dashboard_servers_usage.Content = $"{string.Format("{0:0.00}", dashboard_servers_bar.Value)}%";
                    dashboard_servers_ratio.Content = $"{ServerGrid.Items.Count}/{MAX_SERVER}";

                    int startedCount = GetStartedServerCount();
                    dashboard_started_bar.Value = ServerGrid.Items.Count == 0 ? 0 : startedCount * 100.0 / ServerGrid.Items.Count;
                    dashboard_started_bar.Value = (dashboard_started_bar.Value > 100.0) ? 100.0 : dashboard_started_bar.Value;
                    dashboard_started_usage.Content = $"{string.Format("{0:0.00}", dashboard_started_bar.Value)}%";
                    dashboard_started_ratio.Content = $"{startedCount}/{ServerGrid.Items.Count}";

                    dashboard_players_count.Content = GetActivePlayers().ToString();

                    foreach (ServerTable server in ServerGrid.Items.Cast<ServerTable>().ToList())
                    {
                        var serverMetadata = GetServerMetadata(server.ID);
                        if (serverMetadata.ServerStatus == ServerStatus.Started && !ServerStop.HasExited(serverMetadata.Process))
                        {
                            try
                            {
                                var uptime = DateTime.Now - serverMetadata.Process.StartTime;
                                server.Uptime = DisplayText.Uptime(uptime);
                            }
                            catch
                            {
                                server.Uptime = "N/A";
                            }
                        }
                        else
                        {
                            server.Uptime = string.Empty;
                        }
                    }
                    RefreshSortedList();
                    RefreshSummary();
                    RefreshConsoleHint();

                    Refresh_DashBoard_LiveChart();
                    lastError = null;
                }
                catch (Exception e)
                {
                    // Try again in a second, but write the same error only once
                    if (e.Message != lastError) { Log("0", $"Failed to refresh the dashboard: {e.Message}"); }
                    lastError = e.Message;
                }

                await Task.Delay(1000);
            }
        }

        public int GetStartedServerCount()
        {
            return ServerGrid.Items.Cast<ServerTable>().Where(s => IsRunning(s)).Count();
        }

        public int GetActivePlayers()
        {
            return ServerGrid.Items.Cast<ServerTable>().Where(s => s.Maxplayers != null && s.Maxplayers.Contains('/')).Sum(s => int.TryParse(s.Maxplayers.Split('/')[0], out int count) ? count : 0);
        }

        private void Refresh_DashBoard_LiveChart()
        {
            // List<(ServerType, PlayerCount)> Example: ("Ricochet Dedicated Server", 0)
            List<(string, int)> typePlayers = ServerGrid.Items.Cast<ServerTable>()
                .Where(s => s.Status == "Started" && s.Maxplayers != null && s.Maxplayers.Contains("/"))
                .Select(s => (type: s.Game, players: int.TryParse(s.Maxplayers.Split('/')[0], out int count) ? count : 0))
                .GroupBy(s => s.type)
                .Select(s => (type: s.Key, players: s.Sum(p => p.players)))
                .ToList();

            // Ajust the maxvalue of axis Y base on PlayerCount
            if (typePlayers.Count > 0)
            {
                int maxValue = typePlayers.Select(s => s.Item2).Max() + 5;
                livechart_players_axisY.MaxValue = (maxValue > 10) ? maxValue : 10;
            }

            // Update the column data if updated, if ServerType doesn't exist remove
            for (int i = 0; i < livechart_players.Series.Count; i++)
            {
                if (typePlayers.Select(t => t.Item1).Contains(livechart_players.Series[i].Title))
                {
                    int currentPlayers = typePlayers.Where(t => t.Item1 == livechart_players.Series[i].Title).Select(t => t.Item2).FirstOrDefault();
                    if (((ChartValues<int>)livechart_players.Series[i].Values)[0] != currentPlayers)
                    {
                        livechart_players.Series[i].Values[0] = currentPlayers;
                    }

                    typePlayers.Remove((livechart_players.Series[i].Title, currentPlayers));
                }
                else
                {
                    livechart_players.Series.RemoveAt(i--);
                }
            }

            // Add ServerType Series if not exist
            foreach (var item in typePlayers)
            {
                livechart_players.Series.Add(new ColumnSeries
                {
                    Title = item.Item1,
                    Values = new ChartValues<int> { item.Item2 }
                });
            }
        }

        // Colors of the main view (Themes/Home.xaml), checked for contrast in both themes
        private void ApplyHomeColors(bool dark)
        {
            void Set(string name, string darkColor, string lightColor)
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? darkColor : lightColor));
                brush.Freeze();
                Resources["Home." + name] = brush;
            }

            Set("Muted", "#A0A0A6", "#5F5F66");
            Set("Faint", "#8E8E94", "#6E6E76");
            Set("Line", "#3F3F44", "#DCDCE1");
            Set("Splitter", "#55555A", "#C9C9CF");
            Set("ButtonFill", "#3A3A3E", "#F6F6F8");
            Set("ButtonBorder", "#55555A", "#BFBFC6");
            Set("Danger", "#FF8F8F", "#B3261E");
            Set("DangerBorder", "#A3393C", "#D98A86");
            Set("CrashRow", "#4A2224", "#FBE0DE");
            Set("On", "#4CC778", "#1F9D55");
            Set("Warn", "#F0A83A", "#C77700");
            Set("Info", "#4AA8E8", "#1F7FC4");
            Set("Bad", "#F0504A", "#D0342C");
            Set("Off", "#6A6A70", "#A0A0A6");
            Set("OffSelected", "#D0D4D8", "#5F5F66");
        }

        private void ApplyAppName()
        {
            menuItem_About.Header = $"About {AppInfo.Name}";
        }

        // Statistics are gone from this version. Older versions and the original use the same settings
        // and send when the value is missing, so it is set to off instead of being deleted.
        private static void RemoveOldReporting()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.SendStatistics, "False");
                key?.DeleteValue("ClientID", false);
            }

            // Older versions post this file to a Discord channel on their next start.
            // The same crash is also in logs\CRASH_<date>.log, which stays.
            try
            {
                File.Delete(Path.Combine(WGSM_PATH, "logs", "latest_crash_wgsm_temp.log"));
            }
            catch (Exception e)
            {
                Debug.WriteLine(e);
            }
        }

        private void DataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ServerGrid.SelectedIndex != -1)
            {
                DataGrid_RefreshElements();
            }
        }

        private void DataGrid_RefreshElements()
        {
            var row = (ServerTable)ServerGrid.SelectedItem;

            if (row != null)
            {
#if DEBUG
                Console.WriteLine("Datagrid Changed");
#endif
                if (GetServerMetadata(row.ID).ServerStatus == ServerStatus.Stopped)
                {
                    button_Start.IsEnabled = true;
                    button_Stop.IsEnabled = false;
                    button_Restart.IsEnabled = false;
                    button_Console.IsEnabled = false;
                    button_Update.IsEnabled = true;
                    button_Backup.IsEnabled = true;

                    textbox_servercommand.IsEnabled = false;
                    button_servercommand.IsEnabled = false;
                }
                else if (GetServerMetadata(row.ID).ServerStatus == ServerStatus.Started)
                {
                    button_Start.IsEnabled = false;
                    button_Stop.IsEnabled = true;
                    button_Restart.IsEnabled = true;
                    Process p = GetServerMetadata(row.ID).Process;
                    try
                    {
                        button_Console.IsEnabled = (p == null || p.HasExited) ? false : !(p.StartInfo.CreateNoWindow || p.StartInfo.RedirectStandardOutput);
                    }
                    catch (Exception)
                    {
                        button_Console.IsEnabled = false;
                    }
                    button_Update.IsEnabled = false;
                    button_Backup.IsEnabled = false;

                    textbox_servercommand.IsEnabled = true;
                    button_servercommand.IsEnabled = true;
                }
                else
                {
                    button_Start.IsEnabled = false;
                    button_Stop.IsEnabled = false;
                    button_Restart.IsEnabled = false;
                    button_Console.IsEnabled = false;
                    button_Update.IsEnabled = false;
                    button_Backup.IsEnabled = false;

                    textbox_servercommand.IsEnabled = false;
                    button_servercommand.IsEnabled = false;
                }

                switch (GetServerMetadata(row.ID).ServerStatus)
                {
                    case ServerStatus.Restarting:
                    case ServerStatus.Restarted:
                    case ServerStatus.Started:
                    case ServerStatus.Starting:
                    case ServerStatus.Stopping:
                        button_Kill.IsEnabled = true;
                        break;
                    default: button_Kill.IsEnabled = false; break;
                }

                button_ManageAddons.IsEnabled = ServerAddon.IsGameSupportManageAddons(row.Game);
                if (GetServerMetadata(row.ID).ServerStatus == ServerStatus.Deleting || GetServerMetadata(row.ID).ServerStatus == ServerStatus.Restoring)
                {
                    button_ManageAddons.IsEnabled = false;
                }

                comboBox_ProcessPriority.SelectedIndex = Functions.CPU.Priority.GetPriorityInteger(GetServerMetadata(row.ID).CPUPriority);

                textBox_SetAffinity.Text = Functions.CPU.Affinity.GetAffinityValidatedString(GetServerMetadata(row.ID).CPUAffinity);
                string affinity = new string(textBox_SetAffinity.Text.Reverse().ToArray());
                for (int i = 0; i < _checkBoxes.Count; i++)
                {
                    _checkBoxes[i].IsChecked = affinity[i] == '1';
                }

                textBlock_ServerName.Text = row.Name;
                textBlock_ServerInfo.Text = $"{DisplayText.Game(row.Game)}, server {row.ID}";
                textBlock_ConsoleServer.Text = textBlock_ServerInfo.Text;

                var gameServer = GameServer.Data.Class.Get(row.Game, pluginList: PluginsList);
                _selectedTakesCommands = GameServer.Data.Class.SupportsConsoleInput(gameServer);
                if (!_selectedTakesCommands)
                {
                    textbox_servercommand.IsEnabled = false;
                    button_servercommand.IsEnabled = false;
                }
                bool allowsEmbedConsole = gameServer != null && gameServer.AllowsEmbedConsole; // null while its plugin is missing
                switch_embedconsole.IsEnabled = allowsEmbedConsole;
                switch_embedconsole.IsOn = allowsEmbedConsole && GetServerMetadata(row.ID).EmbedConsole;
                Button_AutoScroll.Content = GetServerMetadata(row.ID).AutoScroll ? "Auto scroll: on" : "Auto scroll: off";

                switch_autorestart.IsOn = GetServerMetadata(row.ID).AutoRestart;
                switch_restartcrontab.IsOn = GetServerMetadata(row.ID).RestartCrontab;
                switch_autostart.IsOn = GetServerMetadata(row.ID).AutoStart;
                switch_autoupdate.IsOn = GetServerMetadata(row.ID).AutoUpdate;
                switch_updateonstart.IsOn = GetServerMetadata(row.ID).UpdateOnStart;
                switch_backuponstart.IsOn = GetServerMetadata(row.ID).BackupOnStart;
                switch_restartonhang.IsEnabled = CanDetectHang(gameServer);
                switch_restartonhang.OnContent = switch_restartonhang.OffContent = switch_restartonhang.IsEnabled
                    ? "No answer for 5 minutes"
                    : "WindowsGSM can't check this game";
                switch_restartonhang.IsOn = switch_restartonhang.IsEnabled && GetServerMetadata(row.ID).RestartOnHang;
                string warnObstacle = WarnPlayersObstacle(GetServerMetadata(row.ID), (object)gameServer);
                switch_warnplayers.IsEnabled = warnObstacle == null;
                switch_warnplayers.OnContent = switch_warnplayers.OffContent = warnObstacle ?? PlayerWarning.Describe(GetServerMetadata(row.ID).WarnMinutes);
                switch_warnplayers.IsOn = switch_warnplayers.IsEnabled && GetServerMetadata(row.ID).WarnPlayers;
                switch_autofirewall.IsOn = GetServerMetadata(row.ID).AutoFirewall;
                switch_autofirewall.IsEnabled = GetServerMetadata(row.ID).FirewallLock.CurrentCount != 0
                    && GetServerMetadata(row.ID).ServerStatus != ServerStatus.Deleting
                    && GetServerMetadata(row.ID).ServerStatus != ServerStatus.Restoring;
                switch_discordalert.IsOn = GetServerMetadata(row.ID).DiscordAlert;
                button_discordtest.IsEnabled = switch_discordalert.IsOn;

                RefreshSchedule(GetServerMetadata(row.ID).CrontabFormat);
                RefreshConsoleHint();

                MahAppSwitch_AutoStartAlert.IsOn = GetServerMetadata(row.ID).AutoStartAlert;
                MahAppSwitch_AutoRestartAlert.IsOn = GetServerMetadata(row.ID).AutoRestartAlert;
                MahAppSwitch_AutoUpdateAlert.IsOn = GetServerMetadata(row.ID).AutoUpdateAlert;
                MahAppSwitch_RestartCrontabAlert.IsOn = GetServerMetadata(row.ID).RestartCrontabAlert;
                MahAppSwitch_CrashAlert.IsOn = GetServerMetadata(row.ID).CrashAlert;
                MahAppSwitch_SendJoinCodes.IsOn = GetServerMetadata(row.ID).SendJoinCodeAlert;
                MahAppSwitch_AutoIpUpdate.IsOn = GetServerMetadata(row.ID).AutoIpUpdateAlert;
                MahAppSwitch_SkipUserSetup.IsOn = GetServerMetadata(row.ID).SkipUserSetup;
            }
        }

        private void Install_Click(object sender, RoutedEventArgs e)
        {
            if (ServerGrid.Items.Count >= MAX_SERVER)
            {
                System.Media.SystemSounds.Beep.Play();
                return;
            }

            MahAppFlyout_InstallGameServer.IsOpen = true;

            if (!progressbar_InstallProgress.IsIndeterminate)
            {
                textbox_InstallServerName.IsEnabled = true;
                comboBox_InstallGameServer.IsEnabled = true;
                progressbar_InstallProgress.IsIndeterminate = false;
                textblock_InstallProgress.Text = string.Empty;
                button_Install.IsEnabled = true;

                ComboBox_InstallGameServer_SelectionChanged(sender, null);

                var newServerConfig = GetFreeServer(log: false) ?? new ServerConfig(null);
                textbox_InstallServerName.Text = $"{AppInfo.ShortName} - Server #{newServerConfig.ServerID}";
            }
        }

        // Never takes an ID under which files or backups of an earlier server are left
        private ServerConfig GetFreeServer(bool log = true)
        {
            int id = ServerIds.FindFree(WGSM_PATH, MAX_SERVER, (skipped, use) =>
            {
                if (!log) { return; }
                Log(skipped.ToString(), use == ServerIds.Use.HoldsBackups
                    ? $"[NOTICE] The folder backups\\{skipped} still holds backups of a server that is no longer in the list. A new server does not get this ID, so those backups stay as they are. {AppInfo.ShortName} uses the next free ID."
                    : $"[NOTICE] The folder servers\\{skipped} holds files but no WindowsGSM.cfg, so it is not in the list. {AppInfo.ShortName} leaves it as it is and uses the next free ID.");
            });

            return id == 0 ? null : new ServerConfig(id.ToString());
        }

        private const int INSTALL_ATTEMPTS = 3;

        private async void Button_Install_Click(object sender, RoutedEventArgs e)
        {
            if (Installer != null)
            {
                if (!Installer.HasExited) { Installer.Kill(); }
                Installer = null;
            }

            var selectedgame = (Images.Row)comboBox_InstallGameServer.SelectedItem;
            if (string.IsNullOrWhiteSpace(textbox_InstallServerName.Text) || selectedgame == null) { return; }

            ServerConfig newServerConfig = GetFreeServer();
            if (newServerConfig == null) { return; }

            string installPath = ServerPath.GetServersServerFiles(newServerConfig.ServerID);
            Directory.CreateDirectory(installPath);

            //Installation start
            textbox_InstallServerName.IsEnabled = false;
            comboBox_InstallGameServer.IsEnabled = false;
            progressbar_InstallProgress.IsIndeterminate = true;
            textblock_InstallProgress.Text = "Installing";
            button_Install.IsEnabled = false;
            textbox_InstallLog.Text = string.Empty;

            string servername = textbox_InstallServerName.Text;
            string servergame = selectedgame.Name;

            newServerConfig.CreateServerDirectory();

            dynamic gameServer = GameServer.Data.Class.Get(servergame, newServerConfig, PluginsList);
            string installError = null, installerError = null;
            for (int attempt = 1; ; attempt++)
            {
                bool missingConfiguration = false;
                installError = null;
                try
                {
                    Installer = await gameServer.Install();

                    // Why no installer was started. The check for the files below puts its own message in its place.
                    if (Installer == null) { try { installerError = gameServer.Error; } catch (Exception) { } }
                }
                catch (Exception ex)
                {
                    installError = ex.Message;
                }

                if (Installer != null)
                {
                    //Wait installer exit. Example: steamcmd.exe
                    await Task.Run(() =>
                    {
                        Process installer = Installer;
                        if (!installer.StartInfo.RedirectStandardOutput)
                        {
                            installer.WaitForExit();
                            return;
                        }

                        var reader = installer.StandardOutput;
                        string nextLine;
                        while ((nextLine = reader.ReadLine()) != null)
                        {
                            if (nextLine.Contains("Logging in user "))
                            {
                                nextLine += Environment.NewLine + "Enter your Steam Guard code below and click Send code.";
                            }

                            // Right after it has updated itself, SteamCMD may also report success without having loaded a single file
                            if (nextLine.Contains("(Missing configuration)") || nextLine.Contains("Update complete, launching")) { missingConfiguration = true; }

                            System.Windows.Application.Current.Dispatcher.Invoke(() =>
                            {
                                textbox_InstallLog.AppendText(nextLine + Environment.NewLine);
                                textbox_InstallLog.ScrollToEnd();
                            });
                        }

                        installer.WaitForExit();
                    });
                }

                // SteamCMD answers "Missing configuration", or loads nothing, when Steam has not sent it the details of the game yet,
                // mostly on its first run right after it has updated itself. Asking again is the way out.
                if (!missingConfiguration || attempt >= INSTALL_ATTEMPTS || installError != null || gameServer.IsInstallValid()) { break; }

                textbox_InstallLog.AppendText($"{Environment.NewLine}Steam has not sent the details of this game yet. That happens when SteamCMD has just updated itself. Trying again ({attempt + 1} of {INSTALL_ATTEMPTS}).{Environment.NewLine}{Environment.NewLine}");
                textbox_InstallLog.ScrollToEnd();
                await Task.Delay(5000);
            }

            if (installError == null && gameServer.IsInstallValid())
            {
                // Create WindowsGSM.cfg
                newServerConfig.SetData(servergame, servername, gameServer);
                newServerConfig.CreateWindowsGSMConfig();

                // Create WindowsGSM.cfg and game server config
                try
                {
                    gameServer = GameServer.Data.Class.Get(servergame, newServerConfig, PluginsList);
                    gameServer.CreateServerCFG();
                }
                catch
                {
                    // ignore
                }

                LoadServerTable();
                Log(newServerConfig.ServerID, "Install: Success");

                MahAppFlyout_InstallGameServer.IsOpen = false;
                textbox_InstallServerName.IsEnabled = true;
                comboBox_InstallGameServer.IsEnabled = true;
                progressbar_InstallProgress.IsIndeterminate = false;
            }
            else
            {
                textbox_InstallServerName.IsEnabled = true;
                comboBox_InstallGameServer.IsEnabled = true;
                progressbar_InstallProgress.IsIndeterminate = false;
                textblock_InstallProgress.Text = "Install";
                button_Install.IsEnabled = true;

                if (Installer != null && Installer.ExitCode == 0 && installError == null)
                {
                    // SteamCMD also reports success when Steam has no files for a game. Risk of Rain 2 is such a case since its files were taken down.
                    textblock_InstallProgress.Text = "Install failed. Steam sent no server files.";
                    textbox_InstallLog.AppendText($"{Environment.NewLine}SteamCMD reported success, but the program file of the server is not there. Steam sent no files for this game. Some servers are only offered to a Steam account that owns the game, and some are no longer offered at all.{Environment.NewLine}");
                }
                else if (Installer != null)
                {
                    textblock_InstallProgress.Text = "Install failed. Exit code: " + Installer.ExitCode;
                }
                else
                {
                    textblock_InstallProgress.Text = $"Install failed. {installError ?? (string.IsNullOrWhiteSpace(installerError) ? gameServer.Error : installerError)}";
                }
            }
        }

        private void ComboBox_InstallGameServer_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Set the elements visibility of Install Server Flyout
            var selectedgame = (Images.Row)comboBox_InstallGameServer.SelectedItem;
            button_InstallSetAccount.IsEnabled = false;
            textBox_InstallToken.Visibility = Visibility.Hidden;
            button_InstallSendToken.Visibility = Visibility.Hidden;
            if (selectedgame == null) { return; }

            try
            {
                dynamic gameServer = GameServer.Data.Class.Get(selectedgame.Name, pluginList: PluginsList);
                if (!gameServer.loginAnonymous)
                {
                    button_InstallSetAccount.IsEnabled = true;
                    textBox_InstallToken.Visibility = Visibility.Visible;
                    button_InstallSendToken.Visibility = Visibility.Visible;
                }
            }
            catch
            {
                // ignore
            }
        }

        private void Button_SetAccount_Click(object sender, RoutedEventArgs e)
        {
            var steamCMD = new Installer.SteamCMD();
            steamCMD.CreateUserDataTxtIfNotExist();

            string userDataPath = ServerPath.GetBin("steamcmd", "userData.txt");
            if (File.Exists(userDataPath))
            {
                Process.Start("notepad", userDataPath);
            }
        }

        private void Button_SendToken_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!ServerStop.HasExited(Installer)) { Installer.StandardInput.WriteLine(textBox_InstallToken.Text); }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                // The installer has just closed
            }

            textBox_InstallToken.Text = string.Empty;
        }

        private void Import_Click(object sender, RoutedEventArgs e)
        {
            if (ServerGrid.Items.Count >= MAX_SERVER)
            {
                System.Media.SystemSounds.Beep.Play();
                return;
            }

            MahAppFlyout_ImportGameServer.IsOpen = true;

            if (!progressbar_ImportProgress.IsIndeterminate)
            {
                textbox_ImportServerName.IsEnabled = true;
                comboBox_ImportGameServer.IsEnabled = true;
                progressbar_ImportProgress.IsIndeterminate = false;
                textblock_ImportProgress.Text = string.Empty;
                button_Import.Content = "Import";

                var newServerConfig = GetFreeServer(log: false) ?? new ServerConfig(null);
                textbox_ImportServerName.Text = $"{AppInfo.ShortName} - Server #{newServerConfig.ServerID}";
            }
        }

        private async void Button_Import_Click(object sender, RoutedEventArgs e)
        {
            if (progressbar_ImportProgress.IsIndeterminate) { return; }

            var selectedgame = (Images.Row)comboBox_ImportGameServer.SelectedItem;
            label_ServerDirWarn.Content = Directory.Exists(textbox_ServerDir.Text) ? string.Empty : "This folder does not exist";
            if (string.IsNullOrWhiteSpace(textbox_ImportServerName.Text) || selectedgame == null) { return; }

            string servername = textbox_ImportServerName.Text;
            string servergame = selectedgame.Name;

            ServerConfig newServerConfig = GetFreeServer();
            if (newServerConfig == null) { return; }

            dynamic gameServer = GameServer.Data.Class.Get(servergame, newServerConfig, PluginsList);

            if (!gameServer.IsImportValid(textbox_ServerDir.Text))
            {
                label_ServerDirWarn.Content = gameServer.Error;
                return;
            }

            string importPath = ServerPath.GetServersServerFiles(newServerConfig.ServerID);

            //Import start
            textbox_ImportServerName.IsEnabled = false;
            comboBox_ImportGameServer.IsEnabled = false;
            textbox_ServerDir.IsEnabled = false;
            button_Browse.IsEnabled = false;
            progressbar_ImportProgress.IsIndeterminate = true;
            textblock_ImportProgress.Text = "Importing";

            string sourcePath = textbox_ServerDir.Text;
            string importLog = await Task.Run(() =>
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(sourcePath, importPath);

                    // Scary error while moving the directory, some files may lost - Risky
                    //Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(sourcePath, importPath);

                    // This doesn't work on cross drive - Not working on cross drive
                    //Directory.Move(sourcePath, importPath);

                    return null;
                }
                catch (Exception ex)
                {
                    // Only the unfinished copy, the folder was empty before
                    try { Directory.Delete(importPath, true); } catch (Exception) { }
                    return ex.Message;
                }
            });

            if (importLog != null)
            {
                textbox_ImportServerName.IsEnabled = true;
                comboBox_ImportGameServer.IsEnabled = true;
                textbox_ServerDir.IsEnabled = true;
                button_Browse.IsEnabled = true;
                progressbar_ImportProgress.IsIndeterminate = false;
                textblock_ImportProgress.Text = "Import failed";
                MessageBox.Show($"The folder could not be copied.\n\nFrom: {textbox_ServerDir.Text}\nTo: {importPath}\n\nYou can install a new server and copy the old files into it by hand.\n\nDetails: {importLog}", "Import failed", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Create WindowsGSM.cfg
            newServerConfig.SetData(servergame, servername, gameServer);

            // Keep what the server has set in its own files. The first start would write the values of a new server over them.
            var usedPorts = new HashSet<int>();
            foreach (ServerTable row in ServerGrid.Items)
            {
                if (int.TryParse(row.Port, out int usedPort)) { usedPorts.Add(usedPort); }
                if (int.TryParse(row.QueryPort, out int usedQueryPort)) { usedPorts.Add(usedQueryPort); }
            }

            var imported = ImportedSettings.Combine(ImportedSettings.Get((object)gameServer, importPath), new ImportedSettings.Result
            {
                Name = newServerConfig.ServerName,
                Port = newServerConfig.ServerPort,
                QueryPort = newServerConfig.ServerQueryPort,
                MaxPlayers = newServerConfig.ServerMaxPlayer,
                Map = newServerConfig.ServerMap
            }, !servername.StartsWith($"{AppInfo.ShortName} - Server #", StringComparison.Ordinal), usedPorts);
            newServerConfig.ServerName = imported.Name;
            newServerConfig.ServerPort = imported.Port;
            newServerConfig.ServerQueryPort = imported.QueryPort;
            newServerConfig.ServerMaxPlayer = imported.MaxPlayers;
            newServerConfig.ServerMap = imported.Map;
            newServerConfig.CreateWindowsGSMConfig();

            LoadServerTable();
            Log(newServerConfig.ServerID, "Import: Success");
            foreach (string note in imported.Notes) { Log(newServerConfig.ServerID, "Import: " + note); }

            MahAppFlyout_ImportGameServer.IsOpen = false;
            textbox_ImportServerName.IsEnabled = true;
            comboBox_ImportGameServer.IsEnabled = true;
            textbox_ServerDir.IsEnabled = true;
            button_Browse.IsEnabled = true;
            progressbar_ImportProgress.IsIndeterminate = false;
            textblock_ImportProgress.Text = string.Empty;
        }

        private void Button_Browse_Click(object sender, RoutedEventArgs e)
        {
            FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
            folderBrowserDialog.ShowDialog();

            if (!string.IsNullOrWhiteSpace(folderBrowserDialog.SelectedPath))
            {
                textbox_ServerDir.Text = folderBrowserDialog.SelectedPath;
            }
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Delete server", $"Delete {server.Name}?\nIts files are deleted for good.", "Delete", "Cancel", true)) { return; }
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            await GameServer_Delete(server);
        }

        private async void Button_DiscordEdit_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            string webhookUrl = ServerConfig.GetSetting(server.ID, Functions.ServerConfig.SettingName.DiscordWebhook);

            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Save",
                DefaultText = webhookUrl
            };

            webhookUrl = await this.ShowInputAsync("Discord webhook", "Paste the webhook URL. In Discord you find it in the channel settings under Integrations.", settings);
            if (webhookUrl == null) { return; } //If pressed cancel

            _serverMetadata[int.Parse(server.ID)].DiscordWebhook = webhookUrl;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.DiscordWebhook, webhookUrl);
        }

        private async void Button_DiscordSetMessage_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            var message = ServerConfig.GetSetting(server.ID, ServerConfig.SettingName.DiscordMessage);

            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Save",
                DefaultText = message
            };

            message = await this.ShowInputAsync("Alert message", "This text is sent with every alert.\n\nTo ping someone, write their Discord user ID like this:\n<@348921660361146380>", settings);
            if (message == null) { return; } //If pressed cancel

            _serverMetadata[int.Parse(server.ID)].DiscordMessage = message;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.DiscordMessage, message);
        }

        private async void Button_DiscordWebhookTest_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            int serverId = int.Parse(server.ID);
            if (!GetServerMetadata(serverId).DiscordAlert) { return; }

            var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
            await webhook.Send(server.ID, server.Game, "Test alert", server.Name, server.IP, server.Port);
        }

        private void Button_ServerCommand_Click(object sender, RoutedEventArgs e)
        {
            string command = textbox_servercommand.Text;
            textbox_servercommand.Text = string.Empty;

            if (string.IsNullOrWhiteSpace(command)) { return; }

            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            SendCommandAsync(server, command);
        }

        private void Textbox_ServerCommand_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (textbox_servercommand.Text.Length != 0)
                {
                    GetServerMetadata(0).ServerConsole.Add(textbox_servercommand.Text);
                }

                Button_ServerCommand_Click(this, new RoutedEventArgs());
            }
        }

        private void Textbox_ServerCommand_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.IsDown && e.Key == Key.Up)
            {
                e.Handled = true;
                textbox_servercommand.Text = GetServerMetadata(0).ServerConsole.GetPreviousCommand();
            }
            else if (e.IsDown && e.Key == Key.Down)
            {
                e.Handled = true;
                textbox_servercommand.Text = GetServerMetadata(0).ServerConsole.GetNextCommand();
            }
        }

        #region Actions - Button Click
        private void Actions_Crash_Click(object sender, RoutedEventArgs e)
        {
            int test = 0;
            _ = 0 / test; // Crash
        }

        private async void Actions_Start_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            // Reload WindowsGSM.cfg on start
            SaveServerConfigToServerMetadata(server.ID, new ServerConfig(server.ID));

            await GameServer_Start(server);
        }

        private async void Actions_Stop_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            await GameServer_Stop(server);
        }

        private async void Actions_Restart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            await GameServer_Restart(server);
        }

        private async void Actions_Kill_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            switch (GetServerMetadata(server.ID).ServerStatus)
            {
                case ServerStatus.Restarting:
                case ServerStatus.Restarted:
                case ServerStatus.Started:
                case ServerStatus.Starting:
                case ServerStatus.Stopping:
                    // While the server saves and closes, the running stop or restart finishes by itself after the kill
                    Process stopping = GetServerMetadata(server.ID).StoppingProcess;
                    if (stopping != null)
                    {
                        Log(server.ID, "Action: Kill process");
                        _serverMetadata[int.Parse(server.ID)].StoppingProcess = null;
                        ServerStop.Kill(stopping);
                        break;
                    }

                    Process p = GetServerMetadata(server.ID).Process;
                    if (!ServerStop.HasExited(p))
                    {
                        Log(server.ID, "Action: Kill process");
                        ServerStop.Kill(p);

                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                        Log(server.ID, "Server: Killed");
                        SetServerStatus(server, "Stopped");
                        _serverMetadata[int.Parse(server.ID)].Process = null;
                    }

                    break;
            }
        }

        private void Actions_ToggleConsole_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            Process p = GetServerMetadata(server.ID).Process;
            if (p == null) { return; }

            //If console is useless, return
            //if (p.StartInfo.RedirectStandardOutput) { return; }
            _serverMetadata[int.Parse(server.ID)].ShowConsole = !_serverMetadata[int.Parse(server.ID)].ShowConsole;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ShowConsole, GetServerMetadata(server.ID).ShowConsole ? "1" : "0");

            WindowShowStyle style = _serverMetadata[int.Parse(server.ID)].ShowConsole ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide;
            IntPtr hWnd = GetServerMetadata(server.ID).MainWindow;

            //ShowWindow(hWnd, ShowWindow(hWnd, WindowShowStyle.Hide) ? WindowShowStyle.Hide : WindowShowStyle.ShowNormal);
            ShowWindow(hWnd, WindowShowStyle.Hide);
            Thread.Sleep(500);
            ShowWindow(hWnd, style);
        }

        private async void Actions_StartAllServers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped)
                {
                    await GameServer_Start(server);
                }
            }
        }

        private async void Actions_StartServersWithAutoStartEnabled_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped && GetServerMetadata(server.ID).AutoStart)
                {
                    await GameServer_Start(server);
                }
            }
        }

        private async void Actions_StopAllServers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    await GameServer_Stop(server);
                }
            }
        }

        private async void Actions_RestartAllServers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    await GameServer_Restart(server);
                }
            }
        }

        private async void Actions_Update_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Update", $"Update {server.Name} now?", "Update", "Cancel")) { return; }

            await GameServer_Update(server);
        }

        private async void Actions_UpdateValidate_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Check and repair files", $"Check all files of {server.Name} and repair them? This can take a while.", "Check and repair", "Cancel")) { return; }

            await GameServer_Update(server, validate: true);
        }

        private async void Actions_Backup_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Backup", $"Back up {server.Name} now?", "Back up", "Cancel")) { return; }

            await GameServer_Backup(server);
        }

        private async void Actions_RestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            listbox_RestoreBackup.Items.Clear();
            try
            {
                ServerBackup.GetBackups(new BackupConfig(server.ID).BackupLocation, server.ID).ForEach(backup => listbox_RestoreBackup.Items.Add(backup.Name));
            }
            catch (Exception ex)
            {
                Log(server.ID, "[ERROR] " + ex.Message);
            }

            if (listbox_RestoreBackup.Items.Count > 0)
            {
                listbox_RestoreBackup.SelectedIndex = 0;
            }

            label_RestoreBackupServerName.Content = server.Name;
            MahAppFlyout_RestoreBackup.IsOpen = true;
        }

        private async void Button_RestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (listbox_RestoreBackup.SelectedIndex >= 0)
            {
                string backup = listbox_RestoreBackup.SelectedItem.ToString();
                if (!await Ask("Restore backup", $"Restore this backup?\n\n{backup}\n\nThe files and folders of {server.Name} that are in this backup are replaced with their state from the backup. Files created or changed after the backup are lost.", "Restore", "Cancel", true)) { return; }
                if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

                MahAppFlyout_RestoreBackup.IsOpen = false;
                await GameServer_RestoreBackup(server, backup);
            }
        }

        private void Actions_ManageAddons_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            ListBox_ManageAddons_Refresh();
            ToggleMahappFlyout(MahAppFlyout_ManageAddons);
        }
        #endregion

        private void ListBox_ManageAddonsLeft_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (listBox_ManageAddonsLeft.SelectedItem != null)
            {
                var server = (ServerTable)ServerGrid.SelectedItem;
                if (server == null) { return; }

                string item = listBox_ManageAddonsLeft.SelectedItem.ToString();
                listBox_ManageAddonsLeft.Items.Remove(listBox_ManageAddonsLeft.Items[listBox_ManageAddonsLeft.SelectedIndex]);
                listBox_ManageAddonsRight.Items.Add(item);
                var serverAddon = new ServerAddon(server.ID, server.Game);
                serverAddon.AddToRight(listBox_ManageAddonsRight.Items.OfType<string>().ToList(), item);

                ListBox_ManageAddons_Refresh();

                foreach (var selected in listBox_ManageAddonsRight.Items)
                {
                    if (selected.ToString() == item)
                    {
                        listBox_ManageAddonsRight.SelectedItem = selected;
                    }
                }
            }
        }

        private void ListBox_ManageAddonsRight_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (listBox_ManageAddonsRight.SelectedItem != null)
            {
                var server = (ServerTable)ServerGrid.SelectedItem;
                if (server == null) { return; }

                string item = listBox_ManageAddonsRight.SelectedItem.ToString();
                listBox_ManageAddonsRight.Items.Remove(listBox_ManageAddonsRight.Items[listBox_ManageAddonsRight.SelectedIndex]);
                listBox_ManageAddonsLeft.Items.Add(item);
                var serverAddon = new ServerAddon(server.ID, server.Game);
                serverAddon.AddToLeft(listBox_ManageAddonsRight.Items.OfType<string>().ToList(), item);

                ListBox_ManageAddons_Refresh();

                foreach (var selected in listBox_ManageAddonsLeft.Items)
                {
                    if (selected.ToString() == item)
                    {
                        listBox_ManageAddonsLeft.SelectedItem = selected;
                    }
                }
            }
        }

        private void ListBox_ManageAddons_Refresh()
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            var serverAddon = new ServerAddon(server.ID, server.Game);
            label_ManageAddonsName.Content = server.Name;
            label_ManageAddonsGame.Content = server.Game;
            label_ManageAddonsType.Content = serverAddon.GetModsName();

            listBox_ManageAddonsLeft.Items.Clear();
            foreach (string item in serverAddon.GetLeftListBox())
            {
                listBox_ManageAddonsLeft.Items.Add(item);
            }

            listBox_ManageAddonsRight.Items.Clear();
            foreach (string item in serverAddon.GetRightListBox())
            {
                listBox_ManageAddonsRight.Items.Add(item);
            }
        }

        // Made by PapaGordon: finds the server window, then keeps it in line with Toggle Console.
        // SRCDS shows its console again shortly after start, so hiding it once is not enough.
        private static async Task RegisterNativeWindow(Process process, string serverId, string title)
        {
            // A server whose output WindowsGSM shows itself may still open a console, as Unreal Engine servers do with -log.
            // That window stays hidden, but has to be known: it is where the stop goes.
            bool embedded = process.StartInfo.RedirectStandardOutput;
            if (process.StartInfo.CreateNoWindow && !embedded) return;
            int id = int.Parse(serverId);
            try
            {
                IntPtr window = IntPtr.Zero;
                for (int attempt = 0; !process.HasExited; attempt++)
                {
                    // Stop once the server was stopped or replaced by a restart.
                    if (!_serverMetadata.TryGetValue(id, out var metadata) || metadata.Process != process) return;
                    // Follow a handle that a game module (DayZ, Arma 3) found on its own.
                    if (metadata.MainWindow != IntPtr.Zero && metadata.MainWindow != window && IsWindow(metadata.MainWindow)) window = metadata.MainWindow;
                    if (window == IntPtr.Zero || !IsWindow(window))
                    {
                        // Give up searching after 15 seconds, like before.
                        if (window == IntPtr.Zero && attempt >= 60) return;
                        process.Refresh();
                        window = metadata.MainWindow != IntPtr.Zero && IsWindow(metadata.MainWindow) ? metadata.MainWindow : process.MainWindowHandle;
                        if (window != IntPtr.Zero)
                        {
                            metadata.MainWindow = window;
                            ServerStop.RememberWindow(process, window);
                            ServerCache.SaveWindowsIntPtr(serverId, window);
                            SetWindowText(window, title);
                            ShowWindow(window, metadata.ShowConsole && !embedded ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
                        }
                    }
                    else if (IsWindowVisible(window) != (metadata.ShowConsole && !embedded))
                    {
                        ShowWindow(window, metadata.ShowConsole && !embedded ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
                    }
                    await Task.Delay(250);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        public async Task<dynamic> Server_BeginStart(ServerTable server)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);
            if (gameServer == null)
            {
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + $"The plugin for {server.Game} is missing or failed to load. Check it under Plugins.");
                SetServerStatus(server, "Stopped");
                return null;
            }

            //End All Running Process
            await EndAllRunningProcess(server.ID);
            await Task.Delay(500);

            if (!await UpdateServerFirewall(server, (string)gameServer.StartPath)
                && !GetServerMetadata(server.ID).AutoFirewall)
            {
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                Log(server.ID, "Server: Failed to start | Automatic firewall rule could not be removed");
                SetServerStatus(server, "Stopped");
                return null;
            }

            _serverMetadata[int.Parse(server.ID)].MainWindow = IntPtr.Zero;
            ServerCache.SaveWindowsIntPtr(server.ID, IntPtr.Zero);
            // A game that does not offer its console inside WindowsGSM runs in its own window, whatever an older setting says
            gameServer.AllowsEmbedConsole = gameServer.AllowsEmbedConsole && GetServerMetadata(server.ID).EmbedConsole;
            Process p = null;
            string startError = null;
            try
            {
                using (await ServerStop.BeginStartAsync())
                {
                    p = await gameServer.Start();
                }
            }
            catch (Exception e)
            {
                startError = e.Message;
            }

            //Failed to start
            if (p == null)
            {
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] " + (startError ?? (string)gameServer.Error));
                SetServerStatus(server, "Stopped");

                return null;
            }

            _serverMetadata[int.Parse(server.ID)].Process = p;
            _serverMetadata[int.Parse(server.ID)].PickedUp = false;
            _serverMetadata[int.Parse(server.ID)].ExitCodeUnknown = false;
            // The start of the process itself: a log the server creates in its first moments is then never older than its start
            _serverMetadata[int.Parse(server.ID)].StartedAt = GetStartTime(p) ?? DateTime.UtcNow;
            p.Exited += (sender, e) => OnGameServerExited(server, p);

            var task = RegisterNativeWindow(p, server.ID, server.Name);

            //An error may occur on ShowWindow if not adding this
            if (ServerStop.HasExited(p))
            {
                _serverMetadata[int.Parse(server.ID)].Process = null;

                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR] Exit Code: " + p.ExitCode.ToString());
                if (CrashGuard.Explain(p.ExitCode) != null) { Log(server.ID, CrashGuard.Explain(p.ExitCode)); }
                SetServerStatus(server, "Stopped");

                return null;
            }

            // Set Priority
            try
            {
                Functions.CPU.Priority.SetProcessWithPriority(p, Functions.CPU.Priority.GetPriorityInteger(GetServerMetadata(server.ID).CPUPriority));
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The priority could not be set. ({e.Message})");
            }

            // Set Affinity
            try
            {
                p.ProcessorAffinity = Functions.CPU.Affinity.GetAffinityIntPtr(GetServerMetadata(server.ID).CPUAffinity);
            }
            catch (Exception e)
            {
                Log(server.ID, $"[NOTICE] The CPU cores could not be set. ({e.Message})");
            }

            // Save Cache
            ServerCache.SavePID(server.ID, p.Id);
            try
            {
                ServerCache.SaveProcessName(server.ID, p.ProcessName);

                SetWindowText(p.MainWindowHandle, server.Name);

                // A console that a server opens next to the output WindowsGSM shows stays hidden
                bool show = _serverMetadata[int.Parse(server.ID)].ShowConsole && !p.StartInfo.RedirectStandardOutput;
                ShowWindow(p.MainWindowHandle, show ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide);
            }
            catch (InvalidOperationException)
            {
                // The server has already closed again, see NoticeEarlyExit
            }

            StartAutoUpdateCheck(server);

            StartRestartCrontabCheck(server);

            StartQuery(server);

            return gameServer;
        }

        /// <summary>A server that closes again while it is still "Starting" has to be noticed after it was set to "Started".</summary>
        public void NoticeEarlyExit(ServerTable server)
        {
            Process p = GetServerMetadata(server.ID).Process;
            if (p != null && ServerStop.HasExited(p)) { OnGameServerExited(server, p); }
        }

        private bool InvariantTryParse(string input, out double value)
        {
            return double.TryParse(input.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private static DateTime? GetStartTime(Process p)
        {
            try { return p.StartTime.ToUniversalTime(); }
            catch { return null; }
        }

        private void ReportCrash(int serverId)
        {
            var metadata = GetServerMetadata(serverId);
            metadata.CrashGuard.ReportCrash(DateTime.UtcNow - metadata.StartedAt);
        }

        /// <summary>
        /// Most games get their stop command typed into their console window, and Windows only finds visible windows.
        /// When WindowsGSM was restarted while the console was hidden, the command went nowhere and the server was ended
        /// after its time limit. Minimized is visible enough.
        /// </summary>
        private static void MakeWindowFindable(Process p, IntPtr window)
        {
            try
            {
                if (p.HasExited || p.MainWindowHandle != IntPtr.Zero) { return; }
                if (window == IntPtr.Zero || !IsWindow(window)) { return; }

                // The stored handle could belong to another program by now
                GetWindowThreadProcessId(window, out uint owner);
                if (owner != (uint)p.Id) { return; }

                ShowWindow(window, WindowShowStyle.ShowMinNoActivate);
                p.Refresh();
                _ = p.MainWindowHandle; // Looks for the window now and keeps the result
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        /// <param name="afterHang">The server hangs. That counts like a crash, so the row of crashes goes on.</param>
        public async Task<bool> Server_BeginStop(ServerTable server, Process p, bool afterHang = false)
        {
            int serverId = int.Parse(server.ID);
            if (!afterHang) { _serverMetadata[serverId].CrashGuard.Reset(); }
            _serverMetadata[serverId].Process = null;
            _serverMetadata[serverId].StoppingProcess = p;
            MakeWindowFindable(p, _serverMetadata[serverId].MainWindow);

            // Pass the server's config: the game classes need it to find their log and RCON settings
            var serverConfig = new ServerConfig(server.ID);
            object gameServer = GameServer.Data.Class.Get(server.Game, serverConfig, PluginsList);
            int seconds = ServerStop.GetSeconds(serverConfig.StopTimeout, gameServer);
            bool timedOut = false, leftOpen = false;
            var watch = Stopwatch.StartNew();
            DateTime stopRequested = DateTime.UtcNow;

            try
            {
                Task stop;
                try
                {
                    stop = ((dynamic)gameServer).Stop(p);
                }
                catch (Exception)
                {
                    stop = Task.Run(() => ServerStop.RequestOrKill(p)); //no stop function most likely, try windows graceful shutdown
                }

                bool noticeSent = false;
                long stopSentAt = -1;
                while (!ServerStop.HasExited(p))
                {
                    if (stop.IsFaulted)
                    {
                        // Most likely a server that WindowsGSM picked up while it was running: its console can't be used
                        stop = Task.Run(() => ServerStop.RequestOrKill(p));
                    }

                    if (stop.IsCompleted && stopSentAt < 0)
                    {
                        stopSentAt = watch.ElapsedMilliseconds;
                    }

                    if (!noticeSent && watch.ElapsedMilliseconds > 15000)
                    {
                        Log(server.ID, string.Format(STOP_WAITING_TEXT, seconds));
                        noticeSent = true;
                    }

                    // The server says in its log that it is done, but its program stays open. Seen with Outlaws of the Old West.
                    if (stopSentAt >= 0 && watch.ElapsedMilliseconds - stopSentAt >= 5000 && ServerStop.SaysItHasShutDown(gameServer, stopRequested))
                    {
                        leftOpen = true;
                        break;
                    }

                    // A save that takes long must not use up the time for closing
                    bool limitReached = stopSentAt >= 0 && watch.ElapsedMilliseconds >= Math.Max(seconds * 1000L, stopSentAt + ServerStop.MinimumAfterStopMs);

                    // A plugin whose stop function never returns must not block the server forever
                    if (limitReached || watch.ElapsedMilliseconds >= seconds * 1000L + ServerStop.HangingStopMs)
                    {
                        timedOut = true;
                        break;
                    }

                    await Task.Delay(500);
                }

                // The stop routine may still be attached to the server's console
                await Task.WhenAny(stop, Task.Delay(5000));
            }
            finally
            {
                // Save Cache
                ServerCache.SavePID(server.ID, -1);
                ServerCache.SaveProcessName(server.ID, string.Empty);
                ServerCache.SaveWindowsIntPtr(server.ID, (IntPtr)0);
            }

            if (timedOut || leftOpen)
            {
                ServerStop.Kill(p);
            }

            bool killedByUser = _serverMetadata[serverId].StoppingProcess == null;
            _serverMetadata[serverId].StoppingProcess = null;

            if (killedByUser)
            {
                return false;
            }

            if (leftOpen)
            {
                Log(server.ID, STOP_LEFT_OPEN_TEXT);
                return true;
            }

            if (timedOut)
            {
                Log(server.ID, string.Format(STOP_TIMEOUT_TEXT, seconds));
                await SendForcedStopAlert(server);
                return false;
            }

            if (ServerStop.WasForced(p, gameServer))
            {
                if (ServerStop.EndsWithoutShutdown(gameServer))
                {
                    Log(server.ID, STOP_ENDED_TEXT);
                    return true;
                }

                Log(server.ID, STOP_KILLED_TEXT);
                return false;
            }

            return true;
        }

        private async Task SendForcedStopAlert(ServerTable server)
        {
            var metadata = GetServerMetadata(server.ID);
            if (!metadata.DiscordAlert || !metadata.CrashAlert) { return; }

            var webhook = new DiscordWebhook(metadata.DiscordWebhook, metadata.DiscordMessage, metadata.SkipUserSetup);
            await webhook.Send(server.ID, server.Game, DiscordWebhook.FORCED_STOP_STATUS, server.Name, server.IP, server.Port);
        }

        private async Task<(Process, string, dynamic)> Server_BeginUpdate(ServerTable server, bool silenceCheck, bool forceUpdate, bool validate = false, string custum = null)
        {
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);
            if (gameServer == null) { throw new InvalidOperationException($"The plugin for {server.Game} is missing or failed to load. Check it under Plugins."); }

            string localVersion = gameServer.GetLocalBuild();
            if (string.IsNullOrWhiteSpace(localVersion) && !silenceCheck)
            {
                Log(server.ID, $"[NOTICE] {gameServer.Error}");
            }

            string remoteVersion = await gameServer.GetRemoteBuild();
            if (string.IsNullOrWhiteSpace(remoteVersion) && !silenceCheck)
            {
                Log(server.ID, $"[NOTICE] {gameServer.Error}");
            }

            if (!silenceCheck)
            {
                Log(server.ID, $"Checking: Version ({localVersion}) => ({remoteVersion})");
            }

            if ((!string.IsNullOrWhiteSpace(localVersion) && !string.IsNullOrWhiteSpace(remoteVersion) && localVersion != remoteVersion) || forceUpdate)
            {
                try
                {
                    return (await gameServer.Update(validate, custum), remoteVersion, gameServer);
                }
                catch
                {
                    return (await gameServer.Update(), remoteVersion, gameServer);
                }
            }

            return (null, remoteVersion, gameServer);
        }

        #region Actions - Game Server
        private async Task GameServer_Start(ServerTable server, string notes = "")
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            string error = string.Empty;
            if (!string.IsNullOrWhiteSpace(server.IP) && !IsValidIPAddress(server.IP))
            {
                error += " IP address is not valid.";
            }

            if (!string.IsNullOrWhiteSpace(server.Port) && !IsValidPort(server.Port))
            {
                error += " Port number is not valid.";
            }

            if (error != string.Empty)
            {
                Log(server.ID, "Server: Failed to start");
                Log(server.ID, "[ERROR]" + error);

                return;
            }

            Process p = GetServerMetadata(server.ID).Process;
            if (p != null) { return; }

            _serverMetadata[int.Parse(server.ID)].CrashGuard.Reset();

            if (GetServerMetadata(server.ID).BackupOnStart)
            {
                await GameServer_Backup(server, " | Backup on start");
            }

            if (GetServerMetadata(server.ID).UpdateOnStart)
            {
                await GameServer_Update(server, " | Update on start");
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Starting;

            // The output of the last run stays readable until here
            GetServerMetadata(server.ID).ServerConsole.Clear();
            Log(server.ID, "Action: Start" + notes);
            SetServerStatus(server, "Starting");

            var gameServer = await Server_BeginStart(server);
            if (gameServer == null)
            {
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                Log(server.ID, "Server: Failed to start");
                SetServerStatus(server, "Stopped");
                return;
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Started;
            Log(server.ID, "Server: Started");
            if (!string.IsNullOrWhiteSpace(gameServer.Notice))
            {
                Log(server.ID, "[Notice] " + gameServer.Notice);
            }
            SetServerStatus(server, "Started", ServerCache.GetPID(server.ID).ToString());
            NoticeEarlyExit(server);
        }

        private async Task GameServer_Stop(ServerTable server)
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Started) { return; }

            Process p = GetServerMetadata(server.ID).Process;
            if (p == null) { return; }

            //Begin stop
            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopping;
            Log(server.ID, "Action: Stop");
            SetServerStatus(server, "Stopping");

            await Server_BeginStop(server, p);

            Log(server.ID, "Server: Stopped");
            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
            SetServerStatus(server, "Stopped");
        }

        private async Task GameServer_Restart(ServerTable server, bool afterHang = false)
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Started) { return; }

            Process p = GetServerMetadata(server.ID).Process;
            if (p == null) { return; }

            _serverMetadata[int.Parse(server.ID)].Process = null;

            //Begin Restart
            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Restarting;
            Log(server.ID, "Action: Restart");
            SetServerStatus(server, "Restarting");

            await Server_BeginStop(server, p, afterHang);
            if (!afterHang) { GetServerMetadata(server.ID).ServerConsole.Clear(); }

            await Task.Delay(500);

            if (GetServerMetadata(server.ID).UpdateOnStart)
            {
                //GameServer_Update only runs on a stopped server
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                await GameServer_Update(server, " | Update on start");
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Restarting;
                SetServerStatus(server, "Restarting");
            }

            await Task.Delay(500);

            var gameServer = await Server_BeginStart(server);
            if (gameServer == null)
            {
                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                SetServerStatus(server, afterHang ? "Crashed" : "Stopped");
                return;
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Started;
            Log(server.ID, "Server: Restarted");
            if (!string.IsNullOrWhiteSpace(gameServer.Notice))
            {
                Log(server.ID, "[Notice] " + gameServer.Notice);
            }
            SetServerStatus(server, "Started", ServerCache.GetPID(server.ID).ToString());
            NoticeEarlyExit(server);
        }

        // What an update has to tell the admin, like a file of theirs that it set aside
        private void LogUpdateNotice(string serverId, dynamic gameServer)
        {
            string notice = gameServer.Notice;
            if (string.IsNullOrWhiteSpace(notice)) { return; }
            Log(serverId, "[Notice] " + notice);
            gameServer.Notice = null;
        }

        public async Task<bool> GameServer_Update(ServerTable server, string notes = "", bool validate = false)
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                return false;
            }

            //Begin Update
            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Updating;
            Log(server.ID, validate ? "Action: Check and repair files" : "Action: Update" + notes);
            SetServerStatus(server, "Updating");

            bool updated = false;
            try
            {
                var (p, remoteVersion, gameServer) = await Server_BeginUpdate(server, silenceCheck: validate, forceUpdate: true, validate: validate);

                if (p == null && string.IsNullOrEmpty(gameServer.Error)) // Update success (non-steamcmd server)
                {
                    remoteVersion = ServerUpdateVersion.InstalledOrReported(gameServer, remoteVersion);
                    Log(server.ID, validate ? $"Server: Files checked ({remoteVersion})" : $"Server: Updated ({remoteVersion})");
                    LogUpdateNotice(server.ID, gameServer);
                    updated = true;
                }
                else if (p != null) // p stores process of steamcmd
                {
                    await Task.Run(() => { p.WaitForExit(); });

                    var manifest = SteamAppManifest.For(server.ID, (object)gameServer);
                    if (validate && manifest != null && manifest.RetireIfStuck())
                    {
                        Log(server.ID, "[NOTICE] Steam no longer provides the installed build. Checking all files against the current build.");
                        (p, remoteVersion, gameServer) = await Server_BeginUpdate(server, silenceCheck: true, forceUpdate: true, validate: true);
                        if (p != null) { await Task.Run(() => { p.WaitForExit(); }); }
                        manifest.FinishRepair();
                    }

                    string updateError = p == null ? (string)gameServer.Error : manifest?.GetUpdateError();
                    if (string.IsNullOrEmpty(updateError))
                    {
                        remoteVersion = ServerUpdateVersion.InstalledOrReported(gameServer, remoteVersion);
                        Log(server.ID, validate ? $"Server: Files checked ({remoteVersion})" : $"Server: Updated ({remoteVersion})");
                        updated = true;
                    }
                    else
                    {
                        Log(server.ID, "Server: Failed to update");
                        Log(server.ID, "[ERROR] " + updateError);
                    }
                }
                else
                {
                    Log(server.ID, "Server: Failed to update");
                    Log(server.ID, "[ERROR] " + gameServer.Error);
                }
            }
            catch (Exception e)
            {
                Log(server.ID, "Server: Failed to update");
                Log(server.ID, "[ERROR] " + e.Message);
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
            SetServerStatus(server, "Stopped");

            return updated;
        }

        private async Task<bool> GameServer_Backup(ServerTable server, string notes = "")
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                return false;
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Backuping;
            Log(server.ID, "Action: Backup" + notes);
            SetServerStatus(server, "Backing up");

            ServerBackup.Result result;
            try
            {
                await EndAllRunningProcess(server.ID);
                await Task.Delay(1000);

                var backupConfig = new BackupConfig(server.ID);
                string backupLocation = string.IsNullOrWhiteSpace(backupConfig.BackupLocation) ? ServerPath.GetBackups(server.ID) : backupConfig.BackupLocation;
                string serverFolder = ServerPath.GetServers(server.ID);

                // Saves that the game keeps outside the server folder
                var outside = new List<string>();
                object gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);
                List<string> locations = SaveFolders.Combine(backupConfig.SavesLocations, serverFolder, SaveFolders.Get(gameServer), outside);

                result = await Task.Run(() => ServerBackup.Create(server.ID, serverFolder, backupLocation, locations, backupConfig.MaximumBackups));
                result.Notices.InsertRange(0, outside.Select(folder => $"{server.Game} keeps saves outside the server folder. This folder is in the backup as well, and a restore of this backup replaces it: {folder}"));
            }
            catch (Exception e)
            {
                result = new ServerBackup.Result { Error = e.Message };
            }

            result.Notices.ForEach(notice => Log(server.ID, "[NOTICE] " + notice));
            Log(server.ID, result.Success ? "Server: Backed up" : "Server: Failed to back up");
            if (!result.Success) { Log(server.ID, "[ERROR] " + result.Error); }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
            SetServerStatus(server, "Stopped");
            return result.Success;
        }

        private async Task<bool> GameServer_RestoreBackup(ServerTable server, string backupFile)
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                return false;
            }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Restoring;
            Log(server.ID, "Action: Restore Backup");
            SetServerStatus(server, "Restoring");

            ServerBackup.Result result;
            try
            {
                var backupConfig = new BackupConfig(server.ID);
                string backupLocation = string.IsNullOrWhiteSpace(backupConfig.BackupLocation) ? ServerPath.GetBackups(server.ID) : backupConfig.BackupLocation;
                string serverFolder = ServerPath.GetServers(server.ID);

                // A save folder outside can belong to several servers of the same game. It is not replaced under one that runs.
                List<string> outside = await Task.Run(() => ServerBackup.OutsideTargets(Path.Combine(backupLocation, backupFile), serverFolder));
                var sharedWith = new List<string>();
                foreach (ServerTable other in ServerGrid.Items.Cast<ServerTable>().Where(other => outside.Count > 0 && other.ID != server.ID).ToList())
                {
                    object otherGame = GameServer.Data.Class.Get(other.Game, new ServerConfig(other.ID), PluginsList);
                    string shared = SaveFolders.FirstShared(outside, SaveFolders.Get(otherGame));
                    if (shared == null) { continue; }
                    if (GetServerMetadata(other.ID).ServerStatus != ServerStatus.Stopped)
                    {
                        throw new IOException($"This backup also replaces a folder that server #{other.ID} ({other.Name}) is using right now: {shared}. Stop that server first. Nothing was changed.");
                    }

                    sharedWith.Add($"Server #{other.ID} ({other.Name}) keeps its saves in the same folder, so it now has those from this backup as well: {shared}");
                }

                await EndAllRunningProcess(server.ID);
                await Task.Delay(1000);
                result = await Task.Run(() => ServerBackup.Restore(Path.Combine(backupLocation, backupFile), serverFolder));
                if (result.Success) { result.Notices.AddRange(sharedWith); }
            }
            catch (Exception e)
            {
                result = new ServerBackup.Result { Error = e.Message };
            }

            result.Notices.ForEach(notice => Log(server.ID, "[NOTICE] " + notice));
            Log(server.ID, result.Success ? "Server: Restored" : "Server: Failed to restore backup");
            if (!result.Success) { Log(server.ID, "[ERROR] " + result.Error); }

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
            SetServerStatus(server, "Stopped");
            return result.Success;
        }

        private async Task<bool> GameServer_Delete(ServerTable server)
        {
            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                return false;
            }

            //Begin delete
            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Deleting;
            Log(server.ID, "Action: Delete");
            SetServerStatus(server, "Deleting");

            var portRules = new List<ServerFirewall.PortRule>();
            try
            {
                portRules = ServerFirewall.GetPortRules(new ServerConfig(server.ID), false).ToList();
            }
            catch (Exception ex)
            {
                // A broken config must not keep the server from being deleted
                Log(server.ID, $"[ERROR] {ex.Message}");
            }

            //End All Running Process
            await EndAllRunningProcess(server.ID);
            await Task.Delay(1000);

            string serverPath = ServerPath.GetServers(server.ID);
            string error = await Task.Run(() => DirectoryManagement.DeleteCompletely(serverPath));
            if (Directory.Exists(serverPath))
            {
                Log(server.ID, "Server: Failed to delete");
                Log(server.ID, $"[ERROR] Nothing was deleted, because a program still uses a file or folder of this server. Close it and try again. Details: {error}");

                _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                SetServerStatus(server, "Stopped");
                return false;
            }

            if (error != null) { Log(server.ID, $"[NOTICE] Some files could not be deleted yet. WindowsGSM tries again at its next start. Details: {error}"); }

            //Remove firewall rule
            var firewall = new WindowsFirewall(null, serverPath);
            firewall.RemoveRuleEx();
            foreach (var rule in portRules)
            {
                var portFirewall = new WindowsFirewall(rule.Name, string.Empty);
                if (!await portFirewall.SetPortEnabled(rule, false))
                {
                    Log(server.ID, $"[ERROR] {portFirewall.Error}");
                }
            }

            Log(server.ID, "Server: Deleted");

            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
            SetServerStatus(server, "Stopped");

            // The next server can get the same ID
            _serverMetadata[int.Parse(server.ID)].ServerConsole.Clear();
            _rows.Remove(server.ID);

            LoadServerTable();

            return true;
        }
        #endregion

        private async void OnGameServerExited(ServerTable server, Process exited)
        {
            if (System.Windows.Application.Current == null) { return; }

            // DayZ can return exit code -1 after a clean shutdown too. Its log tells the two apart. The file is read here,
            // before the window is asked to do its part, so a slow disk doesn't hold up the window.
            bool cleanLog = false;
            try
            {
                if (DayZShutdown.AppliesTo(server.Game))
                {
                    DateTime? startedAt = null;
                    bool wasRunning = System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        var metadata = GetServerMetadata(server.ID);
                        startedAt = metadata.StartedAt;
                        return metadata.ServerStatus == ServerStatus.Started && ReferenceEquals(metadata.Process, exited);
                    });
                    if (wasRunning)
                    {
                        cleanLog = DayZShutdown.EndedCleanly(ServerPath.GetServersServerFiles(server.ID), new ServerConfig(server.ID).ServerParam, startedAt);
                    }
                }
            }
            catch (Exception) { /* Without the log the exit code decides, as for every other game */ }

            await System.Windows.Application.Current.Dispatcher.Invoke(async () =>
            {
                int serverId = int.Parse(server.ID);

                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started && ReferenceEquals(GetServerMetadata(server.ID).Process, exited))
                {
                    // A server that shut itself down has not crashed, but is started again like one
                    int? exitCode = GetServerMetadata(serverId).ExitCodeUnknown ? null : ServerStop.GetExitCode(exited);
                    CrashGuard crashGuard = GetServerMetadata(serverId).CrashGuard;
                    TimeSpan? ranFor = DateTime.UtcNow - GetServerMetadata(serverId).StartedAt;
                    bool closedItself = CrashGuard.IsCleanExit(exitCode, ranFor) || (cleanLog && CrashGuard.RanLongEnough(ranFor));
                    if (closedItself) { crashGuard.Reset(); } else { ReportCrash(serverId); }
                    bool gaveUp = GetServerMetadata(serverId).AutoRestart && !crashGuard.MayRestart;
                    bool autoRestart = GetServerMetadata(serverId).AutoRestart && !gaveUp;
                    _serverMetadata[int.Parse(server.ID)].ServerStatus = autoRestart ? ServerStatus.Restarting : ServerStatus.Stopped;
                    if (closedItself)
                    {
                        Log(server.ID, "Server: Closed on its own");
                        Log(server.ID, exitCode != 0
                            ? $"[NOTICE] The server shut itself down{(exitCode.HasValue ? $" (exit code {exitCode})" : string.Empty)}: its log ends with \"{DayZShutdown.Marker}\". DayZ doesn't always return exit code 0 after a shutdown, so WindowsGSM goes by the log. That happens after #shutdown, a mod that restarts the server or a restart schedule. WindowsGSM does not count it as a crash."
                            : "[NOTICE] The server shut itself down (exit code 0). That happens after a shutdown command in the game, a mod that restarts the server or the game's own restart schedule. WindowsGSM does not count it as a crash.");
                    }
                    else
                    {
                        Log(server.ID, exitCode.HasValue ? $"Server: Crashed | Exit code {exitCode}" : "Server: Crashed");
                        if (CrashGuard.Explain(exitCode) != null) { Log(server.ID, CrashGuard.Explain(exitCode)); }
                    }
                    if (gaveUp)
                    {
                        Log(server.ID, $"[NOTICE] The server crashed {crashGuard.Crashes} times in a row and never ran longer than {CrashGuard.ShortRun.TotalMinutes} minutes after a restart. WindowsGSM will not restart it again. Check the game's own log, then start it by hand.");
                    }
                    SetServerStatus(server, autoRestart ? "Restarting" : closedItself ? "Stopped" : "Crashed");

                    if (!closedItself && GetServerMetadata(serverId).DiscordAlert && GetServerMetadata(serverId).CrashAlert)
                    {
                        if (CheckWebhookThreshold(ref GetServerMetadata(serverId).LastCrashAlert) || GetServerMetadata(serverId).LatestAlert != ServerStatus.Crashed || gaveUp)
                        {
                            var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
                            await webhook.Send(server.ID, server.Game, gaveUp ? DiscordWebhook.GAVE_UP_STATUS : "Crashed", server.Name, server.IP, server.Port);
                            GetServerMetadata(serverId).LatestAlert = ServerStatus.Crashed;
                        }
                    }

                    _serverMetadata[int.Parse(server.ID)].Process = null;

                    if (autoRestart)
                    {
                        if (GetServerMetadata(server.ID).BackupOnStart && !crashGuard.MayBackup)
                        {
                            Log(server.ID, "[NOTICE] Backup on start skipped because the server crashed again right after a restart. This keeps your older backups from being replaced.");
                        }
                        else if (GetServerMetadata(server.ID).BackupOnStart)
                        {
                            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                            await GameServer_Backup(server, " | Backup on start");
                        }

                        if (GetServerMetadata(server.ID).UpdateOnStart)
                        {
                            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                            await GameServer_Update(server, " | Update on start");
                        }

                        var gameServer = await Server_BeginStart(server);
                        if (gameServer == null)
                        {
                            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                            SetServerStatus(server, "Crashed");
                            return;
                        }

                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Started;
                        // After a shutdown of its own the reason is that shutdown. "Restart after a crash" would read like a crash that never happened.
                        Log(server.ID, closedItself ? "Server: Started | Closed on its own" : "Server: Started | Restart after a crash");
                        if (!string.IsNullOrWhiteSpace(gameServer.Notice))
                        {
                            Log(server.ID, "[Notice] " + gameServer.Notice);
                        }
                        SetServerStatus(server, "Started", ServerCache.GetPID(server.ID).ToString());
                        NoticeEarlyExit(server);

                        if (GetServerMetadata(serverId).DiscordAlert && GetServerMetadata(serverId).AutoRestartAlert)
                        {
                            //Only send Webhook_Start if there wasn't a retry in the last X min
                            if (CheckWebhookThreshold(ref GetServerMetadata(serverId).LastAutoRestartAlert))
                            {
                                var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
                                await webhook.Send(server.ID, server.Game, closedItself ? "Restarted | Closed on its own" : "Restarted | Restart after a crash", server.Name, server.IP, server.Port);
                                GetServerMetadata(serverId).LatestAlert = GetServerMetadata(serverId).ServerStatus;
                            }
                        }
                    }
                }
            });
        }

        const int UPDATE_INTERVAL_MINUTE = 30;
        const int IP_UPDATE_INTERVAL_MINUTE = 2;
        private async void StartAutpIpUpdate()
        {
            await Task.Delay(30000); //delay initial check so the servers can start
            while (true)
            {
                await SendCurrentPublicIPs();
                await Task.Delay(60000 * IP_UPDATE_INTERVAL_MINUTE);
            }
        }
        private async void StartAutoUpdateCheck(ServerTable server)
        {
            int serverId = int.Parse(server.ID);

            //Save the process of game server
            Process p = GetServerMetadata(server.ID).Process;
            GetServerMetadata(server.ID).UpdateWaiting = false; // A new start looks for itself

            dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);

            if (gameServer == null) { return; }

            string localVersion = null;
            try { localVersion = gameServer.GetLocalBuild(); } catch (Exception) { } // Tried again below

            while (!ServerStop.HasExited(p))
            {
                await Task.Delay(60000 * UPDATE_INTERVAL_MINUTE);

                if (!GetServerMetadata(server.ID).AutoUpdate || GetServerMetadata(server.ID).ServerStatus == ServerStatus.Updating)
                {
                    continue;
                }

                if (ServerStop.HasExited(p)) { break; }

                //Get remote build
                string remoteVersion = null;
                try
                {
                    //Try to get local build again if not found just now
                    if (string.IsNullOrWhiteSpace(localVersion)) { localVersion = gameServer.GetLocalBuild(); }
                    remoteVersion = await gameServer.GetRemoteBuild();
                }
                catch (Exception e)
                {
                    Log(server.ID, $"[NOTICE] {e.Message}");
                }

                //Continue if success to get localVersion and remoteVersion
                if (!string.IsNullOrWhiteSpace(localVersion) && !string.IsNullOrWhiteSpace(remoteVersion))
                {
                    if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Started)
                    {
                        break;
                    }

                    Log(server.ID, $"Checking: Version ({localVersion}) => ({remoteVersion})");

                    if (localVersion != remoteVersion)
                    {
                        if (!await CountDownToRestart(server, p)) { continue; }

                        _serverMetadata[int.Parse(server.ID)].Process = null;

                        //Begin stop
                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopping;
                        SetServerStatus(server, "Stopping");

                        //Stop the server
                        await Server_BeginStop(server, p);

                        if (!ServerStop.HasExited(p))
                        {
                            ServerStop.Kill(p);
                        }

                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Updating;
                        SetServerStatus(server, "Updating");

                        //Update the server
                        string updateError;
                        try
                        {
                            await ServerUpdateVersion.WaitForCompletion((Task)gameServer.Update());
                            updateError = gameServer.Error;
                        }
                        catch (Exception e)
                        {
                            // Whatever went wrong, the server has to come back up
                            updateError = e.Message;
                        }

                        if (string.IsNullOrWhiteSpace(updateError))
                        {
                            updateError = SteamAppManifest.For(server.ID, (object)gameServer)?.GetUpdateError();
                        }

                        if (string.IsNullOrWhiteSpace(updateError))
                        {
                            remoteVersion = ServerUpdateVersion.InstalledOrReported(gameServer, remoteVersion);
                            Log(server.ID, $"Server: Updated ({remoteVersion})");
                            LogUpdateNotice(server.ID, gameServer);

                            if (GetServerMetadata(serverId).DiscordAlert && GetServerMetadata(serverId).AutoUpdateAlert)
                            {
                                var webhook = new DiscordWebhook(GetServerMetadata(serverId).DiscordWebhook, GetServerMetadata(serverId).DiscordMessage, GetServerMetadata(serverId).SkipUserSetup);
                                await webhook.Send(server.ID, server.Game, "Updated | Auto update", server.Name, server.IP, server.Port);
                                GetServerMetadata(serverId).LatestAlert = GetServerMetadata(serverId).ServerStatus;
                            }
                        }
                        else
                        {
                            Log(server.ID, "Server: Failed to update");
                            Log(server.ID, "[ERROR] " + updateError);
                        }

                        //Start the server
                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Starting;
                        SetServerStatus(server, "Starting");

                        var gameServerStart = await Server_BeginStart(server);
                        if (gameServerStart == null)
                        {
                            _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Stopped;
                            SetServerStatus(server, "Stopped");
                            return;
                        }

                        _serverMetadata[int.Parse(server.ID)].ServerStatus = ServerStatus.Started;
                        SetServerStatus(server, "Started", ServerCache.GetPID(server.ID).ToString());
                        NoticeEarlyExit(server);

                        break;
                    }
                }
                else if (string.IsNullOrWhiteSpace(localVersion))
                {
                    Log(server.ID, $"[NOTICE] Failed to get local build.");
                }
                else if (string.IsNullOrWhiteSpace(remoteVersion))
                {
                    Log(server.ID, $"[NOTICE] Failed to get remote build.");
                }
            }
        }

        /// <summary>
        /// Before an update restarts a server: warns the players and waits. An empty server doesn't wait.
        /// False when the restart must not happen any more, because the server or the switch is off by now.
        /// </summary>
        private async Task<bool> CountDownToRestart(ServerTable server, Process p)
        {
            var metadata = GetServerMetadata(server.ID);
            var countdown = new RestartCountdown
            {
                Warns = () => metadata.WarnPlayers,
                Players = () => server.PlayersOnline,
                Running = () => !ServerStop.HasExited(p) && metadata.ServerStatus == ServerStatus.Started,
                AutoUpdate = () => metadata.AutoUpdate,
                Warn = minutes => WarnPlayers(server, minutes),
                PlannedRestart = from => metadata.RestartCrontab && _crontabManagers.TryGetValue(server.ID, out CrontabManager schedule) ? schedule.NextRestart(from) : null,
                Log = text => Log(server.ID, text)
            };

            // The times stay as they were when the countdown began
            RestartCountdown.Result result = await countdown.Run(metadata.WarnMinutes);
            if (result != RestartCountdown.Result.WithPlannedRestart)
            {
                metadata.UpdateWaiting = false;
            }
            else if (!metadata.UpdateWaiting)
            {
                metadata.UpdateWaiting = true;
                Log(server.ID, $"[NOTICE] An update is waiting. The planned restart at {countdown.PlannedAt.Value.ToString("HH:mm", CultureInfo.InvariantCulture)} installs it, so the players are warned once and see one restart.");
            }

            return result == RestartCountdown.Result.Restart;
        }

        /// <summary>Why Warn players can't be used for a server, as the line under the switch. Null when it can.</summary>
        private static string WarnPlayersObstacle(ServerMetadata metadata, object gameServer)
        {
            // RCON differs from game to game, so only a game that brings its own way counts
            if (!GameServer.Data.Class.SupportsConsoleInput(gameServer) && !HasOwnRcon(gameServer)) { return "This game takes no commands"; }

            return PlayerWarning.GetTemplate(metadata.WarnCommand, gameServer).Length == 0 ? "Set a command in Edit config" : null;
        }

        private static bool HasOwnRcon(object gameServer)
        {
            return gameServer?.GetType().GetMethod("SendRcon", new[] { typeof(string) }) != null;
        }

        /// <summary>Writes the warning into the game's chat. False when WindowsGSM has no way to do that.</summary>
        public async Task<bool> WarnPlayers(ServerTable server, int minutes)
        {
            var config = new ServerConfig(server.ID);
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, config, PluginsList);
            string template = PlayerWarning.GetTemplate(config.WarnCommand, (object)gameServer);
            if (template.Length == 0)
            {
                Log(server.ID, "[NOTICE] The players could not be warned. No command is set for this game, see \"Warning command\" in Edit config.");
                return false;
            }

            string command = PlayerWarning.Format(template, config.WarnText, minutes);
            var (sent, answer) = await SendToConsoleOrRcon(server, command, (object)gameServer);
            if (sent)
            {
                Log(server.ID, string.IsNullOrWhiteSpace(answer) ? $"Players warned: {command}" : $"Players warned: {command} | Server answered: {answer.Trim()}");
            }
            else if (!string.IsNullOrWhiteSpace(answer))
            {
                Log(server.ID, $"[NOTICE] The players could not be warned. The server answered: {answer.Trim()}");
            }
            else
            {
                Log(server.ID, HasOwnRcon((object)gameServer)
                    ? "[NOTICE] The players could not be warned. WindowsGSM has no console for this server and RCON didn't answer."
                    : "[NOTICE] The players could not be warned. WindowsGSM has no console for this server.");
            }

            return sent;
        }

        // The schedule of each running server, so an update can see a planned restart coming
        private readonly Dictionary<string, CrontabManager> _crontabManagers = new Dictionary<string, CrontabManager>();

        private async void StartRestartCrontabCheck(ServerTable server)
        {
            var crontabManager = new CrontabManager(this, server, GetServerMetadata(server.ID).Process);
            _crontabManagers[server.ID] = crontabManager;

            try
            {
                await crontabManager.MainLoop();
            }
            finally
            {
                if (_crontabManagers.TryGetValue(server.ID, out CrontabManager current) && current == crontabManager) { _crontabManagers.Remove(server.ID); }
            }
        }

        // Some games decide their query port themselves, whatever Edit config says
        private string QueryPortInUse(ServerTable server)
        {
            try
            {
                object withSettings = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);
                return QueryPorts.InUse(withSettings, server.QueryPort);
            }
            catch (Exception)
            {
                return server.QueryPort;
            }
        }

        private async void StartQuery(ServerTable server)
        {
            if (string.IsNullOrWhiteSpace(server.IP)) { return; }

            // Check the server support Query Method
            dynamic gameServer = GameServer.Data.Class.Get(server.Game, pluginList: PluginsList);
            if (gameServer == null) { return; }
            if (gameServer.QueryMethod == null) { return; }

            // Save the process of game server
            Process p = GetServerMetadata(server.ID).Process;
            var hangWatch = new HangWatch();

            // Changes in Edit config only apply after a restart, so keep asking the address this start uses
            //map "bind to all" ip to localhost
            string ip = server.IP.Contains("0.0.0.0") ? "127.0.0.1" : server.IP;
            string portString = (gameServer.QueryMethod is EOS) ? server.Port : QueryPortInUse(server);

            // Query server every 5 seconds
            while (!ServerStop.HasExited(p))
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped)
                {
                    break;
                }

                dynamic query = gameServer.QueryMethod;

                if (!IsValidIPAddress(ip) || !IsValidPort(portString))
                {
                    await Task.Delay(5000);
                    continue;
                }

                bool answered = false;
                try
                {
                    query.SetAddressPort(ip, int.Parse(portString));

                    string players = await query.GetPlayersAndMaxPlayers();
                    answered = players != null;

                    if (players != null && !ServerStop.HasExited(p) && GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                    {
                        // Reign of Kings answers with a limit of 0. The limit from Edit config says more then.
                        if (players.EndsWith("/0"))
                        {
                            string slots = new ServerConfig(server.ID).ServerMaxPlayer;
                            if (int.TryParse(slots, out int limit) && limit > 0) { players = players.Substring(0, players.Length - 1) + limit; }
                        }

                        server.Maxplayers = players;

                        RefreshSortedList();
                    }
                }
                catch
                {
                    // keep existing behavior (swallow); optionally log
                }

                if (CanDetectHang(gameServer) && !ServerStop.HasExited(p) && GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    await HandleQueryResult(server, hangWatch.Report(answered, DateTime.UtcNow));
                }

                try
                {
                    if (query is QueryTemplate templateQuery)
                    {
                        var playerData = await templateQuery.GetPlayersData();
                        if (playerData != null) // Empty when the last player has left
                        {
                            server.PlayerList = playerData;
                        }
                    }
                }
                catch
                {
                    // keep existing behavior (swallow); optionally log
                }

                await Task.Delay(5000);
            }
        }

        // EOS asks a service of Epic Games and not the server itself, so it says nothing about a hang
        private static bool CanDetectHang(dynamic gameServer)
        {
            try
            {
                object query = gameServer.QueryMethod;
                return query != null && !(query is EOS);
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        private async Task HandleQueryResult(ServerTable server, HangWatch.Change change)
        {
            int serverId = int.Parse(server.ID);
            ServerMetadata metadata = GetServerMetadata(serverId);

            if (change == HangWatch.Change.RespondingAgain)
            {
                Log(server.ID, "[NOTICE] The server answers queries again.");
                SetServerStatus(server, "Started");
                await SendHangAlert(server, DiscordWebhook.RESPONDING_STATUS);
            }

            if (change != HangWatch.Change.NotResponding) { return; }

            SetServerStatus(server, "Not responding");
            if (!metadata.RestartOnHang)
            {
                Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes, but its process is still running. It may be hanging.");
                await SendHangAlert(server, DiscordWebhook.NOT_RESPONDING_STATUS);
                return;
            }

            // A restart because of a hang counts like a crash, so this can't go on forever either
            ReportCrash(serverId);
            if (!metadata.CrashGuard.MayRestart)
            {
                Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes. It has now crashed or hung {metadata.CrashGuard.Crashes} times in a row, so WindowsGSM leaves it running and will not restart it. Check the game's own log, then restart it by hand.");
                await SendHangAlert(server, DiscordWebhook.NOT_RESPONDING_STATUS);
                return;
            }

            Log(server.ID, $"[NOTICE] The server has not answered queries for {HangWatch.Limit.TotalMinutes} minutes. WindowsGSM is restarting it because \"Restart when it hangs\" is on.");
            await SendHangAlert(server, DiscordWebhook.NOT_RESPONDING_STATUS);
            await GameServer_Restart(server, true);

            // Follows the same switch as the message after a crash, so nobody has to wonder whether the server came back
            if (metadata.ServerStatus == ServerStatus.Started && metadata.DiscordAlert && metadata.AutoRestartAlert)
            {
                await SendAlert(server, "Restarted | Restart when it hangs");
            }
        }

        private async Task SendHangAlert(ServerTable server, string status)
        {
            var metadata = GetServerMetadata(server.ID);
            if (!metadata.DiscordAlert || !metadata.CrashAlert) { return; }

            await SendAlert(server, status);
        }

        private async Task SendAlert(ServerTable server, string status)
        {
            var metadata = GetServerMetadata(server.ID);
            var webhook = new DiscordWebhook(metadata.DiscordWebhook, metadata.DiscordMessage, metadata.SkipUserSetup);
            await webhook.Send(server.ID, server.Game, status, server.Name, server.IP, server.Port);
        }

        private async Task EndAllRunningProcess(string serverId)
        {
            await Task.Run(() =>
            {
                //LINQ query for windowsgsm old processes
                var processes = (from p in Process.GetProcesses()
                                 where ((Predicate<Process>)(p_ =>
                                 {
                                     try
                                     {
                                         return p_.MainModule.FileName.Contains(Path.Combine(WGSM_PATH, "servers", serverId) + "\\");
                                     }
                                     catch
                                     {
                                         return false;
                                     }
                                 }))(p)
                                 select p).ToList();

                // Kill all processes
                foreach (var process in processes)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                        //ignore
                    }
                }
            });
        }

        public void SetServerStatus(ServerTable server, string status, string pid = null)
        {
            server.Status = status;
            if (pid != null)
            {
                server.PID = pid;
            }
            if (status == "Stopped" || status == "Crashed")
            {
                server.PID = string.Empty;
            }
            _serverMetadata[int.Parse(server.ID)].Crashed = status == "Crashed";
            switch (status)
            {
                case "Started": ServerCache.SaveState(server.ID, ServerCache.State.Running); break;
                case "Stopped": ServerCache.SaveState(server.ID, ServerCache.State.Stopped); break;
                case "Crashed": ServerCache.SaveState(server.ID, ServerCache.State.Crashed); break;
                case "Stopping": ServerCache.SaveState(server.ID, ServerCache.State.Unknown); break; // How it ends is not known yet
            }
            _serverMetadata[int.Parse(server.ID)].NotResponding = status == "Not responding";

            if (server.Status != "Started" && server.Maxplayers != null && server.Maxplayers.Contains('/'))
            {
                var serverConfig = new ServerConfig(server.ID);
                server.Maxplayers = serverConfig.ServerMaxPlayer;
            }

            RefreshSortedList();
            RefreshSummary();
            DataGrid_RefreshElements();
        }

        // The rows update themselves. Only a list sorted by a column has to be sorted again.
        private void RefreshSortedList()
        {
            if (ServerGrid.Items.SortDescriptions.Count > 0)
            {
                ServerGrid.Items.Refresh();
            }
        }

        private static bool IsRunning(ServerTable server) => server.Status == "Started" || server.Status == "Not responding";

        private void RefreshSummary()
        {
            var servers = ServerGrid.Items.Cast<ServerTable>().ToList();
            int players = GetActivePlayers();

            textBlock_Summary.Text = $"{servers.Count(IsRunning)} of {servers.Count} running, {players} {(players == 1 ? "player" : "players")}";

            var crashed = servers.Where(s => s.Status == "Crashed").ToList();
            button_CrashAlert.Content = $"{crashed.Count} {(crashed.Count == 1 ? "server" : "servers")} crashed: {string.Join(", ", crashed.Select(s => s.Name))}";
            button_CrashAlert.ToolTip = button_CrashAlert.Content + Environment.NewLine + textBlock_Summary.Text;
            button_CrashAlert.Visibility = crashed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            textBlock_Summary.Visibility = crashed.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Button_CrashAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = ServerGrid.Items.Cast<ServerTable>().FirstOrDefault(s => s.Status == "Crashed");
            if (server == null) { return; }

            ServerGrid.SelectedItem = server;
            ServerGrid.ScrollIntoView(server);
        }

        private bool _selectedTakesCommands;

        // Says why the console is empty
        private void RefreshConsoleHint()
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            bool empty = row != null && GetServerMetadata(row.ID).ServerConsole.Lines.Count == 0;
            bool nothingFound = row != null && !empty && _consoleView != null && _consoleView.IsFiltered && _consoleView.IsEmpty;
            panel_ConsoleHint.Visibility = empty || nothingFound ? Visibility.Visible : Visibility.Collapsed;
            if (nothingFound)
            {
                string kind = _consoleView.Filter == ConsoleKind.Error ? "errors"
                    : _consoleView.Filter == ConsoleKind.Warning ? "warnings"
                    : _consoleView.Filter == ConsoleKind.Network ? "network lines"
                    : _consoleView.Filter == ConsoleKind.Player ? "player lines"
                    : "lines";
                bool searching = _consoleView.Search.Length > 0;
                textBlock_ConsoleHintTitle.Text = searching ? $"No {kind} with \"{_consoleView.Search}\"." : $"No {kind} so far.";
                textBlock_ConsoleHintText.Text = searching
                    ? "The search looks through the lines that are still in the console."
                    : "They show up here as soon as the server writes one.";
                return;
            }
            if (!empty) { return; }

            bool embedded = switch_embedconsole.IsOn;
            var metadata = GetServerMetadata(row.ID);
            if (embedded && metadata.PickedUp && metadata.ServerStatus == ServerStatus.Started)
            {
                textBlock_ConsoleHintTitle.Text = "This server was already running when WindowsGSM started.";
                textBlock_ConsoleHintText.Text = "WindowsGSM can't show its output or send it commands until you restart it here. Stop and Restart work as usual.";
                return;
            }

            textBlock_ConsoleHintTitle.Text = embedded ? "No output from this server yet." : "This server uses its own console window.";
            textBlock_ConsoleHintText.Text = embedded
                ? "Lines appear here as soon as the server writes something." + (_selectedTakesCommands ? " You can type commands below while it is running." : string.Empty)
                : switch_embedconsole.IsEnabled
                    ? "To see its output here, turn on \"Console inside WindowsGSM\". It applies the next time the server starts."
                    : "WindowsGSM can't show the output of this game here.";
        }

        private void RefreshSchedule(string crontab, DateTime? next = null)
        {
            string nextRun = next?.ToString(DisplayText.NextRunFormat, CultureInfo.GetCultureInfo("en-US")) ?? DisplayText.NextRun(crontab, DateTime.Now);

            string text = DisplayText.Schedule(crontab);
            if (nextRun != string.Empty) { text += $", {(switch_restartcrontab.IsOn ? "next" : "next would be")} {nextRun}"; }
            switch_restartcrontab.OnContent = switch_restartcrontab.OffContent = text;
            switch_restartcrontab.ToolTip = string.IsNullOrWhiteSpace(crontab) ? null : crontab;
        }

        private void ListSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            // The new heights are already set here, but the window only arranges itself after this event
            double both = row_list.Height.Value + row_details.Height.Value;
            if (both <= 0) { return; }

            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.ListShare, (row_list.Height.Value / both).ToString(CultureInfo.InvariantCulture));
            }
        }

        // The settings take the space they need, the log below keeps at least a few lines
        private void Grid_Settings_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            scrollViewer_settings.MaxHeight = Math.Max(120, grid_settings.ActualHeight - 60);
        }

        private void Button_OpenLogs_Click(object sender, RoutedEventArgs e)
        {
            string path = ServerPath.GetLogs();
            Directory.CreateDirectory(path);
            Process.Start("explorer", path);
        }

        public void Log(string serverId, string logText, bool debug = false)
        {
            string title = int.TryParse(serverId, out int i) ? $"#{i.ToString()}" : serverId;
            string log = $"[{DateTime.Now.ToString("MM/dd/yyyy-HH:mm:ss")}][{title}] {logText}" + Environment.NewLine;
            string logPath = ServerPath.GetLogs();
            Directory.CreateDirectory(logPath);
            string logFile = Path.Combine(logPath, $"L{DateTime.Now.ToString("yyyyMMdd")}.log");
            AppendLog(logFile, log);

            textBox_wgsmlog.AppendText(log);
            textBox_wgsmlog.Text = RemovedOldLog(textBox_wgsmlog.Text);
            textBox_wgsmlog.ScrollToEnd();
        }

        // The log is only for reading later. A file that is open elsewhere must not end WindowsGSM.
        private static void AppendLog(string logFile, string text)
        {
            try { File.AppendAllText(logFile, text); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void DiscordBotLog(string logText)
        {
            string log = $"[{DateTime.Now.ToString("MM/dd/yyyy-HH:mm:ss")}] {logText}" + Environment.NewLine;
            string logPath = ServerPath.GetLogs();
            Directory.CreateDirectory(logPath);

            string logFile = Path.Combine(logPath, $"L{DateTime.Now.ToString("yyyyMMdd")}-DiscordBot.log");
            AppendLog(logFile, log);

            textBox_DiscordBotLog.AppendText(log);
            textBox_DiscordBotLog.Text = RemovedOldLog(textBox_DiscordBotLog.Text);
            textBox_DiscordBotLog.ScrollToEnd();
        }

        private string RemovedOldLog(string logText)
        {
            const int MAX_LOG_LINE = 50;
            int lineCount = logText.Count(f => f == '\n');
            return (lineCount > MAX_LOG_LINE) ? string.Join("\n", logText.Split('\n').Skip(lineCount - MAX_LOG_LINE).ToArray()) : logText;
        }

        private void Button_ClearServerConsole_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            _serverMetadata[int.Parse(server.ID)].ServerConsole.Clear();
        }

        private void Button_ClearWGSMLog_Click(object sender, RoutedEventArgs e)
        {
            textBox_wgsmlog.Clear();
        }

        /// <summary>Sends a command to the console of a server. The answer is what the server wrote while waiting, or why nothing was sent.</summary>
        public async Task<(bool Sent, string Answer)> SendCommandAsync(ServerTable server, string command, int waitForDataInMs = 0)
        {
            Process p = GetServerMetadata(server.ID).Process;
            int.TryParse(server.ID, out var id);
            if (p == null) { return (false, string.Empty); }

            var gameServer = GameServer.Data.Class.Get(server.Game, pluginList: PluginsList);
            if (!GameServer.Data.Class.SupportsConsoleInput(gameServer))
                return (false, "This server console only displays logs.");
            textbox_servercommand.Focusable = false;
            if (waitForDataInMs != 0)
            {
                _serverMetadata[id].ServerConsole.StartRecorder();
            }
            _serverMetadata[id].ServerConsole.Input(p, command, GetServerMetadata(server.ID).MainWindow);
            textbox_servercommand.Focusable = true;

            if (waitForDataInMs != 0)
            {
                await Task.Delay(waitForDataInMs);
                return (true, _serverMetadata[id].ServerConsole.StopRecorder());
            }

            return (true, string.Empty);
        }

        // RCON is only for running servers that WindowsGSM picked up without their console.
        // The answer is what the server said over RCON, when the game's own way hands it on.
        private async Task<(bool Sent, string Answer)> SendToConsoleOrRcon(ServerTable server, string command, object gameServer)
        {
            var metadata = GetServerMetadata(server.ID);
            if (metadata.Process == null) { return (false, null); }

            bool redirected = false;
            try { redirected = metadata.Process.StartInfo.RedirectStandardInput; }
            catch (InvalidOperationException) { }

            if ((redirected || metadata.MainWindow != IntPtr.Zero) && GameServer.Data.Class.SupportsConsoleInput(gameServer))
            {
                return ((await SendCommandAsync(server, command)).Sent, null);
            }

            object game = gameServer;
            return await Task.Run<(bool, string)>(() =>
            {
                try
                {
                    // Every game has its own RCON, so only the way the game itself brings is used.
                    // A game that knows what its server answers checks that itself and hands the answer on.
                    var withAnswer = game?.GetType().GetMethod("SendRcon", new[] { typeof(string), typeof(string).MakeByRefType() });
                    if (withAnswer != null)
                    {
                        var arguments = new object[] { command, null };
                        bool taken = withAnswer.Invoke(game, arguments) is bool result && result;
                        return (taken, arguments[1] as string);
                    }

                    var sendRcon = game?.GetType().GetMethod("SendRcon", new[] { typeof(string) });
                    return (sendRcon != null && sendRcon.Invoke(game, new object[] { command }) is bool sent && sent, (string)null);
                }
                catch (Exception)
                {
                    // A plugin's own RCON may fail. The restart must not depend on it.
                    return (false, (string)null);
                }
            });
        }

        private static bool IsValidIPAddress(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
            {
                return false;
            }

            string[] splitValues = ip.Split('.');
            if (splitValues.Length != 4)
            {
                return false;
            }

            return splitValues.All(r => byte.TryParse(r, out byte tempForParsing));
        }

        private static bool IsValidPort(string port)
        {
            if (!int.TryParse(port, out int portnum))
            {
                return false;
            }

            return portnum > 1 && portnum < 65535;
        }

        #region Menu - Browse
        private void Browse_ServerBackups_Click(object sender, RoutedEventArgs e)
        {
            var server = (Functions.ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            Process.Start("explorer", Functions.ServerPath.GetBackups(server.ID));
        }

        private void Browse_BackupFiles_Click(object sender, RoutedEventArgs e)
        {
            var server = (Functions.ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            var backupConfig = new Functions.BackupConfig(server.ID);
            backupConfig.Open();
        }

        private void Browse_ServerConfigs_Click(object sender, RoutedEventArgs e)
        {
            var server = (Functions.ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            string path = Functions.ServerPath.GetServersConfigs(server.ID);
            if (Directory.Exists(path))
            {
                Process.Start("explorer", path);
            }
        }

        private void Browse_ServerFiles_Click(object sender, RoutedEventArgs e)
        {
            var server = (Functions.ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            string path = Functions.ServerPath.GetServersServerFiles(server.ID);
            if (Directory.Exists(path))
            {
                Process.Start("explorer", path);
            }
        }
        #endregion

        #region Top Bar Button
        private void Button_Website_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(AppInfo.Website) { UseShellExecute = true });
        }

        private void Button_Discord_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(AppInfo.Discord) { UseShellExecute = true });
        }

        private void Button_Settings_Click(object sender, RoutedEventArgs e)
        {
            ToggleMahappFlyout(MahAppFlyout_Settings);
        }

        private void Button_Hide_Click(object sender, RoutedEventArgs e)
        {
            Hide();
            notifyIcon.Visible = true;
            notifyIcon.ShowBalloonTip(0);
            notifyIcon.Visible = false;
            notifyIcon.Visible = true;
        }
        #endregion

        #region Settings Flyout
        private void HardWareAcceleration_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.HardWareAcceleration, MahAppSwitch_HardWareAcceleration.IsOn.ToString());
            }

            RenderOptions.ProcessRenderMode = MahAppSwitch_HardWareAcceleration.IsOn ? System.Windows.Interop.RenderMode.Default : System.Windows.Interop.RenderMode.SoftwareOnly;
        }

        private void UIAnimation_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.UIAnimation, MahAppSwitch_UIAnimation.IsOn.ToString());
            }

            WindowTransitionsEnabled = MahAppSwitch_UIAnimation.IsOn;
        }

        private void DarkTheme_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.DarkTheme, MahAppSwitch_DarkTheme.IsOn.ToString());
            }

            ThemeManager.Current.ChangeTheme(this, $"{(MahAppSwitch_DarkTheme.IsOn ? "Dark" : "Light")}.{comboBox_Themes.SelectedItem ?? DEFAULT_THEME}");
            ApplyHomeColors(MahAppSwitch_DarkTheme.IsOn);
        }

        private void StartOnLogin_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.StartOnBoot, MahAppSwitch_StartOnBoot.IsOn.ToString());
            }

            SetStartOnBoot(MahAppSwitch_StartOnBoot.IsOn);
        }
        private void MinimizeOnStart_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.MinimizedOnStart, MahAppSwitch_MinimizeOnStart.IsOn.ToString());
            }
        }

        private void RestartOnCrash_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.RestartOnCrash, MahAppSwitch_RestartOnCrash.IsOn.ToString());
            }
        }

        private void SetStartOnBoot(bool enable)
        {
            try
            {
                Autostart.Set(enable, Process.GetCurrentProcess().MainModule.FileName);
            }
            catch (Exception e)
            {
                Log("System", $"[ERROR] Could not {(enable ? "create" : "remove")} the scheduled task for Start with Windows: {e.Message}");
            }
        }
        #endregion

        #region Theme
        private void ComboBox_Themes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.ThemeColor, comboBox_Themes.SelectedItem.ToString());
            }

            //Set theme
            ThemeManager.Current.ChangeTheme(this, $"{(MahAppSwitch_DarkTheme.IsOn ? "Dark" : "Light")}.{comboBox_Themes.SelectedItem}");
            ApplyHomeColors(MahAppSwitch_DarkTheme.IsOn);
        }
        #endregion

        #region Menu - Help
        private void Help_OnlineDocumentation_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(AppInfo.Documentation) { UseShellExecute = true });
        }

        private void Help_ReportIssue_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(AppInfo.Issues) { UseShellExecute = true });
        }

        private async void Help_SoftwareUpdates_Click(object sender, RoutedEventArgs e)
        {
            ProgressDialogController controller = await this.ShowProgressAsync("Checking for updates", "Please wait...");
            controller.SetIndeterminate();
            string latestVersion = await GetLatestVersion();
            await controller.CloseAsync();

            if (string.IsNullOrEmpty(latestVersion))
            {
                await this.ShowMessageAsync("Software updates", "Could not check for a new version. Try again later.");
                return;
            }

            if (latestVersion == WGSM_VERSION)
            {
                await this.ShowMessageAsync("Software updates", $"{AppInfo.Name} is up to date.");
                return;
            }

            await this.ShowMessageAsync("Software updates", $"Version {latestVersion} is available. Download it from {AppInfo.Releases} and replace WindowsGSM.exe.");
        }

        private async Task<string> GetLatestVersion()
        {
            try
            {
                var webRequest = WebRequest.Create("https://api.github.com/repos/PapaGordon/WindowsGSM-Evolved/releases/latest") as HttpWebRequest;
                webRequest.Method = "GET";
                webRequest.UserAgent = "Anything";
                webRequest.ServicePoint.Expect100Continue = false;
                var response = await webRequest.GetResponseAsync();
                using (var responseReader = new StreamReader(response.GetResponseStream()))
                    return JObject.Parse(responseReader.ReadToEnd())["tag_name"].ToString();
            }
            catch
            {
                return null;
            }
        }

        private async void Help_AboutWindowsGSM_Click(object sender, RoutedEventArgs e)
        {
            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "OK",
                NegativeButtonText = "Licenses",
                FirstAuxiliaryButtonText = "Original",
                DefaultButtonFocus = MessageDialogResult.Affirmative
            };

            string text = string.Format(ABOUT_TEXT, AppInfo.Name, WGSM_VERSION.Substring(1), AppInfo.OriginalRepository, AppInfo.ParentRepository, AppInfo.Repository);
            var result = await this.ShowMessageAsync($"About {AppInfo.Name}", text, MessageDialogStyle.AffirmativeAndNegativeAndSingleAuxiliary, settings);

            if (result == MessageDialogResult.FirstAuxiliary)
            {
                Process.Start(new ProcessStartInfo(AppInfo.OriginalRepository) { UseShellExecute = true });
            }
            else if (result == MessageDialogResult.Negative)
            {
                var window = new LicensesWindow { Owner = this };
                ThemeManager.Current.ChangeTheme(window, $"{(MahAppSwitch_DarkTheme.IsOn ? "Dark" : "Light")}.{comboBox_Themes.SelectedItem ?? DEFAULT_THEME}");
                window.ShowDialog();
            }
        }
        #endregion

        #region Menu - Tools
        private void Tools_GlobalServerListCheck_Click(object sender, RoutedEventArgs e)
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            if (row == null) { return; }

            if (row.Game == GameServer.MCPE.FullName || row.Game == GameServer.MC.FullName)
            {
                Log(row.ID, $"This feature is not applicable on {row.Game}");
                return;
            }

            string publicIP = GetPublicIP();
            if (publicIP == null)
            {
                Log(row.ID, "Failed to check. Reason: Failed to get the public ip.");
                return;
            }

            string queryPort = QueryPortInUse(row);
            string messageText = $"Server name: {row.Name}\nPublic IP: {publicIP}\nQuery port: {queryPort}";
            if (GlobalServerList.IsServerOnSteamServerList(publicIP, queryPort))
            {
                MessageBox.Show(messageText + "\n\nResult: listed\n\nPlayers can find your server in the Steam server list.", "Steam server list check", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(messageText + "\n\nResult: not listed\n\nSteam does not show your server. Check that the query port is open in your router and firewall.", "Steam server list check", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void Tool_InstallAMXModXMetamodP_Click(object sender, RoutedEventArgs e)
        {
            await InstallAddon("Install AMX Mod X and MetaMod-P", InstallAddons.IsAMXModXAndMetaModPExists, InstallAddons.AMXModXAndMetaModP);
        }

        private async void Tools_InstallSourcemodMetamod_Click(object sender, RoutedEventArgs e)
        {
            await InstallAddon("Install SourceMod and MetaMod", InstallAddons.IsSourceModAndMetaModExists, InstallAddons.SourceModAndMetaMod);
        }

        private async void Tools_InstallOxideMod_Click(object sender, RoutedEventArgs e)
        {
            await InstallAddon("Install OxideMod", InstallAddons.IsOxideModExists, InstallAddons.OxideMod);
        }

        /// <param name="exists">null if the game does not support the addon</param>
        private async Task InstallAddon(string title, Func<ServerTable, bool?> exists, Func<ServerTable, Task> install)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            bool? existed = exists(server);
            if (existed != false)
            {
                await this.ShowMessageAsync(title, existed == true ? $"Already installed on {server.Name}." : $"{server.Game} does not support this addon.");
                return;
            }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                await this.ShowMessageAsync(title, $"Stop {server.Name} first.");
                return;
            }

            if (!await Ask(title, $"Install it on {server.Name}?", "Install", "Cancel")) { return; }

            ProgressDialogController controller = await this.ShowProgressAsync("Installing...", "Please wait...");
            controller.SetIndeterminate();
            string message;
            try
            {
                await install(server);
                message = $"Installed on {server.Name}.";
            }
            catch (Exception ex)
            {
                message = $"The addon could not be installed on {server.Name}.\n\nDetails: {ex.Message}";
            }

            await controller.CloseAsync();
            await this.ShowMessageAsync(title, message);
        }
        #endregion

        public static string GetPublicIP()
        {
            try
            {
                using (var webClient = new WebClient())
                {
                    return webClient.DownloadString("https://ipinfo.io/ip").Replace("\n", string.Empty);
                }
            }
            catch
            {
                return null;
            }
        }

        private void OnBalloonTipClick(object sender, EventArgs e)
        {
        }

        private void NotifyIcon_MouseClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (IsVisible)
            {
                Hide();
            }
            else
            {
                if (WindowState == WindowState.Minimized) { WindowState = WindowState.Normal; }
                Show();
            }
        }

        #region Left Buttom Grid
        private void ComboBox_ProcessPriority_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            int priority = comboBox_ProcessPriority.SelectedIndex;
            if (priority < 0 || priority == Functions.CPU.Priority.GetPriorityInteger(GetServerMetadata(server.ID).CPUPriority)) { return; }

            _serverMetadata[int.Parse(server.ID)].CPUPriority = priority.ToString();
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.CPUPriority, GetServerMetadata(server.ID).CPUPriority);

            if (GetServerMetadata(server.ID).Process != null && !GetServerMetadata(server.ID).Process.HasExited)
            {
                _serverMetadata[int.Parse(server.ID)].Process = Functions.CPU.Priority.SetProcessWithPriority(GetServerMetadata(server.ID).Process, priority);
            }
        }

        private void Button_SetAffinity_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            ToggleMahappFlyout(MahAppFlyout_SetAffinity);
        }

        private void Button_EditConfig_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (Refresh_EditConfig_Data(server.ID))
            {
                ToggleMahappFlyout(MahAppFlyout_EditConfig);
            }
            else
            {
                MahAppFlyout_EditConfig.IsOpen = false;
            }
        }

        private bool Refresh_EditConfig_Data(string serverId)
        {
            var serverConfig = new ServerConfig(serverId);
            if (string.IsNullOrWhiteSpace(serverConfig.ServerGame)) { return false; }
            var gameServer = GameServer.Data.Class.Get(serverConfig.ServerGame, pluginList: PluginsList);
            if (gameServer == null) { return false; }

            textbox_EC_ServerID.Text = serverConfig.ServerID;
            textbox_EC_ServerGame.Text = serverConfig.ServerGame;
            textbox_EC_ServerName.Text = serverConfig.ServerName;
            textbox_EC_ServerIP.Text = serverConfig.ServerIP;
            numericUpDown_EC_ServerMaxplayer.Value = int.TryParse(serverConfig.ServerMaxPlayer, out var maxplayer) ? maxplayer : int.Parse(gameServer.Maxplayers);
            numericUpDown_EC_ServerPort.Value = int.TryParse(serverConfig.ServerPort, out var port) ? port : int.Parse(gameServer.Port);
            numericUpDown_EC_ServerQueryPort.Value = int.TryParse(serverConfig.ServerQueryPort, out var queryPort) ? queryPort : int.Parse(gameServer.QueryPort);
            textbox_EC_ServerMap.Text = serverConfig.ServerMap;
            textbox_EC_ServerGSLT.Text = serverConfig.ServerGSLT;
            textbox_EC_ServerParam.Text = serverConfig.ServerParam;

            // Empty means the default of the game, shown as a hint in the field
            numericUpDown_EC_StopTimeout.Value = int.TryParse(serverConfig.StopTimeout, out var stopTimeout) && stopTimeout > 0 ? stopTimeout : (double?)null;
            TextBoxHelper.SetWatermark(numericUpDown_EC_StopTimeout, ServerStop.GetDefaultSeconds((object)gameServer).ToString());
            textbox_EC_WarnMinutes.Text = serverConfig.WarnMinutes;
            textbox_EC_WarnText.Text = serverConfig.WarnText;
            textbox_EC_WarnCommand.Text = serverConfig.WarnCommand;
            TextBoxHelper.SetWatermark(textbox_EC_WarnMinutes, string.Join(", ", PlayerWarning.DefaultMinutes));
            TextBoxHelper.SetWatermark(textbox_EC_WarnText, PlayerWarning.DefaultText);
            TextBoxHelper.SetWatermark(textbox_EC_WarnCommand, PlayerWarning.GetDefaultTemplate((object)gameServer));
            text_EC_WarnMinutesError.Visibility = Visibility.Collapsed;
            return true;
        }

        private void Button_EditConfig_Save_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            // Nothing is saved as long as the warning times can't be read
            int[] warnMinutes = PlayerWarning.ParseMinutes(textbox_EC_WarnMinutes.Text);
            text_EC_WarnMinutesError.Visibility = warnMinutes == null ? Visibility.Visible : Visibility.Collapsed;
            if (warnMinutes == null)
            {
                textbox_EC_WarnMinutes.Focus();
                return;
            }

            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerGame, textbox_EC_ServerGame.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerName, textbox_EC_ServerName.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerIP, textbox_EC_ServerIP.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerMaxPlayer, numericUpDown_EC_ServerMaxplayer.Value.ToString());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerPort, numericUpDown_EC_ServerPort.Value.ToString());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerQueryPort, numericUpDown_EC_ServerQueryPort.Value.ToString());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerMap, textbox_EC_ServerMap.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerGSLT, textbox_EC_ServerGSLT.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ServerParam, textbox_EC_ServerParam.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.StopTimeout, numericUpDown_EC_StopTimeout.Value.HasValue ? ((int)numericUpDown_EC_StopTimeout.Value.Value).ToString() : string.Empty);
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.WarnMinutes, string.IsNullOrWhiteSpace(textbox_EC_WarnMinutes.Text) ? string.Empty : string.Join(", ", warnMinutes));
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.WarnText, textbox_EC_WarnText.Text.Trim());
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.WarnCommand, textbox_EC_WarnCommand.Text.Trim());

            LoadServerTable();
            MahAppFlyout_EditConfig.IsOpen = false;
        }

        private void Button_RestartCrontab_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].RestartCrontab = switch_restartcrontab.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.RestartCrontab, GetServerMetadata(server.ID).RestartCrontab ? "1" : "0");
            RefreshSchedule(GetServerMetadata(server.ID).CrontabFormat);
        }

        private void Button_EmbedConsole_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].EmbedConsole = switch_embedconsole.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.EmbedConsole, GetServerMetadata(server.ID).EmbedConsole ? "1" : "0");
        }

        private void Button_AutoRestart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoRestart = switch_autorestart.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoRestart, GetServerMetadata(server.ID).AutoRestart ? "1" : "0");
        }

        private void Button_AutoStart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoStart = switch_autostart.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoStart, GetServerMetadata(server.ID).AutoStart ? "1" : "0");
        }

        private void Button_AutoUpdate_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoUpdate = switch_autoupdate.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoUpdate, GetServerMetadata(server.ID).AutoUpdate ? "1" : "0");
        }

        private async void Button_DiscordAlertSettings_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            ToggleMahappFlyout(MahAppFlyout_DiscordAlert);
        }

        private void Button_UpdateOnStart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].UpdateOnStart = switch_updateonstart.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.UpdateOnStart, GetServerMetadata(server.ID).UpdateOnStart ? "1" : "0");
        }

        private void Button_RestartOnHang_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            if (!switch_restartonhang.IsEnabled) { return; }
            _serverMetadata[int.Parse(server.ID)].RestartOnHang = switch_restartonhang.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.RestartOnHang, GetServerMetadata(server.ID).RestartOnHang ? "1" : "0");
        }

        private void Button_WarnPlayers_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            if (!switch_warnplayers.IsEnabled) { return; }
            _serverMetadata[int.Parse(server.ID)].WarnPlayers = switch_warnplayers.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.WarnPlayers, GetServerMetadata(server.ID).WarnPlayers ? "1" : "0");
        }

        private void Button_BackupOnStart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].BackupOnStart = switch_backuponstart.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.BackupOnStart, GetServerMetadata(server.ID).BackupOnStart ? "1" : "0");
        }

        private async Task<bool> UpdateServerFirewall(ServerTable server, string startPath)
        {
            var metadata = GetServerMetadata(server.ID);
            await metadata.FirewallLock.WaitAsync();
            try
            {
                var settings = new ServerConfig(server.ID)
                {
                    ServerGame = server.Game,
                    AutoFirewall = metadata.AutoFirewall
                };
                return await ServerFirewall.Synchronize(settings, startPath,
                    async (programPath, enabled) =>
                    {
                        var firewall = new WindowsFirewall(Path.GetFileName(programPath), programPath);
                        bool success = await firewall.SetEnabled(enabled);
                        if (!success) Log(server.ID, $"[ERROR] Firewall rules: {firewall.Error}");
                        return success;
                    },
                    async (rule, enabled) =>
                    {
                        var firewall = new WindowsFirewall(rule.Name, string.Empty);
                        bool success = await firewall.SetPortEnabled(rule, enabled);
                        if (!success) Log(server.ID, $"[ERROR] Firewall rules: {firewall.Error}");
                        return success;
                    });
            }
            catch (Exception ex)
            {
                Log(server.ID, $"[ERROR] Firewall rules: {ex.Message}");
                return false;
            }
            finally
            {
                metadata.FirewallLock.Release();
            }
        }

        private async void Button_AutoFirewall_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            var metadata = GetServerMetadata(server.ID);
            bool enabled = switch_autofirewall.IsOn;
            if (metadata.AutoFirewall == enabled) { return; }

            if (!ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoFirewall, enabled ? "1" : "0"))
            {
                switch_autofirewall.IsOn = metadata.AutoFirewall;
                await this.ShowMessageAsync("Firewall rules", "The setting could not be saved. Check the server configuration file permissions.");
                return;
            }

            metadata.AutoFirewall = enabled;
            switch_autofirewall.IsEnabled = false;
            try
            {
                dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), PluginsList);
                if (gameServer == null || !await UpdateServerFirewall(server, (string)gameServer.StartPath))
                {
                    await this.ShowMessageAsync("Firewall rules",
                        $"The setting was saved, but the automatic firewall rule for {server.Name} could not be {(enabled ? "enabled" : "removed")}. Run {AppInfo.ShortName} as administrator and check the server log.");
                }
            }
            catch (Exception ex)
            {
                Log(server.ID, $"[ERROR] Firewall rules: {ex.Message}");
                await this.ShowMessageAsync("Firewall rules", $"The setting was saved, but the firewall rule for {server.Name} could not be updated. Check the server log.");
            }
            finally
            {
                if ((ServerGrid.SelectedItem as ServerTable)?.ID == server.ID)
                {
                    DataGrid_RefreshElements();
                }
            }
        }

        private void Button_DiscordAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].DiscordAlert = switch_discordalert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.DiscordAlert, GetServerMetadata(server.ID).DiscordAlert ? "1" : "0");
            button_discordtest.IsEnabled = GetServerMetadata(server.ID).DiscordAlert;
        }

        private async void Button_CrontabEdit_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            string crontabFormat = ServerConfig.GetSetting(server.ID, ServerConfig.SettingName.CrontabFormat);

            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Save",
                DefaultText = crontabFormat
            };

            crontabFormat = await this.ShowInputAsync("Scheduled restart", "Enter the time as a cron expression: minute, hour, day, month, weekday.\n\nExamples: 0 */8 * * * restarts every eight hours, at 00:00, 08:00 and 16:00. 0 6 * * * restarts every day at 06:00.", settings);
            if (crontabFormat == null) { return; } //If pressed cancel

            _serverMetadata[int.Parse(server.ID)].CrontabFormat = crontabFormat;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.CrontabFormat, crontabFormat);

            RefreshSchedule(crontabFormat);
        }
        #endregion

        #region Switches
        private void Switch_AutoStartAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoStartAlert = MahAppSwitch_AutoStartAlert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoStartAlert, GetServerMetadata(server.ID).AutoStartAlert ? "1" : "0");
        }

        private void Switch_AutoRestartAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoRestartAlert = MahAppSwitch_AutoRestartAlert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoRestartAlert, GetServerMetadata(server.ID).AutoRestartAlert ? "1" : "0");
        }

        private void Switch_AutoUpdateAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoUpdateAlert = MahAppSwitch_AutoUpdateAlert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoUpdateAlert, GetServerMetadata(server.ID).AutoUpdateAlert ? "1" : "0");
        }

        private void Switch_RestartCrontabAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].RestartCrontabAlert = MahAppSwitch_RestartCrontabAlert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.RestartCrontabAlert, GetServerMetadata(server.ID).RestartCrontabAlert ? "1" : "0");
        }

        private void Switch_CrashAlert_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].CrashAlert = MahAppSwitch_CrashAlert.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.CrashAlert, GetServerMetadata(server.ID).CrashAlert ? "1" : "0");
        }

        private void Switch_AutoIpUpdate_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].AutoIpUpdateAlert = MahAppSwitch_AutoIpUpdate.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoIpUpdateAlert, GetServerMetadata(server.ID).AutoIpUpdateAlert ? "1" : "0");
        }

        private void Switch_SkipUserSetup_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].SkipUserSetup = MahAppSwitch_SkipUserSetup.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.SkipUserSetup, GetServerMetadata(server.ID).SkipUserSetup ? "1" : "0");
        }

        private void Switch_SendJoinCodes_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }
            _serverMetadata[int.Parse(server.ID)].SendJoinCodeAlert = MahAppSwitch_SendJoinCodes.IsOn;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.SendJoinCodeAlert, GetServerMetadata(server.ID).SendJoinCodeAlert ? "1" : "0");
        }
        #endregion

        private async void Window_Activated(object sender, EventArgs e)
        {
            if (MahAppFlyout_ManageAddons.IsOpen)
            {
                ListBox_ManageAddons_Refresh();
            }

            // Fix the windows cannot toggle issue because of LoadServerTable
            await Task.Delay(1);

            if (ShowActivated)
            {
                LoadServerTable();
            }
        }

        #region Discord Bot
        private async void Switch_DiscordBot_Toggled(object sender, RoutedEventArgs e)
        {
            if (!switch_DiscordBot.IsEnabled) { return; }

            switch_DiscordBot.IsEnabled = false;
            button_DiscordBotInvite.IsEnabled = switch_DiscordBot.IsOn;
            if (switch_DiscordBot.IsOn)
            {
                g_DiscordBot.GaveUp = reason => Dispatcher.Invoke(() =>
                {
                    DiscordBotLog($"Discord Bot stopped. Reason: {reason}");
                    bool enabled = switch_DiscordBot.IsEnabled;
                    switch_DiscordBot.IsEnabled = false; // It is already stopped
                    switch_DiscordBot.IsOn = button_DiscordBotInvite.IsEnabled = false;
                    switch_DiscordBot.IsEnabled = enabled;
                });
                DiscordBotLog("Discord Bot is connecting.");
                await g_DiscordBot.Start();
            }
            else
            {
                await g_DiscordBot.Stop();
                DiscordBotLog("Discord Bot stopped.");
            }

            switch_DiscordBot.IsEnabled = true;
        }

        private void Button_DiscordBotPrefixEdit_Click(object sender, RoutedEventArgs e)
        {
            if (button_DiscordBotPrefixEdit.Content.ToString() == "Edit")
            {
                button_DiscordBotPrefixEdit.Content = "Save";
                textBox_DiscordBotPrefix.IsEnabled = true;
                textBox_DiscordBotName.IsEnabled = true;
                textBox_DiscordBotPrefix.Focus();
                textBox_DiscordBotPrefix.SelectAll();
            }
            else
            {
                button_DiscordBotPrefixEdit.Content = "Edit";
                textBox_DiscordBotPrefix.IsEnabled = false;
                textBox_DiscordBotName.IsEnabled = false;

                DiscordBot.Configs.SetBotPrefix(textBox_DiscordBotPrefix.Text);
                DiscordBot.Configs.SetBotName(textBox_DiscordBotName.Text);

                label_DiscordBotCommands.Content = DiscordBot.Configs.GetCommandsList();
            }
        }

        private void Button_DiscordBotTokenEdit_Click(object sender, RoutedEventArgs e)
        {
            if (button_DiscordBotTokenEdit.Content.ToString() == "Edit")
            {
                rectangle_DiscordBotTokenSpoiler.Visibility = Visibility.Hidden;
                button_DiscordBotTokenEdit.Content = "Save";
                textBox_DiscordBotToken.IsEnabled = true;
                textBox_DiscordBotToken.Focus();
                textBox_DiscordBotToken.SelectAll();
            }
            else
            {
                rectangle_DiscordBotTokenSpoiler.Visibility = Visibility.Visible;
                button_DiscordBotTokenEdit.Content = "Edit";
                textBox_DiscordBotToken.IsEnabled = false;
                DiscordBot.Configs.SetBotToken(textBox_DiscordBotToken.Text);
            }
        }

        /*
        private void Button_DiscordBotDashboardEdit_Click(object sender, RoutedEventArgs e)
        {
            if (button_DiscordBotDashboardEdit.Content.ToString() == "Edit")
            {
                button_DiscordBotDashboardEdit.Content = "Save";
                textBox_DiscordBotDashboard.IsEnabled = true;
                textBox_DiscordBotDashboard.Focus();
                textBox_DiscordBotDashboard.SelectAll();
            }
            else
            {
                button_DiscordBotDashboardEdit.Content = "Edit";
                textBox_DiscordBotDashboard.IsEnabled = false;
                DiscordBot.Configs.SetDashboardChannel(textBox_DiscordBotDashboard.Text);
            }
        }
       

        private void NumericUpDown_DiscordRefreshRate_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double?> e)
        {
            double rate = numericUpDown_DiscordRefreshRate.Value ?? 5;
            DiscordBot.Configs.SetDashboardRefreshRate((int)rate);
        }
        */

        private async void Button_DiscordBotAddID_Click(object sender, RoutedEventArgs e)
        {
            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Add"
            };

            string newAdminID = (await this.ShowInputAsync("Add admin", "Enter the Discord user ID of the admin. In the next step you choose the servers.\n\nEnter 0 to give permissions to everyone who can write in the bot channel.", settings))?.Trim();
            if (string.IsNullOrEmpty(newAdminID)) { return; } //If pressed cancel

            if (!newAdminID.All(char.IsAsciiDigit))
            {
                await this.ShowMessageAsync("Add admin", "A Discord user ID consists of digits only. In Discord, turn on Developer Mode, right-click the user and choose \"Copy User ID\".");
                return;
            }

            // A new admin controls no server until some are entered here
            var adminList = DiscordBot.Configs.GetBotAdminList();
            int index = adminList.FindIndex(admin => admin.Item1 == newAdminID);
            if (index < 0)
            {
                adminList.Add((newAdminID, string.Empty));
                DiscordBot.Configs.SetBotAdminList(adminList);
                index = adminList.Count - 1;
            }
            Refresh_DiscordBotAdminList(index);
            await EditAdminServers();
        }

        private async void Button_DiscordBotEditServerID_Click(object sender, RoutedEventArgs e)
        {
            await EditAdminServers();
        }

        private async Task EditAdminServers()
        {
            var adminListItem = (DiscordBot.AdminListItem)listBox_DiscordBotAdminList.SelectedItem;
            if (adminListItem == null) { return; }

            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Save",
                DefaultText = adminListItem.ServerIds
            };

            string newServerIds = await this.ShowInputAsync($"Servers of admin {adminListItem.AdminId}", "Enter the IDs of the servers this admin may control, separated by commas, for example 1,2,5.\n\n0 gives access to all servers. Leave it empty for no server.", settings);
            if (newServerIds == null) { return; } //If pressed cancel

            var adminList = DiscordBot.Configs.GetBotAdminList();
            for (int i = 0; i < adminList.Count; i++)
            {
                if (adminList[i].Item1 == adminListItem.AdminId)
                {
                    adminList.RemoveAt(i);
                    adminList.Insert(i, (adminListItem.AdminId, newServerIds.Trim()));
                    break;
                }
            }
            DiscordBot.Configs.SetBotAdminList(adminList);
            Refresh_DiscordBotAdminList(listBox_DiscordBotAdminList.SelectedIndex);
        }

        private void Button_DiscordBotRemoveID_Click(object sender, RoutedEventArgs e)
        {
            if (listBox_DiscordBotAdminList.SelectedIndex >= 0)
            {
                var adminList = DiscordBot.Configs.GetBotAdminList();
                try
                {
                    adminList.RemoveAt(listBox_DiscordBotAdminList.SelectedIndex);
                }
                catch
                {
                    Console.WriteLine($"Failed to delete item {listBox_DiscordBotAdminList.SelectedIndex} in adminIDs.txt");
                }
                DiscordBot.Configs.SetBotAdminList(adminList);

                listBox_DiscordBotAdminList.Items.Remove(listBox_DiscordBotAdminList.Items[listBox_DiscordBotAdminList.SelectedIndex]);
            }
        }

        public void Refresh_DiscordBotAdminList(int selectIndex = 0)
        {
            listBox_DiscordBotAdminList.Items.Clear();
            foreach (var (adminID, serverIDs) in DiscordBot.Configs.GetBotAdminList())
            {
                listBox_DiscordBotAdminList.Items.Add(new DiscordBot.AdminListItem { AdminId = adminID, ServerIds = serverIDs });
            }
            listBox_DiscordBotAdminList.SelectedIndex = listBox_DiscordBotAdminList.Items.Count >= 0 ? selectIndex : -1;
        }

        private bool CheckWebhookThreshold(ref long lastWebhookTimeInMs)
        {
            bool ret = false;
            //init counter
            if (lastWebhookTimeInMs == 0)
            {
                lastWebhookTimeInMs = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                return true;
            }
            if ((DateTimeOffset.Now.ToUnixTimeMilliseconds() - lastWebhookTimeInMs) > _webhookThresholdTimeInMs)
                ret = true;

            //reset counter
            lastWebhookTimeInMs = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            return ret;
        }

        public int GetServerCount()
        {
            return ServerGrid.Items.Count;
        }

        public List<(string, string, string)> GetServerList()
        {
            var list = new List<(string, string, string)>();

            for (int i = 0; i < ServerGrid.Items.Count; i++)
            {
                var server = (ServerTable)ServerGrid.Items[i];
                list.Add((server.ID, server.Status, server.Name));
            }

            return list;
        }

        /// <summary>The servers with these IDs, "0" stands for all servers</summary>
        public List<(string, string, string)> GetServerList(List<string> serverIds)
        {
            return GetServerList().Where(server => Permissions.CanControl(serverIds, server.Item1)).ToList();
        }

        public bool IsServerExist(string serverId)
        {
            for (int i = 0; i < ServerGrid.Items.Count; i++)
            {
                var server = (ServerTable)ServerGrid.Items[i];
                if (server.ID == serverId) { return true; }
            }

            return false;
        }

        public ServerStatus GetServerStatus(string serverId)
        {
            return GetServerMetadata(serverId).ServerStatus;
        }

        public string GetServerName(string serverId)
        {
            var server = GetServerTableById(serverId);
            return server?.Name ?? string.Empty;
        }

        public ServerTable GetServerTableById(string serverId)
        {
            for (int i = 0; i < ServerGrid.Items.Count; i++)
            {
                var server = (ServerTable)ServerGrid.Items[i];
                if (server.ID == serverId) { return server; }
            }

            return null;
        }

        public async Task<bool> StartServerById(string serverId, string adminID, string adminName)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return false; }

            DiscordBotLog($"Discord: Receive START action | {adminName} ({adminID})");
            await GameServer_Start(server);
            return GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started;
        }

        public async Task<bool> StopServerById(string serverId, string adminID, string adminName)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return false; }

            DiscordBotLog($"Discord: Receive STOP action | {adminName} ({adminID})");
            await GameServer_Stop(server);
            return GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped;
        }

        public async Task<bool> RestartServerById(string serverId, string adminID, string adminName)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return false; }

            DiscordBotLog($"Discord: Receive RESTART action | {adminName} ({adminID})");
            await GameServer_Restart(server);
            return GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started;
        }

        public Task<(bool Sent, string Answer)> SendCommandById(string serverId, string command, string adminID, string adminName, int waitForDataInMs = 0)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return Task.FromResult((false, string.Empty)); }

            DiscordBotLog($"Discord: Receive SEND action | {adminName} ({adminID}) | {command}");
            return SendCommandAsync(server, command, waitForDataInMs);
        }

        public async Task<bool> BackupServerById(string serverId, string adminID, string adminName)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return false; }

            DiscordBotLog($"Discord: Receive BACKUP action | {adminName} ({adminID})");
            return await GameServer_Backup(server);
        }

        public async Task<bool> UpdateServerById(string serverId, string adminID, string adminName)
        {
            var server = GetServerTableById(serverId);
            if (server == null) { return false; }

            DiscordBotLog($"Discord: Receive UPDATE action | {adminName} ({adminID})");
            return await GameServer_Update(server);
        }

        private void Switch_DiscordBotAutoStart_Click(object sender, RoutedEventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue("DiscordBotAutoStart", MahAppSwitch_DiscordBotAutoStart.IsOn.ToString());
            }
        }

        private void Button_DiscordBotInvite_Click(object sender, RoutedEventArgs e)
        {
            string inviteLink = g_DiscordBot.GetInviteLink();
            if (!string.IsNullOrWhiteSpace(inviteLink))
            {
                Process.Start(new ProcessStartInfo(g_DiscordBot.GetInviteLink()) { UseShellExecute = true });
            }
        }
        #endregion

        /// <summary>Hide others Flyout and toggle the flyout</summary>
        /// <param name="flyout"></param>
        private void ToggleMahappFlyout(Flyout flyout)
        {
            MahAppFlyout_DiscordAlert.IsOpen = flyout == MahAppFlyout_DiscordAlert && !MahAppFlyout_DiscordAlert.IsOpen;
            MahAppFlyout_EditConfig.IsOpen = flyout == MahAppFlyout_EditConfig && !MahAppFlyout_EditConfig.IsOpen;
            MahAppFlyout_ImportGameServer.IsOpen = flyout == MahAppFlyout_ImportGameServer && !MahAppFlyout_ImportGameServer.IsOpen;
            MahAppFlyout_InstallGameServer.IsOpen = flyout == MahAppFlyout_InstallGameServer && !MahAppFlyout_InstallGameServer.IsOpen;
            MahAppFlyout_ManageAddons.IsOpen = flyout == MahAppFlyout_ManageAddons && !MahAppFlyout_ManageAddons.IsOpen;
            MahAppFlyout_RestoreBackup.IsOpen = flyout == MahAppFlyout_RestoreBackup && !MahAppFlyout_RestoreBackup.IsOpen;
            MahAppFlyout_SetAffinity.IsOpen = flyout == MahAppFlyout_SetAffinity && !MahAppFlyout_SetAffinity.IsOpen;
            MahAppFlyout_Settings.IsOpen = flyout == MahAppFlyout_Settings && !MahAppFlyout_Settings.IsOpen;
            MahAppFlyout_ViewPlugins.IsOpen = flyout == MahAppFlyout_ViewPlugins && !MahAppFlyout_ViewPlugins.IsOpen;
        }

        private void HamburgerMenu_ItemClick(object sender, ItemClickEventArgs e)
        {
            HamburgerMenuControl.IsPaneOpen = false;

            hMenu_Home.Visibility = (HamburgerMenuControl.SelectedIndex == 0) ? Visibility.Visible : Visibility.Hidden;
            hMenu_Dashboard.Visibility = (HamburgerMenuControl.SelectedIndex == 1) ? Visibility.Visible : Visibility.Hidden;
            hMenu_Discordbot.Visibility = (HamburgerMenuControl.SelectedIndex == 2) ? Visibility.Visible : Visibility.Hidden;

            if (HamburgerMenuControl.SelectedIndex == 2)
            {
                label_DiscordBotCommands.Content = DiscordBot.Configs.GetCommandsList();
                button_DiscordBotPrefixEdit.Content = "Edit";
                textBox_DiscordBotPrefix.IsEnabled = false;
                textBox_DiscordBotPrefix.Text = DiscordBot.Configs.GetBotPrefix();
                textBox_DiscordBotName.Text = DiscordBot.Configs.GetBotName();

                button_DiscordBotTokenEdit.Content = "Edit";
                textBox_DiscordBotToken.IsEnabled = false;
                textBox_DiscordBotToken.Text = DiscordBot.Configs.GetBotToken();
                //textBox_DiscordBotDashboard.Text = DiscordBot.Configs.GetDashboardChannel();
                //numericUpDown_DiscordRefreshRate.Value = DiscordBot.Configs.GetDashboardRefreshRate();

                Refresh_DiscordBotAdminList(listBox_DiscordBotAdminList.SelectedIndex);

                if (listBox_DiscordBotAdminList.Items.Count > 0 && listBox_DiscordBotAdminList.SelectedItem == null)
                {
                    listBox_DiscordBotAdminList.SelectedItem = listBox_DiscordBotAdminList.Items[0];
                }
            }
        }

        private async void HamburgerMenu_OptionsItemClick(object sender, ItemClickEventArgs e)
        {
            if (HamburgerMenuControl.SelectedOptionsIndex == 0)
            {
                ToggleMahappFlyout(MahAppFlyout_ViewPlugins);
            }
            else if (HamburgerMenuControl.SelectedOptionsIndex == 1)
            {
                ToggleMahappFlyout(MahAppFlyout_Settings);
            }

            HamburgerMenuControl.SelectedOptionsIndex = -1;

            await Task.Delay(1); // Delay 0.001 sec due to UI not sync
            if (hMenu_Home.Visibility == Visibility.Visible)
            {
                HamburgerMenuControl.SelectedIndex = 0;
            }
            else if (hMenu_Dashboard.Visibility == Visibility.Visible)
            {
                HamburgerMenuControl.SelectedIndex = 1;
            }
            else if (hMenu_Discordbot.Visibility == Visibility.Visible)
            {
                HamburgerMenuControl.SelectedIndex = 2;
            }
        }

        private async void HamburgerMenu_Loaded(object sender, RoutedEventArgs e)
        {
            HamburgerMenuControl.Visibility = Visibility.Visible;
            hMenu_Home.Visibility = Visibility.Visible;
            hMenu_Dashboard.Visibility = Visibility.Hidden;
            hMenu_Discordbot.Visibility = Visibility.Hidden;

            await Task.Delay(1); // Delay 0.001 sec due to a bug
            HamburgerMenuControl.SelectedIndex = 0;
        }

        private void Button_AutoScroll_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            _serverMetadata[int.Parse(server.ID)].AutoScroll = !GetServerMetadata(server.ID).AutoScroll;
            Button_AutoScroll.Content = GetServerMetadata(server.ID).AutoScroll ? "Auto scroll: on" : "Auto scroll: off";
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.AutoScroll, GetServerMetadata(server.ID).AutoScroll ? "1" : "0");
        }

        /** 
         * Updates the Crontab Gui Element for the next time it a restart scedule will trigger. It is not necesarly the one set in the gui if you set up other restart crontabs
         * You can not call this from any onther thread than the main one. Anything accessing GUI components besides Main thread will immediatly kill that thread without exception or trace
         */
        public void UpdateCrontabTime(string id, DateTime? next)
        {
            var currentRow = (ServerTable)ServerGrid.SelectedItem;
            if (currentRow?.ID == id)
            {
                RefreshSchedule(GetServerMetadata(id).CrontabFormat, next);
            }
        }
    }
}

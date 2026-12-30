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
using WindowsGSM.Core;
using WindowsGSM.Functions;
using static WindowsGSM.Functions.NativeWindow;
using WindowsGSM.GameServer.Query;
using WindowsGSM.Installer;
using Label = System.Windows.Controls.Label;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;

namespace WindowsGSM
{
    public partial class MainWindow : MetroWindow
    {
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
            public const string LookForUpdates = "LookForUpdates";
        }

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

        private readonly NotifyIcon notifyIcon;
        private Process Installer;

        private readonly List<System.Windows.Controls.CheckBox> _checkBoxes = new List<System.Windows.Controls.CheckBox>();

        private readonly DiscordBot.Bot g_DiscordBot = new DiscordBot.Bot();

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

        protected override async void OnClosing(CancelEventArgs e)
        {
            if (e.Cancel || Core.Closed)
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
            if (Core.Closing)
            {
                string waiting = string.Join("\n", servers.Where(s => GetServerMetadata(s.ID).ServerStatus != ServerStatus.Stopped).Select(s => $"{s.Name} ({s.Status})"));
                if (await Ask(CLOSE_NOW_TITLE, string.Format(CLOSE_NOW_TEXT, waiting), "Close now", "Keep waiting", true))
                {
                    await CloseNow();
                }
                return;
            }

            var busy = servers.Where(s => IsWorkingOnFiles(GetServerMetadata(s.ID).ServerStatus)).ToList();
            if (busy.Count > 0 || AddingServer != null)
            {
                string names = string.Join("\n", busy.Select(s => $"{s.Name} ({s.Status})").Concat(new[] { AddingServer }.Where(s => s != null)));
                if (!await Ask(CLOSE_BUSY_TITLE, string.Format(CLOSE_BUSY_TEXT, names), "Close anyway", "Keep open", true))
                {
                    return;
                }
            }

            // One that is restarting right now is stopped too
            int running = servers.Count(s => GetServerMetadata(s.ID).ServerStatus != ServerStatus.Stopped && !busy.Contains(s));
            if (running > 0)
            {
                string message = running == 1 ? CLOSE_RUNNING_ONE_TEXT : string.Format(CLOSE_RUNNING_TEXT, running);
                if (!await Ask(CLOSE_RUNNING_TITLE, message, "Stop and close", "Cancel", true))
                {
                    return;
                }
            }

            Core.Closing = true;
            _updateRunning?.Cancel(); // an update that still waits would open WindowsGSM again
            do
            {
                await Core.StopAll();

                // A server may still be starting, or stopping since before the click
                await Task.Delay(500);
            }
            while (_updateRunning != null || ServerGrid.Items.Cast<ServerTable>().Any(s => GetServerMetadata(s.ID).ServerStatus != ServerStatus.Stopped && !busy.Contains(s)));

            await CloseNow();
        }

        // A question with buttons that say what they do. Windows message boxes put "Ja" and "Nein" under an English question.
        // careful: Enter answers with no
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

        // The server that is being installed or imported. It isn't in the list yet. Null if there is none.
        private string AddingServer =>
            progressbar_InstallProgress.IsIndeterminate ? $"{textbox_InstallServerName.Text} (Installing)"
            : progressbar_ImportProgress.IsIndeterminate ? $"{textbox_ImportServerName.Text} (Importing)"
            : null;

        private static bool IsWorkingOnFiles(ServerStatus status)
        {
            return status == ServerStatus.Updating || status == ServerStatus.Backuping || status == ServerStatus.Restoring || status == ServerStatus.Deleting;
        }

        private async Task CloseNow()
        {
            if (Core.Closed) { return; }
            Core.Closed = true;

            // An install goes nowhere without WindowsGSM
            if (progressbar_InstallProgress.IsIndeterminate && Installer != null) { ServerStop.Kill(Installer); }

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

        private IntPtr HandleMessages(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 0x0112 == WM_SYSCOMMAND, 'Window' command message.
            // 0xF020 == SC_MINIMIZE, command to minimize the window.
            if (msg == 0x0112 && ((int)wParam & 0xFFF0) == 0xF020)
            {
                // goes to the tray instead, same as Hide
                NotifyIcon_MouseClick(null, null);
                handled = true;
            }

            return IntPtr.Zero;
        }

        public MainWindow(bool showCrashHint)
        {
            var splashScreen = new SplashScreen("Images/SplashScreen.png");
            splashScreen.Show(false, true);

            InitializeComponent();
            this.SourceInitialized += new EventHandler(OnSourceInitialized);

            Title = $"{AppInfo.Name} {WGSM_VERSION}";
            ApplyAppName();

            splashScreen.Close(new TimeSpan(0, 0, 1));

            ThemeManager.Current.Themes.Select(t => Path.GetExtension(t.Name).Trim('.')).Distinct().OrderBy(x => x).ToList().ForEach(delegate (string name) { comboBox_Themes.Items.Add(name); });

            for (int i = 0; i <= 5; i++)
            {
                comboBox_ProcessPriority.Items.Add(Functions.CPU.Priority.GetPriorityByInteger(i));
            }

            Core = new ServerCore(work => System.Windows.Application.Current?.Dispatcher.Invoke(work));
            ListenToCore();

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
            MahAppSwitch_AppUpdate.IsOn = (key.GetValue(RegistryKeyName.LookForUpdates) ?? true).ToString() == "True";
            MahAppSwitch_DiscordBotAutoStart.IsOn = (key.GetValue(RegistryKeyName.DiscordBotAutoStart) ?? false).ToString() == "True";
            string color = (key.GetValue(RegistryKeyName.ThemeColor) ?? string.Empty).ToString();
            comboBox_Themes.SelectionChanged -= ComboBox_Themes_SelectionChanged;
            comboBox_Themes.SelectedItem = comboBox_Themes.Items.Contains(color) ? color : DEFAULT_THEME;
            comboBox_Themes.SelectionChanged += ComboBox_Themes_SelectionChanged;

            // double.Parse could throw here after a change of the Windows locale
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

                    try { GetServerMetadata(server.ID).Process?.ProcessorAffinity = Functions.CPU.Affinity.GetAffinityIntPtr(priority); }
                    catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { } // Just ended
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

            _ = Task.Run(() => DirectoryManagement.DeleteLeftovers(Path.Combine(WGSM_PATH, "servers")));

            Core.LoadServers();

            if (ServerGrid.Items.Count > 0)
            {
                ServerGrid.SelectedItem = ServerGrid.Items[0];
            }

            Core.PickUpServers();

            if (showCrashHint)
            {
                string logFile = $"CRASH_{DateTime.Now:yyyyMMdd}.log";
                Log("System", $"{AppInfo.ShortName} crashed unexpectedly, please view the crash log {logFile}");
            }

            LimitPrivateFiles();

            Core.AutoStart();

            StartConsoleRefresh();

            StartServerTableRefresh();

            StartDashBoardRefresh();

            Core.StartIpCheck();

            StartAppUpdateCheck();
        }

        private async void LimitPrivateFiles()
        {
            foreach (string notice in await Task.Run(() => PrivateFiles.Protect(WGSM_PATH)))
            {
                Log("System", $"[NOTICE] {notice}");
            }
        }

        public void AddGamesToComboBox()
        {
            comboBox_InstallGameServer.Items.Clear();
            comboBox_ImportGameServer.Items.Clear();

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

                // A game whose server isn't delivered anymore can't be installed. An existing folder can still be imported.
                if (!Functions.RetiredGames.Contains(row.Name))
                    comboBox_InstallGameServer.Items.Add(row);
                comboBox_ImportGameServer.Items.Add(row);
            }

            label_GameServerCount.Content = $"{comboBox_InstallGameServer.Items.Count} game servers supported";
        }

        public async Task LoadPlugins(bool shouldAwait = true)
        {
            var pm = new PluginManagement();
            Core.Plugins = await pm.LoadPlugins(shouldAwait);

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
            // an install or import is running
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
                Core.LoadServers();

                Button_ImportPlugin.IsEnabled = true;
                ProgressRing_LoadPlugins.Visibility = Visibility.Collapsed;
            }
        }

        private async void RefreshPlugins_Click(object sender, RoutedEventArgs e)
        {
            // an install or import is running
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
            Core.LoadServers();

            Button_RefreshPlugins.IsEnabled = true;
            ProgressRing_LoadPlugins.Visibility = Visibility.Collapsed;
        }

        private string GetGameIcon(string game)
        {
            string icon = GameServer.Data.Icon.ResourceManager.GetString(GameServer.Data.BuiltInServers.GetName(game))
                ?? PluginsList.LastOrDefault(p => p.IsLoaded && p.FullName == game)?.GameImage
                ?? PluginManagement.DefaultPluginImage;
            return icon == PluginManagement.DefaultPluginImage ? icon.Replace("pack://application:,,,", "/WindowsGSM;component") : icon;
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
                    _consoleView.Debug = metadata.ConsoleDebug;
                    _consoleView.Show(metadata.ServerConsole.Lines, metadata.AutoScroll);
                }
                RefreshConsoleHint();

                // once a second: how each game's lines are sorted, the numbers in the list and above the console
                if (pass % 10 != 0) { continue; }

                // The list shows the errors that are news: the ones since that server's console was last on screen.
                // A minimized or hidden window shows no console, so nothing counts as seen.
                bool looking = console.IsVisible && WindowState != WindowState.Minimized;
                foreach (ServerTable server in ServerGrid.Items.Cast<ServerTable>())
                {
                    ConsoleLines lines = GetServerMetadata(server.ID).ServerConsole.Lines;
                    lines.Rules = ConsoleRules.For(server.Game);
                    if (looking && ReferenceEquals(server, row)) { lines.Seen(); }
                    server.Errors = lines.NewErrors;
                }

                RefreshConsoleCounts();
            }
        }

        // the numbers behind Errors and Warnings, each with a cross while there's something to reset
        private void RefreshConsoleCounts()
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            ConsoleLines lines = row == null ? null : GetServerMetadata(row.ID).ServerConsole.Lines;
            int errors = lines?.Errors ?? 0;
            int warnings = lines?.Warnings ?? 0;
            textBlock_ConsoleErrors.Text = ServerTable.ErrorCount(errors);
            textBlock_ConsoleWarnings.Text = ServerTable.ErrorCount(warnings);
            button_ResetErrors.Visibility = errors > 0 ? Visibility.Visible : Visibility.Collapsed;
            button_ResetWarnings.Visibility = warnings > 0 ? Visibility.Visible : Visibility.Collapsed;
            // Room for the cross inside the tab
            filter_ConsoleErrors.Padding = new Thickness(7, 0, errors > 0 ? 25 : 7, 0);
            filter_ConsoleWarnings.Padding = new Thickness(7, 0, warnings > 0 ? 25 : 7, 0);
        }

        private void Button_ResetConsoleCount_Click(object sender, RoutedEventArgs e)
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            if (row == null) { return; }

            bool errors = ReferenceEquals(sender, button_ResetErrors);
            ConsoleLines lines = GetServerMetadata(row.ID).ServerConsole.Lines;
            if (errors) { lines.ResetErrors(); } else { lines.ResetWarnings(); }

            // The cross is gone in a moment, so the keyboard goes on from the button next to it
            if (((UIElement)sender).IsKeyboardFocused) { (errors ? filter_ConsoleErrors : filter_ConsoleWarnings).Focus(); }
            RefreshConsoleCounts();
        }

        private void Button_ConsoleDebug_Click(object sender, RoutedEventArgs e)
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            if (row == null) { return; }

            ServerMetadata metadata = GetServerMetadata(row.ID);
            metadata.ConsoleDebug = !metadata.ConsoleDebug;
            button_ConsoleDebug.Content = metadata.ConsoleDebug ? "Debug: on" : "Debug: off";
            ServerConfig.SetSetting(row.ID, ServerConfig.SettingName.ConsoleDebug, metadata.ConsoleDebug ? "1" : "0");
        }

        private void ConsoleFilter_Checked(object sender, RoutedEventArgs e)
        {
            // The first button is checked while the window is still being built
            if (_consoleView == null) { return; }

            _consoleView.Filter = ReferenceEquals(sender, filter_ConsoleErrors) ? ConsoleKind.Error
                : ReferenceEquals(sender, filter_ConsoleWarnings) ? ConsoleKind.Warning
                : ReferenceEquals(sender, filter_ConsoleNetwork) ? ConsoleKind.Network
                : ReferenceEquals(sender, filter_ConsolePlayers) ? ConsoleKind.Player
                : ReferenceEquals(sender, filter_ConsoleDebug) ? ConsoleKind.Debug
                : ConsoleKind.Other;
        }

        private void Textbox_ConsoleSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_consoleView != null) { _consoleView.Search = textbox_ConsoleSearch.Text; }
            if (button_ConsoleSearchClear == null) { return; }

            bool searching = textbox_ConsoleSearch.Text.Length > 0;
            button_ConsoleSearchClear.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
            textbox_ConsoleSearch.Padding = new Thickness(4, 0, searching ? 24 : 4, 0); // The cross lies in the box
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
                await Task.Run(() => system.GetCPUStaticInfo());
                dashboard_cpu_type.Content = system.CPUType;

                await Task.Run(() => system.GetRAMStaticInfo());
                dashboard_ram_type.Content = system.RAMType;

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

                    int startedCount = Core.RunningCount;
                    dashboard_started_bar.Value = ServerGrid.Items.Count == 0 ? 0 : startedCount * 100.0 / ServerGrid.Items.Count;
                    dashboard_started_bar.Value = (dashboard_started_bar.Value > 100.0) ? 100.0 : dashboard_started_bar.Value;
                    dashboard_started_usage.Content = $"{string.Format("{0:0.00}", dashboard_started_bar.Value)}%";
                    dashboard_started_ratio.Content = $"{startedCount}/{ServerGrid.Items.Count}";

                    dashboard_players_count.Content = Core.PlayerCount.ToString();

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

        private void Refresh_DashBoard_LiveChart()
        {
            // List<(ServerType, PlayerCount)> Example: ("Ricochet Dedicated Server", 0)
            List<(string, int)> typePlayers = ServerGrid.Items.Cast<ServerTable>()
                .Where(s => s.Status == "Started" && s.Maxplayers != null && s.Maxplayers.Contains("/"))
                .Select(s => (type: s.Game, players: int.TryParse(s.Maxplayers.Split('/')[0], out int count) ? count : 0))
                .GroupBy(s => s.type)
                .Select(s => (type: s.Key, players: s.Sum(p => p.players)))
                .ToList();

            // adjust the max of the Y axis to the player count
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

        // Statistics and crash posts to a foreign Discord channel are gone since 1.25.5.0. Older versions and the
        // original share the registry key and send when the value is missing, so it's set to off, not deleted.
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

                    textbox_servercommand.IsEnabled = !ServerCore.OutOfReach(GetServerMetadata(row.ID));
                    button_servercommand.IsEnabled = textbox_servercommand.IsEnabled;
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
                TextBoxHelper.SetWatermark(textbox_servercommand, !_selectedTakesCommands ? "This game takes no commands"
                    : textbox_servercommand.IsEnabled ? "Type a command"
                    : ServerCore.OutOfReach(GetServerMetadata(row.ID)) ? "Commands work again once you restart the server here" : "Commands work once the server is running");
                bool allowsEmbedConsole = gameServer != null && gameServer.AllowsEmbedConsole; // null while its plugin is missing
                switch_embedconsole.IsEnabled = allowsEmbedConsole;
                switch_embedconsole.IsOn = allowsEmbedConsole && GetServerMetadata(row.ID).EmbedConsole;
                Button_AutoScroll.Content = GetServerMetadata(row.ID).AutoScroll ? "Auto scroll: on" : "Auto scroll: off";
                button_ConsoleDebug.Content = GetServerMetadata(row.ID).ConsoleDebug ? "Debug: on" : "Debug: off";
                RefreshConsoleCounts();

                switch_autorestart.IsOn = GetServerMetadata(row.ID).AutoRestart;
                switch_restartcrontab.IsOn = GetServerMetadata(row.ID).RestartCrontab;
                switch_autostart.IsOn = GetServerMetadata(row.ID).AutoStart;
                switch_autoupdate.IsOn = GetServerMetadata(row.ID).AutoUpdate;
                switch_updateonstart.IsOn = GetServerMetadata(row.ID).UpdateOnStart;
                switch_backuponstart.IsOn = GetServerMetadata(row.ID).BackupOnStart;
                switch_restartonhang.IsEnabled = ServerCore.CanDetectHang(gameServer);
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

        // The IDs a running install and import have. Their folders can still be empty.
        private string _installingId, _importingId;

        // never an ID that still has files or backups of an earlier server
        private ServerConfig GetFreeServer(bool log = true)
        {
            int id = ServerIds.FindFree(WGSM_PATH, MAX_SERVER, (skipped, use) =>
            {
                if (!log) { return; }
                Log(skipped.ToString(), use == ServerIds.Use.HoldsBackups
                    ? $"[NOTICE] The folder backups\\{skipped} still holds backups of a server that is no longer in the list. A new server does not get this ID, so those backups stay as they are. {AppInfo.ShortName} uses the next free ID."
                    : $"[NOTICE] The folder servers\\{skipped} holds files but no WindowsGSM.cfg, so it is not in the list. {AppInfo.ShortName} leaves it as it is and uses the next free ID.");
            }, progressbar_InstallProgress.IsIndeterminate ? _installingId : null, progressbar_ImportProgress.IsIndeterminate ? _importingId : null);

            return id == 0 ? null : new ServerConfig(id.ToString());
        }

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

            textbox_InstallServerName.IsEnabled = false;
            comboBox_InstallGameServer.IsEnabled = false;
            progressbar_InstallProgress.IsIndeterminate = true;
            textblock_InstallProgress.Text = "Installing";
            button_Install.IsEnabled = false;
            textbox_InstallLog.Text = string.Empty;

            string servername = textbox_InstallServerName.Text;
            string servergame = selectedgame.Name;

            _installingId = newServerConfig.ServerID;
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
                    // wait for the installer to exit, e.g. steamcmd.exe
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

                            // right after updating itself SteamCMD can also report success without having loaded a single file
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

                // SteamCMD answers "Missing configuration" or loads nothing when Steam hasn't sent it the game's details yet,
                // mostly on its first run right after updating itself. Asking again helps.
                if (!missingConfiguration || attempt >= ServerCore.INSTALL_ATTEMPTS || installError != null || gameServer.IsInstallValid()) { break; }

                textbox_InstallLog.AppendText($"{Environment.NewLine}Steam has not sent the details of this game yet. That happens when SteamCMD has just updated itself. Trying again ({attempt + 1} of {ServerCore.INSTALL_ATTEMPTS}).{Environment.NewLine}{Environment.NewLine}");
                textbox_InstallLog.ScrollToEnd();
                await Task.Delay(5000);
            }

            if (installError == null && gameServer.IsInstallValid())
            {
                newServerConfig.SetData(servergame, servername, gameServer);
                newServerConfig.CreateWindowsGSMConfig();

                try
                {
                    gameServer = GameServer.Data.Class.Get(servergame, newServerConfig, PluginsList);
                    gameServer.CreateServerCFG();
                }
                catch
                {
                }

                Core.LoadServers();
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
                    // SteamCMD also reports success when Steam has no files for a game. Risk of Rain 2 since its files were taken down.
                    textblock_InstallProgress.Text = "Install failed. Steam sent no server files.";
                    textbox_InstallLog.AppendText($"{Environment.NewLine}SteamCMD reported success, but the program file of the server is not there. Steam sent no files for this game. Some servers are only offered to a Steam account that owns the game, and some are no longer offered at all.{Environment.NewLine}");
                }
                else if (Installer != null)
                {
                    textblock_InstallProgress.Text = "Install failed. " + (Installer.ExitCode == 0 ? installError : $"Exit code: {Installer.ExitCode}");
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
            }
        }

        private void Button_SetAccount_Click(object sender, RoutedEventArgs e)
        {
            var steamCMD = new Installer.SteamCMD();
            steamCMD.CreateUserDataTxtIfNotExist();
            LimitPrivateFiles();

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

            textbox_ImportServerName.IsEnabled = false;
            comboBox_ImportGameServer.IsEnabled = false;
            textbox_ServerDir.IsEnabled = false;
            button_Browse.IsEnabled = false;
            progressbar_ImportProgress.IsIndeterminate = true;
            _importingId = newServerConfig.ServerID;
            textblock_ImportProgress.Text = "Importing";

            string sourcePath = textbox_ServerDir.Text;
            string importLog = await Task.Run(() =>
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(sourcePath, importPath);

                    // copied, not moved: a move can lose files halfway, and Directory.Move doesn't work across drives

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

            newServerConfig.SetData(servergame, servername, gameServer);

            // Keep what the server has set in its own files. The first start would write a new server's values over them.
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

            Core.LoadServers();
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

            await Core.Delete(server);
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
            if (webhookUrl == null) { return; }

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
            if (message == null) { return; }

            _serverMetadata[int.Parse(server.ID)].DiscordMessage = message;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.DiscordMessage, message);
        }

        private async void Button_DiscordWebhookTest_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            int serverId = int.Parse(server.ID);
            if (!GetServerMetadata(serverId).DiscordAlert) { return; }

            await ServerAlerts.Send(server, Alert.Test);
        }

        private void Button_ServerCommand_Click(object sender, RoutedEventArgs e)
        {
            string command = textbox_servercommand.Text;
            textbox_servercommand.Text = string.Empty;

            if (string.IsNullOrWhiteSpace(command)) { return; }

            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            // 7 Days to Die only takes real key presses, they must not end up here
            textbox_servercommand.Focusable = false;
            _ = Core.SendCommand(server, command);
            textbox_servercommand.Focusable = true;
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
            ServerCore.ReadSettings(new ServerConfig(server.ID));

            await Core.Start(server);
        }

        private async void Actions_Stop_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            await Core.Stop(server);
        }

        private async void Actions_Restart_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            await Core.Restart(server);
        }

        private void Actions_Kill_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            Core.Kill(server);
        }

        private void Actions_ToggleConsole_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            Process p = GetServerMetadata(server.ID).Process;
            if (p == null) { return; }

            _serverMetadata[int.Parse(server.ID)].ShowConsole = !_serverMetadata[int.Parse(server.ID)].ShowConsole;
            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.ShowConsole, GetServerMetadata(server.ID).ShowConsole ? "1" : "0");

            WindowShowStyle style = _serverMetadata[int.Parse(server.ID)].ShowConsole ? WindowShowStyle.ShowNormal : WindowShowStyle.Hide;
            IntPtr hWnd = GetServerMetadata(server.ID).MainWindow;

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
                    await Core.Start(server);
                }
            }
        }

        private async void Actions_StartServersWithAutoStartEnabled_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Stopped && GetServerMetadata(server.ID).AutoStart)
                {
                    await Core.Start(server);
                }
            }
        }

        private async void Actions_StopAllServers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    await Core.Stop(server);
                }
            }
        }

        private async void Actions_RestartAllServers_Click(object sender, RoutedEventArgs e)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                if (GetServerMetadata(server.ID).ServerStatus == ServerStatus.Started)
                {
                    await Core.Restart(server);
                }
            }
        }

        private async void Actions_Update_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Update", $"Update {server.Name} now?", "Update", "Cancel")) { return; }

            await Core.Update(server);
        }

        private async void Actions_UpdateValidate_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Check and repair files", $"Check all files of {server.Name} and repair them? This can take a while.", "Check and repair", "Cancel")) { return; }

            await Core.Update(server, validate: true);
        }

        private async void Actions_Backup_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped) { return; }

            if (!await Ask("Backup", $"Back up {server.Name} now?", "Back up", "Cancel")) { return; }

            await Core.Backup(server);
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
                await Core.RestoreBackup(server, backup);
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

        private bool InvariantTryParse(string input, out double value)
        {
            return double.TryParse(input.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        #region Actions - Game Server

        #endregion

        // why Warn players can't be used for a server, as the line under the switch. Null if it can.
        private static string WarnPlayersObstacle(ServerMetadata metadata, object gameServer)
        {
            // RCON differs from game to game, so only a game that brings its own way counts
            if (!GameServer.Data.Class.SupportsConsoleInput(gameServer) && !ServerCore.HasOwnRcon(gameServer)) { return "This game takes no commands"; }

            return PlayerWarning.GetTemplate(metadata.WarnCommand, gameServer).Length == 0 ? "Set a command in Edit config" : null;
        }

        // The rows update themselves. Only a list sorted by a column has to be sorted again.
        private void RefreshSortedList()
        {
            if (ServerGrid.Items.SortDescriptions.Count > 0)
            {
                ServerGrid.Items.Refresh();
            }
        }

        private void RefreshSummary()
        {
            var servers = ServerGrid.Items.Cast<ServerTable>().ToList();
            int players = Core.PlayerCount;

            textBlock_Summary.Text = $"{Core.RunningCount} of {servers.Count} running, {players} {(players == 1 ? "player" : "players")}";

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
            bool onlyDebug = row != null && !empty && _consoleView != null && _consoleView.HidesDebugOnly;
            panel_ConsoleHint.Visibility = empty || nothingFound || onlyDebug ? Visibility.Visible : Visibility.Collapsed;
            if (onlyDebug)
            {
                textBlock_ConsoleHintTitle.Text = "Only debug lines so far.";
                textBlock_ConsoleHintText.Text = "Turn on Debug in the header or pick the Debug filter to see them.";
                return;
            }
            if (nothingFound)
            {
                string kind = _consoleView.Filter == ConsoleKind.Error ? "errors"
                    : _consoleView.Filter == ConsoleKind.Warning ? "warnings"
                    : _consoleView.Filter == ConsoleKind.Network ? "network lines"
                    : _consoleView.Filter == ConsoleKind.Player ? "player lines"
                    : _consoleView.Filter == ConsoleKind.Debug ? "debug lines"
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
        private async void Tools_GlobalServerListCheck_Click(object sender, RoutedEventArgs e)
        {
            var row = (ServerTable)ServerGrid.SelectedItem;
            if (row == null) { return; }

            if (row.Game == GameServer.MCPE.FullName || row.Game == GameServer.MC.FullName)
            {
                Log(row.ID, $"This feature is not applicable on {row.Game}");
                return;
            }

            string publicIP = await Task.Run(() => ServerCore.GetPublicIP());
            if (publicIP == null)
            {
                Log(row.ID, "Failed to check. Reason: Failed to get the public ip.");
                return;
            }

            string queryPort = Core.QueryPortInUse(row);
            string messageText = $"Server name: {row.Name}\nPublic IP: {publicIP}\nQuery port: {queryPort}";
            bool? listed = await Task.Run(() => GlobalServerList.IsServerOnSteamServerList(publicIP, queryPort));
            if (listed == null)
            {
                Log(row.ID, "Failed to check. Reason: Steam didn't answer.");
            }
            else if (listed == true)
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

        // exists: null if the game doesn't support the addon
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

            Process p = GetServerMetadata(server.ID).Process;
            if (p == null) { return; }

            try { Functions.CPU.Priority.SetProcessWithPriority(p, priority); }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { } // Just ended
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

            // empty = the game's default, shown as a hint in the field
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

            Core.LoadServers();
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
                if (gameServer == null || !await Core.UpdateFirewall(server, (string)gameServer.StartPath))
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
            if (crontabFormat == null) { return; }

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

            // Fix the windows cannot toggle issue because of LoadServers
            await Task.Delay(1);

            if (ShowActivated)
            {
                Core.LoadServers();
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
                    Core.LogBot($"Discord Bot stopped. Reason: {reason}");
                    bool enabled = switch_DiscordBot.IsEnabled;
                    switch_DiscordBot.IsEnabled = false; // It is already stopped
                    switch_DiscordBot.IsOn = button_DiscordBotInvite.IsEnabled = false;
                    switch_DiscordBot.IsEnabled = enabled;
                });
                Core.LogBot("Discord Bot is connecting.");
                await g_DiscordBot.Start();
            }
            else
            {
                await g_DiscordBot.Stop();
                Core.LogBot("Discord Bot stopped.");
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


        private async void Button_DiscordBotAddID_Click(object sender, RoutedEventArgs e)
        {
            var settings = new MetroDialogSettings
            {
                AffirmativeButtonText = "Add"
            };

            string newAdminID = (await this.ShowInputAsync("Add admin", "Enter the Discord user ID of the admin. In the next step you choose the servers.\n\nEnter 0 to give permissions to everyone who can write in the bot channel.", settings))?.Trim();
            if (string.IsNullOrEmpty(newAdminID)) { return; }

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
            if (newServerIds == null) { return; }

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

        // hides the other flyouts and toggles this one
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

            await Task.Delay(1); // 1 ms, the UI isn't in sync otherwise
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

            await Task.Delay(1); // 1 ms, because of a bug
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

    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using MahApps.Metro.Controls.Dialogs;
using Microsoft.Win32;
using WindowsGSM.Functions;

namespace WindowsGSM
{
    // The update of WindowsGSM itself: the bar above the server list and the way from the click to the new version.
    // The download is in AppUpdate, the swap in AppUpdateWatcher.
    public partial class MainWindow
    {
        // {0} new version, {1} this version, {2} what it waits for or what went wrong
        private const string UPDATE_OFFER = "Version {0} is out, you have {1}. Your servers keep running during the update.";
        private const string UPDATE_LOADING = "Downloading version {0}, {1}%";
        private const string UPDATE_BUSY = "Version {0} is ready. Waiting for {2}.";
        private const string UPDATE_PLANNED = "Version {0} is ready. It installs after {2} restarts.";
        private const string UPDATE_NOW = "Installing version {0}. This window closes and comes back in a few seconds.";
        private const string UPDATE_DONE = "You now have version {0}.";
        private const string UPDATE_FAILED = "Version {0} couldn't be installed, you still have {1}. {2}";

        // Players of a server that restarts soon get one break, not two things at once
        private static readonly TimeSpan BeforeRestart = TimeSpan.FromMinutes(15);

        private static Version MyVersion => System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;

        private AppUpdate.Release _newVersion;
        private CancellationTokenSource _updateRunning; // from the click until the window closes
        private bool _updateAnyway;

        private void ShowUpdateBar(string text, params System.Windows.Controls.Button[] buttons)
        {
            textBlock_AppUpdate.Text = text;
            foreach (var button in new[] { button_UpdateInstall, button_UpdateAnyway, button_UpdateNotes, button_UpdateCancel, button_UpdateLater })
            {
                button.Visibility = buttons.Contains(button) ? Visibility.Visible : Visibility.Collapsed;
            }
            button_UpdateLater.Content = buttons.Contains(button_UpdateInstall) ? "Later" : "Close";
            panel_AppUpdate.Visibility = Visibility.Visible;
        }

        private void HideUpdateBar() => panel_AppUpdate.Visibility = Visibility.Collapsed;

        // at the start and then once a day
        private async void StartAppUpdateCheck()
        {
            FinishAppUpdate();
            await Task.Delay(TimeSpan.FromSeconds(10));
            while (!_closed)
            {
                if (MahAppSwitch_AppUpdate.IsOn && _updateRunning == null)
                {
                    try { await LookForAppUpdate(); }
                    catch (Exception e) { Log("Update", $"Could not look for a new version. {e.Message}"); }
                }
                await Task.Delay(TimeSpan.FromDays(1));
            }
        }

        // true if there is a newer version, the bar offers it then
        private async Task<bool> LookForAppUpdate()
        {
            var release = await AppUpdate.Look(MyVersion);
            if (_updateRunning != null) { return true; }

            _newVersion = release;
            if (release != null) { ShowUpdateBar(string.Format(UPDATE_OFFER, release.Version, MyVersion), button_UpdateInstall, button_UpdateNotes, button_UpdateLater); }
            return release != null;
        }

        private async void Help_SoftwareUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (_updateRunning != null) { return; }

            string text;
            try { text = await LookForAppUpdate() ? null : $"{AppInfo.Name} is up to date."; }
            catch (Exception) { text = "Could not check for a new version. Try again later."; }
            if (text != null) { await this.ShowMessageAsync("Software updates", text); }
        }

        private void AppUpdateNotes_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(_newVersion?.Page ?? $"{AppInfo.Releases}/tag/v{MyVersion}") { UseShellExecute = true });
        }

        private void AppUpdateLater_Click(object sender, RoutedEventArgs e) => HideUpdateBar();

        private void AppUpdateCancel_Click(object sender, RoutedEventArgs e) => _updateRunning?.Cancel();

        private void AppUpdateAnyway_Click(object sender, RoutedEventArgs e) => _updateAnyway = true;

        private async void AppUpdateInstall_Click(object sender, RoutedEventArgs e)
        {
            var release = _newVersion;
            if (release == null) { return; }

            await InstallAppVersion(release.Version.ToString(), async cancel =>
            {
                int shown = -1;
                var progress = new Progress<double>(part =>
                {
                    int percent = (int)(part * 100);
                    if (percent == shown || cancel.IsCancellationRequested) { return; }
                    shown = percent;
                    if (percent < 100) { ShowUpdateBar(string.Format(UPDATE_LOADING, release.Version, percent), button_UpdateCancel); }
                });
                ShowUpdateBar(string.Format(UPDATE_LOADING, release.Version, 0), button_UpdateCancel);
                await Task.Run(() => AppUpdate.Load(release, WGSM_PATH, progress, cancel), cancel);
            });
        }

        private async void Help_GoBack_Click(object sender, RoutedEventArgs e)
        {
            var state = AppUpdate.ReadState(WGSM_PATH);
            if (state == null || _updateRunning != null) { return; }
            if (!await Ask($"Go back to version {state.From}?", $"WindowsGSM closes and opens again as version {state.From}. Your servers keep running.", "Go back", "Cancel")) { return; }

            await InstallAppVersion(state.From, cancel => Task.Run(() =>
            {
                if (!AppUpdate.Same(AppUpdate.Hash(AppUpdate.OldExe(WGSM_PATH)), state.FromHash)) { throw new InvalidDataException("WindowsGSM.exe.old is not the version it was."); }
                File.Copy(AppUpdate.OldExe(WGSM_PATH), AppUpdate.NewExe(WGSM_PATH), true);
            }, cancel));
        }

        // Something held the new EXE, so this window runs from WindowsGSM.exe.old.
        // The next start would take the broken one, so try until it's free.
        private async void PutMyExeBack()
        {
            if (!string.Equals(Environment.ProcessPath, AppUpdate.OldExe(WGSM_PATH), StringComparison.OrdinalIgnoreCase)) { return; }

            Log("Update", "[NOTICE] Another program is using WindowsGSM.exe, so WindowsGSM is running from WindowsGSM.exe.old for now.");
            while (!_closed)
            {
                try
                {
                    await Task.Run(() => AppUpdate.SwapBack(WGSM_PATH));
                    Log("Update", "WindowsGSM.exe is back.");
                    return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                await Task.Delay(TimeSpan.FromSeconds(30));
            }
        }

        // get: puts the checked EXE next to this one as WindowsGSM.exe.new
        private async Task InstallAppVersion(string version, Func<CancellationToken, Task> get)
        {
            if (_updateRunning != null || _closing) { return; }
            _updateAnyway = false;
            _updateRunning = new CancellationTokenSource();
            CancellationToken cancel = _updateRunning.Token;
            Log("Update", $"Installing version {version}");
            try
            {
                CheckUpdateFolder();
                await get(cancel);
                string got = FileVersionInfo.GetVersionInfo(AppUpdate.NewExe(WGSM_PATH)).FileVersion;
                if (got != version) { throw new InvalidDataException($"The file is version {got ?? "unknown"}."); }
                while (true)
                {
                    await WaitForQuietMoment(version, cancel);
                    ShowUpdateBar(string.Format(UPDATE_NOW, version));
                    if (await HandOver(version)) { break; }
                }
                await CloseNow();
                return;
            }
            catch (OperationCanceledException)
            {
                Log("Update", "Canceled");
                HideUpdateBar();
            }
            catch (Exception e)
            {
                Log("Update", $"Version {version} was not installed. {e.Message}");
                ShowUpdateBar(string.Format(UPDATE_FAILED, version, MyVersion, e.Message), button_UpdateLater);
            }

            try { File.Delete(AppUpdate.NewExe(WGSM_PATH)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            _updateRunning = null;
        }

        private static void CheckUpdateFolder()
        {
            // With its DLLs next to it, it isn't the single EXE of a release
            if (!File.Exists(AppUpdate.Exe(WGSM_PATH)) || File.Exists(Path.Combine(WGSM_PATH, "WindowsGSM.dll"))) { throw new InvalidOperationException("Only the WindowsGSM.exe from the release page can update itself."); }

            long needed = new FileInfo(AppUpdate.Exe(WGSM_PATH)).Length * 3;
            if (new DriveInfo(Path.GetPathRoot(WGSM_PATH)).AvailableFreeSpace < needed) { throw new IOException($"The drive needs {needed / 1024 / 1024} MB of free space."); }
        }

        // A server that's being started, stopped, saved or updated has to be done first
        private ServerTable BusyServer()
        {
            return ServerGrid.Items.Cast<ServerTable>().FirstOrDefault(s =>
            {
                ServerStatus status = GetServerMetadata(s.ID).ServerStatus;
                return status != ServerStatus.Started && status != ServerStatus.Stopped;
            });
        }

        private ServerTable SoonRestarting()
        {
            DateTime now = DateTime.Now;
            return ServerGrid.Items.Cast<ServerTable>().FirstOrDefault(s =>
            {
                var metadata = GetServerMetadata(s.ID);
                if (metadata.ServerStatus != ServerStatus.Started) { return false; }
                if (metadata.CountingDown) { return true; }
                return metadata.RestartCrontab && _crontabManagers.TryGetValue(s.ID, out CrontabManager schedule) && schedule.NextRestart(now) <= now + BeforeRestart;
            });
        }

        private async Task WaitForQuietMoment(string version, CancellationToken cancel)
        {
            while (true)
            {
                cancel.ThrowIfCancellationRequested();
                var busy = BusyServer();
                var restarting = _updateAnyway ? null : SoonRestarting();
                if (busy == null && restarting == null && AddingServer == null) { return; }

                if (AddingServer != null) { ShowUpdateBar(string.Format(UPDATE_BUSY, version, MyVersion, AddingServer), button_UpdateCancel); }
                else if (busy != null) { ShowUpdateBar(string.Format(UPDATE_BUSY, version, MyVersion, $"{busy.Name} ({busy.Status})"), button_UpdateCancel); }
                else { ShowUpdateBar(string.Format(UPDATE_PLANNED, version, MyVersion, restarting.Name), button_UpdateAnyway, button_UpdateCancel); }
                await Task.Delay(500, cancel);
            }
        }

        // Starts the watcher. After that this window has to close. False if a server got busy in the meantime.
        private async Task<bool> HandOver(string version)
        {
            string exe = AppUpdate.Exe(WGSM_PATH), old = AppUpdate.OldExe(WGSM_PATH);
            var state = new AppUpdate.State
            {
                From = MyVersion.ToString(),
                To = version,
                Time = DateTime.Now,
                Phase = AppUpdate.Handover,
                Signal = $@"Local\WindowsGSM.Update.{Guid.NewGuid():N}",
                Running = RunningServers()
            };
            await Task.Run(() =>
            {
                state.ToHash = AppUpdate.Hash(AppUpdate.NewExe(WGSM_PATH));
                state.FromHash = AppUpdate.Hash(exe);
                File.Copy(exe, old, true);
            });

            string ready = state.Signal + ".Ready";
            using (var here = new EventWaitHandle(false, EventResetMode.ManualReset, ready))
            {
                AppUpdate.SaveState(WGSM_PATH, state);
                var start = new ProcessStartInfo(old) { WorkingDirectory = WGSM_PATH, UseShellExecute = false };
                start.ArgumentList.Add(AppUpdateWatcher.Argument);
                start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
                start.ArgumentList.Add(ready);

                using (Process watcher = Process.Start(start))
                {
                    bool there = await Task.Run(() => here.WaitOne(TimeSpan.FromMinutes(1)));
                    if (there && !_closing && BusyServer() == null && AddingServer == null)
                    {
                        // whatever ended or started while the watcher came up
                        state.Running = RunningServers();
                        AppUpdate.SaveState(WGSM_PATH, state);
                        return true;
                    }

                    if (!watcher.HasExited) { watcher.Kill(); }
                    await watcher.WaitForExitAsync(); // it holds on to WindowsGSM.exe.old
                    AppUpdate.DeleteState(WGSM_PATH);
                    if (!there) { throw new InvalidOperationException("The part that swaps the EXE didn't start."); }
                    return false;
                }
            }
        }

        private List<string> RunningServers()
        {
            return ServerGrid.Items.Cast<ServerTable>().Where(s => GetServerMetadata(s.ID).ServerStatus == ServerStatus.Started).Select(s => s.ID).ToList();
        }

        // First thing after an update: tell the watcher that this version runs, or say why the old one is back
        private async void FinishAppUpdate()
        {
            // once the window really works, not while it's still being built
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            // A virus scanner can hold the file for a moment, and the watcher waits for an answer
            var state = AppUpdate.ReadState(WGSM_PATH);
            for (int left = 20; state == null && left > 0 && AppUpdate.HasState(WGSM_PATH); left--)
            {
                await Task.Delay(500);
                state = AppUpdate.ReadState(WGSM_PATH);
            }
            if (state == null) { return; }

            string mine = MyVersion.ToString();
            bool watched = EventWaitHandle.TryOpenExisting(state.Signal ?? "-", out EventWaitHandle signal);
            using (signal)
            {
                if (state.Phase == AppUpdate.Handover && state.To == mine)
                {
                    signal?.Set(); // before anything that can go wrong, otherwise the old version comes back
                    state.Phase = AppUpdate.Done;
                    SaveDone(state);
                    Log("Update", $"Updated from {state.From} to {state.To}. The old version is still there as WindowsGSM.exe.old.");
                    _newVersion = null;
                    ShowUpdateBar(string.Format(UPDATE_DONE, mine), button_UpdateNotes, button_UpdateLater);
                    StartMissedServers(state);
                }
                else if (state.Phase == AppUpdate.Failed || (state.Phase == AppUpdate.Handover && !watched))
                {
                    // Handover without a watcher: the computer went off in the middle of it
                    string reason = state.Reason ?? "The update was interrupted.";
                    AppUpdate.DeleteState(WGSM_PATH);
                    Log("Update", $"Version {state.To} was not installed. {reason}");
                    ShowUpdateBar(string.Format(UPDATE_FAILED, state.To, mine, reason), button_UpdateLater);
                    StartMissedServers(state);
                    PutMyExeBack();
                }
            }

            if (state.Phase == AppUpdate.Done && state.To == mine && File.Exists(AppUpdate.OldExe(WGSM_PATH)) && Version.TryParse(state.From, out Version from) && from < MyVersion)
            {
                menuItem_GoBack.Header = $"Go back to version {state.From}";
                menuItem_GoBack.Visibility = Visibility.Visible;
            }
        }

        private async void SaveDone(AppUpdate.State state)
        {
            for (int left = 20; ; left--)
            {
                try { AppUpdate.SaveState(WGSM_PATH, state); return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (left == 0) { Log("Update", $"[NOTICE] Could not write update.json. {e.Message}"); return; }
                }
                await Task.Delay(500);
            }
        }

        // A server that ended in the seconds without WindowsGSM is started again, if its switch says so
        private async void StartMissedServers(AppUpdate.State state)
        {
            foreach (var server in ServerGrid.Items.Cast<ServerTable>().ToList())
            {
                var metadata = GetServerMetadata(server.ID);
                if (!state.Running.Contains(server.ID) || !metadata.AutoRestart || metadata.AutoStart || metadata.ServerStatus != ServerStatus.Stopped) { continue; }
                await GameServer_Start(server, " | Closed during the update");
            }
        }

        private void AppUpdate_IsCheckedChanged(object sender, EventArgs e)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\WindowsGSM", true))
            {
                key?.SetValue(RegistryKeyName.LookForUpdates, MahAppSwitch_AppUpdate.IsOn.ToString());
            }
        }
    }
}

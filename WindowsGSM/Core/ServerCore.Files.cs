using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM.Functions;
using WindowsGSM.GameServer.Query;
using WindowsGSM.Installer;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    public partial class ServerCore
    {
        public const int INSTALL_ATTEMPTS = 3;

        // Installs the update and waits for it. Returns what went wrong, null if nothing did.
        private async Task<string> InstallUpdate(ServerTable server, dynamic gameServer, bool validate)
        {
            for (int attempt = 1; ; attempt++)
            {
                SteamRun.Forget(server.ID);
                gameServer.Error = null; // Could still hold what an earlier look for updates said

                string custom = null;
                Task update;
                try
                {
                    update = gameServer.Update(validate, custom);
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    update = gameServer.Update(); // Games whose update takes nothing
                }

                Process steamCMD = await ServerUpdateVersion.WaitForCompletion(update);
                string error = steamCMD == null
                    ? (string)gameServer.Error
                    : SteamRun.GetError(server.ID) ?? SteamAppManifest.For(server.ID, (object)gameServer)?.GetUpdateError();

                if (string.IsNullOrWhiteSpace(error)) { return null; }
                if (attempt >= INSTALL_ATTEMPTS || !SteamRun.AskAgain(server.ID)) { return error; }

                await Task.Delay(5000);
            }
        }

        // What an update has to tell the admin, like a file of theirs that it set aside
        private void LogUpdateNotice(string serverId, dynamic gameServer)
        {
            string notice;
            try { notice = gameServer.Notice; }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return; } // Not every plugin has one
            if (string.IsNullOrWhiteSpace(notice)) { return; }
            Log(serverId, "[Notice] " + notice);
            gameServer.Notice = null;
        }

        public Task<Answer> Update(ServerTable server, Sender by, bool validate = false)
        {
            return Do(server, validate ? Job.Repair : Job.Update, by, async operation =>
            {
                bool done = await RunUpdate(server, validate: validate);
                SetState(server, ServerStatus.Stopped);
                return done;
            });
        }

        // The server stays on "Updating", what comes next is up to the caller
        private async Task<bool> RunUpdate(ServerTable server, string notes = "", bool validate = false)
        {
            Log(server.ID, validate ? "Action: Check and repair files" : "Action: Update" + notes);
            SetState(server, ServerStatus.Updating);
            BeginUpdate(server);

            string error;
            try
            {
                dynamic gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), Plugins);
                if (gameServer == null) { throw new InvalidOperationException($"The plugin for {server.Game} is missing or failed to load. Check it under Plugins."); }

                string localVersion = gameServer.GetLocalBuild();
                if (string.IsNullOrWhiteSpace(localVersion) && !validate) { Log(server.ID, $"[NOTICE] {gameServer.Error}"); }
                long asked = Environment.TickCount64;
                string remoteVersion = await gameServer.GetRemoteBuild();
                // The update would only hang for as long once more, and the server is off
                if (string.IsNullOrWhiteSpace(remoteVersion) && SteamRun.HungSince(asked)) { throw new TimeoutException(SteamRun.Hanging); }
                if (string.IsNullOrWhiteSpace(remoteVersion) && !validate) { Log(server.ID, $"[NOTICE] {gameServer.Error}"); }
                if (!validate) { Log(server.ID, $"Checking: Version ({localVersion}) => ({remoteVersion})"); }

                error = await InstallUpdate(server, gameServer, validate);

                SteamAppManifest manifest = SteamAppManifest.For(server.ID, (object)gameServer);
                if (validate && manifest != null && manifest.RetireIfStuck())
                {
                    Log(server.ID, "[NOTICE] Steam no longer provides the installed build. Checking all files against the current build.");
                    error = await InstallUpdate(server, gameServer, true);
                    manifest.FinishRepair();
                }

                if (error == null)
                {
                    remoteVersion = ServerUpdateVersion.InstalledOrReported(gameServer, remoteVersion);
                    Log(server.ID, validate ? $"Server: Files checked ({remoteVersion})" : $"Server: Updated ({remoteVersion})");
                    LogUpdateNotice(server.ID, gameServer);
                }
            }
            catch (Exception e)
            {
                error = e.Message;
            }
            EndUpdate(server, error == null);

            if (error != null)
            {
                Log(server.ID, "Server: Failed to update");
                Log(server.ID, "[ERROR] " + error);
                if (notes.Length > 0) { await SendUpdateFailedAlert(server); } // Nobody clicked, so nobody is watching
            }

            return error == null;
        }

        public Task<Answer> Backup(ServerTable server, Sender by)
        {
            return Do(server, Job.Backup, by, async operation =>
            {
                bool done = await RunBackup(server);
                SetState(server, ServerStatus.Stopped);
                return done;
            });
        }

        // The server stays on "Backing up", what comes next is up to the caller
        private async Task<bool> RunBackup(ServerTable server, string notes = "")
        {
            Log(server.ID, "Action: Backup" + notes);
            SetState(server, ServerStatus.Backuping);

            ServerBackup.Result result;
            try
            {
                await EndAllRunningProcess(server.ID);
                await Task.Delay(1000);
                if (await FindLeftOver(server.ID) is string leftOver) { throw new IOException(leftOver); }

                var backupConfig = new BackupConfig(server.ID);
                string backupLocation = string.IsNullOrWhiteSpace(backupConfig.BackupLocation) ? ServerPath.GetBackups(server.ID) : backupConfig.BackupLocation;
                string serverFolder = ServerPath.GetServers(server.ID);
                if (backupConfig.Unreadable) { throw new IOException(backupConfig.Problem); } // it may name more folders to save
                if (backupConfig.Problem != null) { Log(server.ID, $"[NOTICE] {backupConfig.Problem} No older backup is deleted this time."); }

                // Saves that the game keeps outside the server folder
                var outside = new List<string>();
                object gameServer = GameServer.Data.Class.Get(server.Game, new ServerConfig(server.ID), Plugins);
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

            return result.Success;
        }

        public Task<Answer> RestoreBackup(ServerTable server, Sender by, string backupFile)
        {
            return Do(server, Job.Restore, by, operation => RunRestore(server, backupFile), detail: backupFile);
        }

        private async Task<bool> RunRestore(ServerTable server, string backupFile)
        {
            Log(server.ID, "Action: Restore Backup");
            SetState(server, ServerStatus.Restoring);

            ServerBackup.Result result;
            try
            {
                var backupConfig = new BackupConfig(server.ID);
                if (backupConfig.Unreadable) { throw new IOException(backupConfig.Problem); }
                string backupLocation = string.IsNullOrWhiteSpace(backupConfig.BackupLocation) ? ServerPath.GetBackups(server.ID) : backupConfig.BackupLocation;
                string serverFolder = ServerPath.GetServers(server.ID);

                // A save folder outside can belong to several servers of the same game. It is not replaced under one that runs.
                List<string> outside = await Task.Run(() => ServerBackup.OutsideTargets(Path.Combine(backupLocation, backupFile), serverFolder));
                var sharedWith = new List<string>();
                var others = Servers.Select(s => (s.ID, s.Name, s.Game)).Concat(Archive.Select(s => (s.ID, s.Name, s.Game)));
                foreach (var other in others.Where(other => outside.Count > 0 && other.ID != server.ID).ToList())
                {
                    object otherGame = GameServer.Data.Class.Get(other.Game, new ServerConfig(other.ID), Plugins);
                    string shared = SaveFolders.FirstShared(outside, SaveFolders.Get(otherGame));
                    if (shared == null) { continue; }
                    if (Metadata(other.ID).ServerStatus != ServerStatus.Stopped)
                    {
                        throw new IOException($"This backup also replaces a folder that server #{other.ID} ({other.Name}) is using right now: {shared}. Stop that server first. Nothing was changed.");
                    }

                    sharedWith.Add($"Server #{other.ID} ({other.Name}) keeps its saves in the same folder, so it now has those from this backup as well: {shared}");
                }

                await EndAllRunningProcess(server.ID);
                await Task.Delay(1000);
                if (await FindLeftOver(server.ID) is string leftOver) { throw new IOException(leftOver); }
                result = await Task.Run(() => ServerBackup.Restore(Path.Combine(backupLocation, backupFile), serverFolder, RestoreMarker(server.ID)));
                await Task.Run(() => PrivateFiles.ProtectServer(serverFolder)); // The folder is a new one now
                if (result.Success) { result.Notices.AddRange(sharedWith); }
            }
            catch (Exception e)
            {
                result = new ServerBackup.Result { Error = e.Message };
            }

            result.Notices.ForEach(notice => Log(server.ID, "[NOTICE] " + notice));
            Log(server.ID, result.Success ? "Server: Restored" : "Server: Failed to restore backup");
            if (!result.Success) { Log(server.ID, "[ERROR] " + result.Error); }

            SaveProcess(server, null); // The backup can bring back older ones
            SetState(server, ServerStatus.Stopped);
            return result.Success;
        }

        public Task<Answer> Delete(ServerTable server, Sender by)
        {
            return Do(server, Job.Delete, by, operation => RunDelete(server));
        }

        private async Task<bool> RunDelete(ServerTable server)
        {
            ServerMetadata metadata = Metadata(server);
            Log(server.ID, "Action: Delete");
            SetState(server, ServerStatus.Deleting);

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

            await EndAllRunningProcess(server.ID);
            await Task.Delay(1000);

            string serverPath = ServerPath.GetServers(server.ID);
            string error = await Task.Run(() => DirectoryManagement.DeleteCompletely(serverPath));
            if (Directory.Exists(serverPath))
            {
                Log(server.ID, "Server: Failed to delete");
                Log(server.ID, $"[ERROR] Nothing was deleted, because a program still uses a file or folder of this server. Close it and try again. Details: {error}");

                SetState(server, ServerStatus.Stopped);
                return false;
            }

            if (error != null) { Log(server.ID, $"[NOTICE] Some files could not be deleted yet. WindowsGSM tries again at its next start. Details: {error}"); }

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
            ForgetInterruptedRestore(server.ID);

            SetState(server, ServerStatus.Stopped);

            // The next server can get the same ID
            metadata.Run = new RunState();
            metadata.ServerConsole.Clear();
            _rows.Remove(server.ID);

            LoadServers();

            return true;
        }

        // Under both switches: without the update the server may be too old for its players
        private async Task SendUpdateFailedAlert(ServerTable server)
        {
            var metadata = Metadata(server);
            if (!metadata.DiscordAlert || !(metadata.AutoUpdateAlert || metadata.CrashAlert)) { return; }

            await ServerAlerts.Send(server, Alert.UpdateFailed);
        }

        public void ReportFailedUpdate(ServerTable server)
        {
            UpdateRetry retry = Metadata(server).UpdateRetry;
            retry.ReportFailure(DateTime.UtcNow);
            Log(server.ID, retry.GaveUp
                ? $"[NOTICE] This update failed {UpdateRetry.MaxTries} times. Auto update now waits for the next version. You can still try it by hand with Update."
                : $"[NOTICE] Auto update will try again in {UpdateRetry.Pause.TotalHours} hours.");
        }
    }
}

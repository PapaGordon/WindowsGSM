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
        // A server that ran before WindowsGSM did and has no console window. A command would get lost on the way.
        public static bool OutOfReach(ServerMetadata metadata)
        {
            return metadata.PickedUp && metadata.ServerStatus == ServerStatus.Started && metadata.MainWindow == IntPtr.Zero;
        }

        // Sends a command to a server's console. The answer is what the server wrote while waiting, or why nothing was sent.
        public async Task<(bool Sent, string Answer)> SendCommand(ServerTable server, string command, int waitForDataInMs = 0)
        {
            ServerMetadata metadata = Metadata(server);
            Process p = metadata.Process;
            if (p == null) { return (false, string.Empty); }

            var gameServer = GameServer.Data.Class.Get(server.Game, pluginList: Plugins);
            if (!GameServer.Data.Class.SupportsConsoleInput(gameServer))
                return (false, "This server console only displays logs.");
            if (OutOfReach(metadata))
                return (false, "This server was already running when WindowsGSM started. Commands work again once it's restarted.");
            if (waitForDataInMs != 0)
            {
                metadata.ServerConsole.StartRecorder();
            }
            metadata.ServerConsole.Input(p, command, metadata.MainWindow);

            if (waitForDataInMs != 0)
            {
                await Task.Delay(waitForDataInMs);
                return (true, metadata.ServerConsole.StopRecorder());
            }

            return (true, string.Empty);
        }

        // RCON only for running servers WindowsGSM picked up without their console.
        // The answer is what the server said over RCON, if the game's own way hands it on.
        private async Task<(bool Sent, string Answer)> SendToConsoleOrRcon(ServerTable server, string command, object gameServer)
        {
            var metadata = Metadata(server);
            if (metadata.Process == null) { return (false, null); }

            bool redirected = false;
            try { redirected = metadata.Process.StartInfo.RedirectStandardInput; }
            catch (InvalidOperationException) { }

            if ((redirected || metadata.MainWindow != IntPtr.Zero) && GameServer.Data.Class.SupportsConsoleInput(gameServer))
            {
                return ((await SendCommand(server, command)).Sent, null);
            }

            object game = gameServer;
            return await Task.Run<(bool, string)>(() =>
            {
                try
                {
                    // Every game has its own RCON, so only the way the game brings itself is used.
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
                    // A plugin's own RCON can fail. The restart must not depend on it.
                    return (false, (string)null);
                }
            });
        }

        // For the Discord bot
        public async Task<bool> StartServerById(string serverId, string adminID, string adminName)
        {
            var server = Find(serverId);
            if (server == null) { return false; }

            LogBot($"Discord: Receive START action | {adminName} ({adminID})");
            await Start(server);
            return Metadata(server).ServerStatus == ServerStatus.Started;
        }

        public async Task<bool> StopServerById(string serverId, string adminID, string adminName)
        {
            var server = Find(serverId);
            if (server == null) { return false; }

            LogBot($"Discord: Receive STOP action | {adminName} ({adminID})");
            await Stop(server);
            return Metadata(server).ServerStatus == ServerStatus.Stopped;
        }

        public async Task<bool> RestartServerById(string serverId, string adminID, string adminName)
        {
            var server = Find(serverId);
            if (server == null) { return false; }

            LogBot($"Discord: Receive RESTART action | {adminName} ({adminID})");
            await Restart(server);
            return Metadata(server).ServerStatus == ServerStatus.Started;
        }

        public Task<(bool Sent, string Answer)> SendCommandById(string serverId, string command, string adminID, string adminName, int waitForDataInMs = 0)
        {
            var server = Find(serverId);
            if (server == null) { return Task.FromResult((false, string.Empty)); }

            LogBot($"Discord: Receive SEND action | {adminName} ({adminID}) | {DisplayText.Command(command)}");
            return SendCommand(server, command, waitForDataInMs);
        }

        public async Task<bool> BackupServerById(string serverId, string adminID, string adminName)
        {
            var server = Find(serverId);
            if (server == null) { return false; }

            LogBot($"Discord: Receive BACKUP action | {adminName} ({adminID})");
            return await Backup(server);
        }

        public async Task<bool> UpdateServerById(string serverId, string adminID, string adminName)
        {
            var server = Find(serverId);
            if (server == null) { return false; }

            LogBot($"Discord: Receive UPDATE action | {adminName} ({adminID})");
            return await Update(server);
        }
    }
}

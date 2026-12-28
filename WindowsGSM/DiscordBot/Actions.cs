using Discord;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using WindowsGSM.Functions;

namespace WindowsGSM.DiscordBot
{
    public class Actions
    {
        // Discord allows 1024 characters in an embed field and 2000 in a message
        private const int MAX_FIELD_LENGTH = 1024;
        private const int SEND_LENGTH = 1800;
        private const int ANSWER_WAIT_IN_MS = 1000;

        private static MainWindow Window => (MainWindow)Application.Current.MainWindow;

        // The server list belongs to the window, so all of this runs on its thread
        private static Task OnWindow(Func<Task> action) => Application.Current.Dispatcher.Invoke(action);

        public Embed GetServerList(List<string> serverIds)
        {
            return CreateServerList(Application.Current.Dispatcher.Invoke(() => Window.GetServerList(serverIds)));
        }

        /// <summary>ID, status and name side by side. Discord refuses empty and too long fields, so a long list is shortened.</summary>
        public static Embed CreateServerList(List<(string, string, string)> list)
        {
            var embed = new EmbedBuilder { Color = Color.Teal };
            if (list.Count == 0)
            {
                return embed.WithDescription("No servers").Build();
            }

            string ids = string.Empty, status = string.Empty, names = string.Empty;
            int shown = 0;
            foreach (var (id, state, name) in list)
            {
                string idLine = $"`{id}`\n", statusLine = $"`{state}`\n", nameLine = $"`{name}`\n";
                if (new[] { ids + idLine, status + statusLine, names + nameLine }.Any(field => field.Length > MAX_FIELD_LENGTH)) { break; }

                ids += idLine;
                status += statusLine;
                names += nameLine;
                shown++;
            }

            embed.AddField("ID", ids, inline: true);
            embed.AddField("Status", status, inline: true);
            embed.AddField("Server Name", names, inline: true);
            if (shown < list.Count)
            {
                embed.WithFooter($"{shown} of {list.Count} servers shown");
            }

            return embed.Build();
        }

        public string GetServerPermissions(List<string> serverIds)
        {
            return Permissions.CanControlAll(serverIds)
                ? "You have full permission.\nCommands: `check`, `list`, `start`, `stop`, `stopall`, `restart`, `send`, `sendr`, `backup`, `update`, `stats`"
                : $"You have permission for these servers: `{string.Join(",", serverIds)}`\nCommands: `check`, `list`, `start`, `stop`, `restart`, `send`, `sendr`, `backup`, `update`, `stats`";
        }

        public Task StartServer(SocketInteraction interaction, string serverId)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    bool started = await Window.StartServerById(serverId, interaction.User.Id.ToString(), interaction.User.Username);
                    message = $"{server} {(started ? "Started" : "failed to start")}.";
                }
                else if (status == MainWindow.ServerStatus.Started)
                {
                    message = $"{server} is already running.";
                }
                else
                {
                    message = $"{server} can't be started right now. Status: {status}.";
                }

                await SendServerEmbed(interaction, message, Color.Green, serverId);
            });
        }

        public Task StopServer(SocketInteraction interaction, string serverId)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Started)
                {
                    bool stopped = await Window.StopServerById(serverId, interaction.User.Id.ToString(), interaction.User.Username);
                    message = $"{server} {(stopped ? "Stopped" : "failed to stop")}.";
                }
                else if (status == MainWindow.ServerStatus.Stopped)
                {
                    message = $"{server} is already stopped.";
                }
                else
                {
                    message = $"{server} can't be stopped right now. Status: {status}.";
                }

                await SendServerEmbed(interaction, message, Color.Orange, serverId);
            });
        }

        public Task StopAllServer(SocketInteraction interaction)
        {
            return OnWindow(async () => await Reply(interaction, await StopAll(interaction.User)));
        }

        /// <summary>Stops every running server one after the other and returns the summary. Runs on the thread of the window.</summary>
        public static async Task<string> StopAll(IUser user)
        {
            int stopped = 0, skipped = 0, failed = 0;
            foreach (var (id, _, _) in Window.GetServerList())
            {
                if (!Window.IsServerExist(id)) { continue; }

                if (Window.GetServerStatus(id) == MainWindow.ServerStatus.Stopped)
                {
                    skipped++;
                }
                else if (await Window.StopServerById(id, user.Id.ToString(), user.Username))
                {
                    stopped++;
                }
                else
                {
                    failed++;
                }
            }

            return $"StopAll: ✅ {stopped} stopped | ⏭️ {skipped} already stopped" + (failed > 0 ? $" | ⚠️ {failed} not stopped" : string.Empty);
        }

        public Task RestartServer(SocketInteraction interaction, string serverId)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Started)
                {
                    bool restarted = await Window.RestartServerById(serverId, interaction.User.Id.ToString(), interaction.User.Username);
                    message = $"{server} {(restarted ? "Restarted" : "failed to restart")}.";
                }
                else
                {
                    message = $"{server} can't be restarted right now. Status: {status}.";
                }

                await SendServerEmbed(interaction, message, Color.Blue, serverId);
            });
        }

        public Task SendServerCommand(SocketInteraction interaction, string serverId, string command, bool withResponse = false)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                if (status != MainWindow.ServerStatus.Started && status != MainWindow.ServerStatus.Starting)
                {
                    await Reply(interaction, $"{server} can't take commands right now. Status: {status}.");
                    return;
                }

                var (sent, answer) = await Window.SendCommandById(serverId, command, interaction.User.Id.ToString(), interaction.User.Username, withResponse ? ANSWER_WAIT_IN_MS : 0);
                await Reply(interaction, DescribeSentCommand(server, command, sent, answer));
                if (!sent || !withResponse) { return; }

                foreach (string part in SplitAnswer(answer))
                {
                    await Reply(interaction, part);
                }
            });
        }

        public static string DescribeSentCommand(string server, string command, bool sent, string answer)
        {
            // Discord allows commands of up to 6000 characters
            string shown = command.Length > SEND_LENGTH / 2 ? command.Substring(0, SEND_LENGTH / 2) + "…" : command;
            return sent ? $"{server} Command sent. | `{shown}`" : $"{server} Command not sent. {answer} | `{shown}`";
        }

        /// <summary>The answer of a server as code blocks that fit into a message</summary>
        public static IEnumerable<string> SplitAnswer(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer))
            {
                yield return "The server didn't answer.";
                yield break;
            }

            // Three backticks would end the code block
            answer = answer.Replace("```", "`");
            for (int i = 0; i < answer.Length; i += SEND_LENGTH)
            {
                yield return $"```\n{answer.Substring(i, Math.Min(SEND_LENGTH, answer.Length - i))}\n```";
            }
        }

        public Task BackupServer(SocketInteraction interaction, string serverId)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    await Reply(interaction, $"{server} Backup started. This may take a while.");
                    bool done = await Window.BackupServerById(serverId, interaction.User.Id.ToString(), interaction.User.Username);
                    await Reply(interaction, $"{server} {(done ? "Backup complete" : "Backup failed")}.");
                }
                else if (status == MainWindow.ServerStatus.Backuping)
                {
                    await Reply(interaction, $"{server} is already being backed up.");
                }
                else
                {
                    await Reply(interaction, $"{server} can't be backed up right now. Status: {status}.");
                }
            });
        }

        public Task UpdateServer(SocketInteraction interaction, string serverId)
        {
            return ForServer(interaction, serverId, async (server, status) =>
            {
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    await Reply(interaction, $"{server} Update started. This may take a while.");
                    bool updated = await Window.UpdateServerById(serverId, interaction.User.Id.ToString(), interaction.User.Username);
                    await Reply(interaction, $"{server} {(updated ? "Updated" : "failed to update")}.");
                }
                else if (status == MainWindow.ServerStatus.Updating)
                {
                    await Reply(interaction, $"{server} is already being updated.");
                }
                else
                {
                    await Reply(interaction, $"{server} can't be updated right now. Status: {status}.");
                }
            });
        }

        public async Task GetServerStats(SocketInteraction interaction)
        {
            var system = new SystemMetrics();
            await Task.Run(() => system.GetCPUStaticInfo());
            await Task.Run(() => system.GetRAMStaticInfo());
            await Task.Run(() => system.GetDiskStaticInfo());

            await Reply(interaction, embed: (await GetMessageEmbed(system)).Build());
        }

        /// <summary>Runs the action with name and status of the server, or answers that there is no such server</summary>
        private static Task ForServer(SocketInteraction interaction, string serverId, Func<string, MainWindow.ServerStatus, Task> action)
        {
            return OnWindow(async () =>
            {
                if (!Window.IsServerExist(serverId))
                {
                    await Reply(interaction, $"Server (ID: {serverId}) does not exist.");
                    return;
                }

                await action($"Server {Window.GetServerName(serverId)} (ID: {serverId})", Window.GetServerStatus(serverId));
            });
        }

        private static Task SendServerEmbed(SocketInteraction interaction, string message, Color color, string serverId)
        {
            var server = Window.GetServerTableById(serverId);
            var embed = new EmbedBuilder { Color = color };
            embed.AddField("ID", serverId, inline: true);
            embed.AddField("Status", server?.Status ?? "-", inline: true);
            embed.AddField("Server Name", string.IsNullOrWhiteSpace(server?.Name) ? "-" : server.Name, inline: true);

            return Reply(interaction, message, embed.Build());
        }

        /// <summary>Discord takes answers to a command for 15 minutes. An update or a backup may take longer, its result then goes to the channel.</summary>
        private static async Task Reply(SocketInteraction interaction, string text = null, Embed embed = null)
        {
            if (interaction.IsValidToken)
            {
                await interaction.FollowupAsync(text, embed: embed);
            }
            else if (interaction.Channel != null)
            {
                await interaction.Channel.SendMessageAsync(text, embed: embed);
            }
        }

        private static string GetProgressBar(double progress)
        {
            const int MAX_BLOCK = 23;
            var display = $" {(int)progress}% ";

            var startIndex = MAX_BLOCK / 2 - display.Length / 2;
            var progressBar = string.Concat(Enumerable.Repeat("█", (int)(progress / 100 * MAX_BLOCK)))
                .PadRight(MAX_BLOCK).Remove(startIndex, display.Length).Insert(startIndex, display);

            return $"**`{progressBar}`**";
        }

        private string GetActivePlayersString(int activePlayers)
        {
            const int MAX_BLOCK = 23;
            var display = $" {activePlayers} ";

            var startIndex = MAX_BLOCK / 2 - display.Length / 2;
            var activePlayersString = string.Concat(Enumerable.Repeat(" ", MAX_BLOCK))
                .Remove(startIndex, display.Length).Insert(startIndex, display);

            return $"**`{activePlayersString}`**";
        }

        private async Task<(int, int, int)> GetGameServerDashBoardDetails()
        {
            if (Application.Current != null)
            {
                return await Application.Current.Dispatcher.Invoke(async () =>
                {
                    var WindowsGSM = (MainWindow)Application.Current.MainWindow;
                    return (WindowsGSM.GetServerCount(), WindowsGSM.GetStartedServerCount(),
                        WindowsGSM.GetActivePlayers());
                });
            }

            return (0, 0, 0);
        }

        private async Task<EmbedBuilder> GetMessageEmbed(SystemMetrics system)
        {
            var embed = new EmbedBuilder
            {
                Title = ":small_orange_diamond: System Metrics",
                Description = $"Server name: {Environment.MachineName}",
                Color = Color.Blue
            };

            embed.AddField("CPU", GetProgressBar(await Task.Run(() => system.GetCPUUsage())), true);
            var ramUsage = await Task.Run(() => system.GetRAMUsage());
            embed.AddField("Memory: " + SystemMetrics.GetMemoryRatioString(ramUsage, system.RAMTotalSize),
                GetProgressBar(ramUsage), true);
            var diskUsage = await Task.Run(() => system.GetDiskUsage());
            embed.AddField("Disk: " + SystemMetrics.GetDiskRatioString(diskUsage, system.DiskTotalSize),
                GetProgressBar(diskUsage), true);

            var (serverCount, startedCount, activePlayers) = await GetGameServerDashBoardDetails();
            embed.AddField($"Servers: {serverCount}/{MainWindow.MAX_SERVER}",
                GetProgressBar(serverCount * 100 / MainWindow.MAX_SERVER), true);
            embed.AddField($"Online: {startedCount}/{serverCount}",
                GetProgressBar((serverCount == 0) ? 0 : startedCount * 100 / serverCount), true);
            embed.AddField("Active Players", GetActivePlayersString(activePlayers), true);

            embed.WithFooter(new EmbedFooterBuilder()
                .WithIconUrl(AppInfo.LogoUrl)
                .WithText($"{AppInfo.Name} {MainWindow.WGSM_VERSION} | System Metrics"));
            embed.WithCurrentTimestamp();

            return embed;
        }
    }
}

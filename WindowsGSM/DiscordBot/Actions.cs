using Discord;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WindowsGSM.Core;
using WindowsGSM.Functions;

namespace WindowsGSM.DiscordBot
{
    // Somebody wants something, with a text command or a slash command
    public class Request
    {
        public Sender By;
        public List<string> ServerIds; // What the user may control
        public Func<string, Embed, Task> Answer;

        public Task Reply(string text = null, Embed embed = null) => Answer(text, embed);

        public static Request From(SocketMessage message, List<string> serverIds) => new Request
        {
            By = Sender.Discord(message.Author.Id.ToString(), message.Author.Username),
            ServerIds = serverIds,
            Answer = (text, embed) => message.Channel.SendMessageAsync(text, embed: embed)
        };

        // Discord takes answers to a slash command for 15 minutes. An update or backup can take longer, then the result goes to the channel.
        public static Request From(SocketInteraction interaction) => new Request
        {
            By = Sender.Discord(interaction.User.Id.ToString(), interaction.User.Username),
            ServerIds = Permissions.GetServerIds(interaction.User.Id.ToString(), interaction.IsDMInteraction),
            Answer = async (text, embed) =>
            {
                if (interaction.IsValidToken) { await interaction.FollowupAsync(text, embed: embed); }
                else if (interaction.Channel != null) { await interaction.Channel.SendMessageAsync(text, embed: embed); }
            }
        };
    }

    // What the bot can do. Text and slash commands both end up here, so they always do the same.
    public static class Actions
    {
        // Discord limits: 4096 characters in an embed text, 2000 in a message
        private const int MAX_DESCRIPTION_LENGTH = 4096;
        private const int SEND_LENGTH = 1800;
        private const int ANSWER_WAIT_IN_MS = 1000;

        private static ServerCore Core => ServerCore.Current;

        public static Task List(Request request)
        {
            return request.Reply(embed: CreateServerList(Core.Run(() => ListServers(request.ServerIds))));
        }

        // ID, status and name of the servers a user may control
        public static List<(string, string, string)> ListServers(List<string> serverIds)
        {
            return Core.Servers.Where(server => Permissions.CanControl(serverIds, server.ID)).Select(server => (server.ID, server.Status, server.Name)).ToList();
        }

        // One line per server. Three columns slip as soon as a long name wraps.
        // A long list gets cut, Discord refuses text that's too long.
        public static Embed CreateServerList(List<(string, string, string)> list)
        {
            var embed = new EmbedBuilder { Color = Color.Teal };
            if (list.Count == 0)
            {
                return embed.WithDescription("No servers").Build();
            }

            string lines = string.Empty;
            int shown = 0;
            foreach (var (id, state, name) in list)
            {
                string line = $"`{id}` `{state}` `{name}`\n";
                if (lines.Length + line.Length > MAX_DESCRIPTION_LENGTH) { break; }

                lines += line;
                shown++;
            }

            embed.WithDescription(lines);
            if (shown < list.Count)
            {
                embed.WithFooter($"{shown} of {list.Count} servers shown");
            }

            return embed.Build();
        }

        // more: what only the text commands can do
        public static string DescribePermissions(List<string> serverIds, params string[] more)
        {
            var commands = new List<string> { "check", "list", "start", "stop", "stopall", "restart", "send", "sendr", "backup", "update", "stats" };
            if (!Permissions.CanControlAll(serverIds)) { commands.Remove("stopall"); }

            return (Permissions.CanControlAll(serverIds) ? "You have full permission." : $"You have permission for these servers: `{string.Join(",", serverIds)}`")
                + $"\nCommands: {string.Join(", ", commands.Concat(more).Select(command => $"`{command}`"))}";
        }

        public static Task Start(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    Answer answer = await Core.StartServerById(serverId, request.By);
                    message = Describe(server, answer, "Started", "failed to start", "started");
                }
                else if (status == MainWindow.ServerStatus.Started)
                {
                    message = $"{server} is already running.";
                }
                else
                {
                    message = Refuse(server, "started", ServerCore.WhyNot(serverId, Job.Start));
                }

                await ReplyWithServer(request, message, Color.Green, serverId);
            });
        }

        public static Task Stop(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Started)
                {
                    Answer answer = await Core.StopServerById(serverId, request.By);
                    message = Describe(server, answer, "Stopped", "failed to stop", "stopped");
                }
                else if (status == MainWindow.ServerStatus.Stopped)
                {
                    message = $"{server} is already stopped.";
                }
                else
                {
                    message = Refuse(server, "stopped", ServerCore.WhyNot(serverId, Job.Stop));
                }

                await ReplyWithServer(request, message, Color.Orange, serverId);
            });
        }

        // Every running server, one after the other
        public static Task StopAll(Request request)
        {
            return Core.Run(async () =>
            {
                int stopped = 0, skipped = 0, failed = 0;
                foreach (string id in Core.Servers.Select(server => server.ID).ToList())
                {
                    if (Core.Find(id) == null) { continue; }

                    if (ServerCore.Metadata(id).ServerStatus == MainWindow.ServerStatus.Stopped)
                    {
                        skipped++;
                    }
                    else if ((await Core.StopServerById(id, request.By)).Done)
                    {
                        stopped++;
                    }
                    else
                    {
                        failed++;
                    }
                }

                await request.Reply($"StopAll: ✅ {stopped} stopped | ⏭️ {skipped} already stopped" + (failed > 0 ? $" | ⚠️ {failed} not stopped" : string.Empty));
            });
        }

        public static Task Restart(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                string message;
                if (status == MainWindow.ServerStatus.Started)
                {
                    Answer answer = await Core.RestartServerById(serverId, request.By);
                    message = Describe(server, answer, "Restarted", "failed to restart", "restarted");
                }
                else
                {
                    message = Refuse(server, "restarted", ServerCore.WhyNot(serverId, Job.Restart));
                }

                await ReplyWithServer(request, message, Color.Blue, serverId);
            });
        }

        public static Task Send(Request request, string serverId, string command, bool withAnswer = false)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                if (status != MainWindow.ServerStatus.Started && status != MainWindow.ServerStatus.Starting)
                {
                    await request.Reply($"{server} can't take commands right now. Status: {status}.");
                    return;
                }

                var (sent, answer) = await Core.SendCommandById(serverId, command, request.By, withAnswer ? ANSWER_WAIT_IN_MS : 0);
                await request.Reply(DescribeSentCommand(server, command, sent, answer));
                if (!sent || !withAnswer) { return; }

                foreach (string part in SplitAnswer(answer))
                {
                    await request.Reply(part);
                }
            });
        }

        private static string DescribeSentCommand(string server, string command, bool sent, string answer)
        {
            // Discord allows commands of up to 6000 characters
            string shown = command.Length > SEND_LENGTH / 2 ? command.Substring(0, SEND_LENGTH / 2) + "…" : command;
            return sent ? $"{server} Command sent. | `{shown}`" : $"{server} Command not sent. {answer} | `{shown}`";
        }

        // the answer of a server as code blocks that fit into a message
        private static IEnumerable<string> SplitAnswer(string answer)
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

        public static Task Backup(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    await request.Reply($"{server} Backup started. This may take a while.");
                    Answer answer = await Core.BackupServerById(serverId, request.By);
                    await request.Reply(Describe(server, answer, "Backup complete", "Backup failed", "backed up"));
                }
                else
                {
                    await request.Reply(Refuse(server, "backed up", ServerCore.WhyNot(serverId, Job.Backup)));
                }
            });
        }

        public static Task Update(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                if (status == MainWindow.ServerStatus.Stopped)
                {
                    await request.Reply($"{server} Update started. This may take a while.");
                    Answer answer = await Core.UpdateServerById(serverId, request.By);
                    await request.Reply(Describe(server, answer, "Updated", "failed to update", "updated"));
                }
                else
                {
                    await request.Reply(Refuse(server, "updated", ServerCore.WhyNot(serverId, Job.Update)));
                }
            });
        }

        public static Task Players(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                var players = Core.Find(serverId).PlayerList ?? new List<GameServer.Query.PlayerData>();
                var embed = new EmbedBuilder();
                foreach (var player in players.Take(EmbedBuilder.MaxFieldCount))
                {
                    embed.AddField($"Player {player.Id}", $"Name: {player.Name}\nScore: {player.Score}\nConnected: {(player.TimeConnected.HasValue ? ((int)player.TimeConnected.Value.TotalMinutes).ToString() : "?")} min", inline: true);
                }

                if (players.Count == 0) { embed.AddField("Players", "This server has no player list right now."); }
                if (players.Count > EmbedBuilder.MaxFieldCount) { embed.WithFooter($"{EmbedBuilder.MaxFieldCount} of {players.Count} players shown"); }
                await request.Reply(embed: embed.Build());
            });
        }

        public static Task ServerDetails(Request request, string serverId)
        {
            return ForServer(request, serverId, async (server, status) =>
            {
                if (status != MainWindow.ServerStatus.Started && status != MainWindow.ServerStatus.Starting)
                {
                    await request.Reply($"{server} has no stats right now. Status: {status}.");
                    return;
                }

                ServerTable row = Core.Find(serverId);
                var embed = new EmbedBuilder
                {
                    Title = ":small_orange_diamond: Server details",
                    Description = $"Computer: {Environment.MachineName}",
                    Color = Color.Blue
                };
                embed.AddField("ID", row.ID, true);
                embed.AddField("Name", OrDash(row.Name), true);
                embed.AddField("IP", OrDash(row.IP), true);
                embed.AddField("Public IP", await Task.Run(() => ServerCore.GetPublicIP()) ?? "Unknown", true);
                embed.AddField("Players", OrDash(row.Maxplayers), true);
                embed.WithCurrentTimestamp();
                await request.Reply(embed: embed.Build());
            });
        }

        public static async Task Stats(Request request)
        {
            var system = new SystemMetrics();
            await Task.Run(() => system.GetCPUStaticInfo());
            await Task.Run(() => system.GetRAMStaticInfo());
            await Task.Run(() => system.GetDiskStaticInfo());

            await request.Reply(embed: (await GetMessageEmbed(system)).Build());
        }

        // Runs the action with name and status of the server on the thread of the core, or answers that there is none
        private static Task ForServer(Request request, string serverId, Func<string, MainWindow.ServerStatus, Task> action)
        {
            return Core.Run(async () =>
            {
                ServerTable server = Core.Find(serverId);
                if (server == null)
                {
                    await request.Reply($"Server (ID: {serverId}) does not exist.");
                    return;
                }

                await action($"Server {server.Name} (ID: {serverId})", ServerCore.Metadata(server).ServerStatus);
            });
        }

        private static string Refuse(string server, string what, string why) => $"{server} can't be {what} right now. {why}";

        // Something else can still get in between the look at the status and the command
        private static string Describe(string server, Answer answer, string done, string failed, string what)
        {
            return answer.Refused != null ? Refuse(server, what, answer.Refused) : $"{server} {(answer.Done ? done : failed)}.";
        }

        private static Task ReplyWithServer(Request request, string message, Color color, string serverId)
        {
            ServerTable server = Core.Find(serverId);
            var embed = new EmbedBuilder { Color = color };
            embed.AddField("ID", serverId, inline: true);
            embed.AddField("Status", OrDash(server?.Status), inline: true);
            embed.AddField("Name", OrDash(server?.Name), inline: true);

            return request.Reply(message, embed.Build());
        }

        // Discord refuses an empty field
        private static string OrDash(string text) => string.IsNullOrWhiteSpace(text) ? "-" : text;

        private static string GetProgressBar(double progress)
        {
            const int MAX_BLOCK = 23;
            var display = $" {(int)progress}% ";

            var startIndex = MAX_BLOCK / 2 - display.Length / 2;
            var progressBar = string.Concat(Enumerable.Repeat("█", (int)(progress / 100 * MAX_BLOCK)))
                .PadRight(MAX_BLOCK).Remove(startIndex, display.Length).Insert(startIndex, display);

            return $"**`{progressBar}`**";
        }

        private static string GetActivePlayersString(int activePlayers)
        {
            const int MAX_BLOCK = 23;
            var display = $" {activePlayers} ";

            var startIndex = MAX_BLOCK / 2 - display.Length / 2;
            var activePlayersString = string.Concat(Enumerable.Repeat(" ", MAX_BLOCK))
                .Remove(startIndex, display.Length).Insert(startIndex, display);

            return $"**`{activePlayersString}`**";
        }

        private static (int, int, int) CountServers()
        {
            return Core.Run(() => (Core.Servers.Count, Core.RunningCount, Core.PlayerCount));
        }

        private static async Task<EmbedBuilder> GetMessageEmbed(SystemMetrics system)
        {
            var embed = new EmbedBuilder
            {
                Title = ":small_orange_diamond: System",
                Description = $"Computer: {Environment.MachineName}",
                Color = Color.Blue
            };

            embed.AddField("CPU", GetProgressBar(await Task.Run(() => system.GetCPUUsage())), true);
            var ramUsage = await Task.Run(() => system.GetRAMUsage());
            embed.AddField("Memory: " + SystemMetrics.GetMemoryRatioString(ramUsage, system.RAMTotalSize),
                GetProgressBar(ramUsage), true);
            var diskUsage = await Task.Run(() => system.GetDiskUsage());
            embed.AddField("Disk: " + SystemMetrics.GetDiskRatioString(diskUsage, system.DiskTotalSize),
                GetProgressBar(diskUsage), true);

            var (serverCount, startedCount, activePlayers) = CountServers();
            embed.AddField($"Servers: {serverCount}/{MainWindow.MAX_SERVER}",
                GetProgressBar(serverCount * 100 / MainWindow.MAX_SERVER), true);
            embed.AddField($"Online: {startedCount}/{serverCount}",
                GetProgressBar((serverCount == 0) ? 0 : startedCount * 100 / serverCount), true);
            embed.AddField("Players", GetActivePlayersString(activePlayers), true);

            embed.WithFooter(new EmbedFooterBuilder()
                .WithIconUrl(AppInfo.LogoUrl)
                .WithText($"{AppInfo.Name} {MainWindow.WGSM_VERSION} | System"));
            embed.WithCurrentTimestamp();

            return embed;
        }
    }
}

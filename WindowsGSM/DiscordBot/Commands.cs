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
    class Commands
    {
        private readonly DiscordSocketClient _client;

        public Commands(DiscordSocketClient client)
        {
            _client = client;
            _client.MessageReceived += message =>
            {
                // A backup takes minutes. Waiting here would hold up everything else Discord sends.
                _ = Task.Run(() => RunCommand(message));
                return Task.CompletedTask;
            };
        }

        private async Task RunCommand(SocketMessage message)
        {
            try
            {
                await CommandReceivedAsync(message);
            }
            catch (Exception ex)
            {
                ServerCore.Current.Run(() => ServerCore.Current.LogBot($"Discord: Command failed | {ex.Message}"));
            }
        }

        private const string NOT_ALLOWED = "You don't have permission for this.";

        private async Task CommandReceivedAsync(SocketMessage message)
        {
            // never answer itself
            if (message.Author.Id == _client.CurrentUser.Id) { return; }

            // admins only
            string userId = message.Author.Id.ToString();
            bool isDirectMessage = message.Channel.ChannelType == ChannelType.DM || message.Channel.ChannelType == ChannelType.Group;
            if (!Permissions.IsAdmin(userId, isDirectMessage))
            {
                if (isDirectMessage && Permissions.IsAdmin(userId, false))
                {
                    await message.Channel.SendMessageAsync("You don't have permission to access the bot.");
                }
                return;
            }
            List<string> serverIds = Permissions.GetServerIds(userId, isDirectMessage);

            // not our prefix
            string start = $"{Configs.GetBotPrefix()}wgsm".Trim();
            string content = message.Content.Trim();
            if (!content.StartsWith(start, StringComparison.OrdinalIgnoreCase)) { return; }
            if (content.Length > start.Length && content[start.Length] != ' ') { return; }

            string[] args = content.Substring(start.Length).Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string command = args.Length > 0 ? args[0].ToLower() : string.Empty;
            string serverId = args.Length > 1 ? args[1] : string.Empty;
            string more = args.Length > 2 ? args[2] : string.Empty;
            var request = Request.From(message, serverIds);

            try
            {
                await Run(request, command, serverId, more);
            }
            catch
            {
                await request.Reply("The command failed.");
                throw;
            }
        }

        private static async Task Run(Request request, string command, string serverId, string more)
        {
            Func<Task> run;
            switch (command)
            {
                case "check": await request.Reply(Actions.DescribePermissions(request.ServerIds, "players", "serverstats")); return;
                case "list": await Actions.List(request); return;
                case "stats": await Actions.Stats(request); return;
                case "stopall":
                    await (Permissions.CanControlAll(request.ServerIds) ? Actions.StopAll(request) : request.Reply(NOT_ALLOWED));
                    return;
                case "start": run = () => Actions.Start(request, serverId); break;
                case "stop": run = () => Actions.Stop(request, serverId); break;
                case "restart": run = () => Actions.Restart(request, serverId); break;
                case "send": run = () => Actions.Send(request, serverId, more); break;
                case "sendr": run = () => Actions.Send(request, serverId, more, true); break;
                case "backup": run = () => Actions.Backup(request, serverId); break;
                case "update": run = () => Actions.Update(request, serverId); break;
                case "players": run = () => Actions.Players(request, serverId); break;
                case "serverstats": run = () => Actions.ServerDetails(request, serverId); break;
                default: await SendHelp(request); return;
            }

            bool takesCommand = command == "send" || command == "sendr";
            if (!Permissions.CanControl(request.ServerIds, serverId)) { await request.Reply(NOT_ALLOWED); }
            else if (!int.TryParse(serverId, out _) || takesCommand != (more != string.Empty))
            {
                await request.Reply($"Usage: {Configs.GetBotPrefix()}wgsm {command} `<SERVERID>`{(takesCommand ? " `<COMMAND>`" : string.Empty)}");
            }
            else { await run(); }
        }

        private static async Task SendHelp(Request request)
        {
            var embed = new EmbedBuilder
            {
                Title = "Commands",
                Color = Color.Teal
            };

            // Command and explanation on one line. In two columns they slip apart as soon as an explanation wraps.
            string prefix = Configs.GetBotPrefix();
            embed.Description = string.Join("\n", new[]
            {
                ("check", "Show which servers you may control"),
                ("list", "List your servers"),
                ("stats", "Show CPU, memory and disk usage of the computer"),
                ("stopall", "Stop all servers"),
                ("start <SERVERID>", "Start a server"),
                ("stop <SERVERID>", "Stop a server"),
                ("restart <SERVERID>", "Restart a server"),
                ("update <SERVERID>", "Update a server"),
                ("send <SERVERID> <COMMAND>", "Send a command to the server console"),
                ("sendR <SERVERID> <COMMAND>", "Send a command and show the answer"),
                ("backup <SERVERID>", "Back up a server"),
                ("serverStats <SERVERID>", "Show details of a server"),
                ("players <SERVERID>", "List the players, if the game tells")
            }.Select(line => $"`{prefix}wgsm {line.Item1}` {line.Item2}"));

            await request.Reply(embed: embed.Build());
        }
    }
}

using Discord.Interactions;
using System.Collections.Generic;
using System.Threading.Tasks;
using WindowsGSM.DiscordBot.Preconditions;

namespace WindowsGSM.DiscordBot.Modules
{
    // Discord only accepts command names in lower case.
    // Every command answers within three seconds by deferring first, the real answer follows.
    [RequireAdmin]
    public class SlashCommandsModule : InteractionModuleBase<SocketInteractionContext>
    {
        private readonly Actions _actions = new Actions();

        private List<string> ServerIds =>
            Permissions.GetServerIds(Context.User.Id.ToString(), Context.Interaction.IsDMInteraction);

        [SlashCommand("list", "List your servers")]
        public async Task ListCommand()
        {
            await DeferAsync();
            await FollowupAsync(embed: _actions.GetServerList(ServerIds));
        }

        [SlashCommand("check", "Show which servers you may control")]
        public async Task CheckCommand()
        {
            await RespondAsync(_actions.GetServerPermissions(ServerIds));
        }

        [SlashCommand("stats", "Show CPU, memory and disk usage of the computer")]
        public async Task StatsCommand()
        {
            await DeferAsync();
            await _actions.GetServerStats(Context.Interaction);
        }

        [SlashCommand("start", "Start a server")]
        public async Task StartCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await _actions.StartServer(Context.Interaction, serverId);
        }

        [SlashCommand("stop", "Stop a server")]
        public async Task StopCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await _actions.StopServer(Context.Interaction, serverId);
        }

        [RequireAllServers]
        [SlashCommand("stopall", "Stop all servers")]
        public async Task StopAllCommand()
        {
            await DeferAsync();
            await _actions.StopAllServer(Context.Interaction);
        }

        [SlashCommand("restart", "Restart a server")]
        public async Task RestartCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await _actions.RestartServer(Context.Interaction, serverId);
        }

        [SlashCommand("send", "Send a command to the server console")]
        public async Task SendCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId,
            [Summary("command", "The command, as you would type it in the server console")] string command)
        {
            await DeferAsync();
            await _actions.SendServerCommand(Context.Interaction, serverId, command);
        }

        [SlashCommand("sendr", "Send a command to the server console and show the answer")]
        public async Task SendCommandWithResponse([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId,
            [Summary("command", "The command, as you would type it in the server console")] string command)
        {
            await DeferAsync();
            await _actions.SendServerCommand(Context.Interaction, serverId, command, true);
        }

        [SlashCommand("update", "Update a server")]
        public async Task UpdateCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await _actions.UpdateServer(Context.Interaction, serverId);
        }

        [SlashCommand("backup", "Back up a server")]
        public async Task BackupCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await _actions.BackupServer(Context.Interaction, serverId);
        }
    }
}

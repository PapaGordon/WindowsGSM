using Discord.Interactions;
using System.Threading.Tasks;
using WindowsGSM.DiscordBot.Preconditions;

namespace WindowsGSM.DiscordBot.Modules
{
    // Discord only takes lower case command names.
    // Every command defers first (3 second limit), the real answer follows.
    [RequireAdmin]
    public class SlashCommandsModule : InteractionModuleBase<SocketInteractionContext>
    {
        private Request Request => Request.From(Context.Interaction);

        [SlashCommand("list", "List your servers")]
        public async Task ListCommand()
        {
            await DeferAsync();
            await Actions.List(Request);
        }

        [SlashCommand("check", "Show which servers you may control")]
        public async Task CheckCommand()
        {
            await RespondAsync(Actions.DescribePermissions(Request.ServerIds));
        }

        [SlashCommand("stats", "Show CPU, memory and disk usage of the computer")]
        public async Task StatsCommand()
        {
            await DeferAsync();
            await Actions.Stats(Request);
        }

        [SlashCommand("start", "Start a server")]
        public async Task StartCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await Actions.Start(Request, serverId);
        }

        [SlashCommand("stop", "Stop a server")]
        public async Task StopCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await Actions.Stop(Request, serverId);
        }

        [RequireAllServers]
        [SlashCommand("stopall", "Stop all servers")]
        public async Task StopAllCommand()
        {
            await DeferAsync();
            await Actions.StopAll(Request);
        }

        [SlashCommand("restart", "Restart a server")]
        public async Task RestartCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await Actions.Restart(Request, serverId);
        }

        [SlashCommand("send", "Send a command to the server console")]
        public async Task SendCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId,
            [Summary("command", "The command, as you would type it in the server console")] string command)
        {
            await DeferAsync();
            await Actions.Send(Request, serverId, command);
        }

        [SlashCommand("sendr", "Send a command to the server console and show the answer")]
        public async Task SendCommandWithResponse([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId,
            [Summary("command", "The command, as you would type it in the server console")] string command)
        {
            await DeferAsync();
            await Actions.Send(Request, serverId, command, true);
        }

        [SlashCommand("update", "Update a server")]
        public async Task UpdateCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await Actions.Update(Request, serverId);
        }

        [SlashCommand("backup", "Back up a server")]
        public async Task BackupCommand([Summary("server", "Pick a server from the list or enter its ID"), Autocomplete, RequireServerAccess] string serverId)
        {
            await DeferAsync();
            await Actions.Backup(Request, serverId);
        }
    }
}

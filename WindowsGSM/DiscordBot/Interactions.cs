using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace WindowsGSM.DiscordBot
{
    /// <summary>Registers the slash commands with Discord and runs them</summary>
    public class Interactions
    {
        private readonly DiscordSocketClient _client;
        private readonly InteractionService _service;
        private bool _registered;

        public Interactions(DiscordSocketClient client)
        {
            _client = client;
            _service = new InteractionService(client);
        }

        /// <summary>Only possible once the client is ready. Ready comes again after a lost connection, the commands stay registered.</summary>
        public async Task Register()
        {
            if (_registered) { return; }

            if (_service.Modules.Count == 0)
            {
                await _service.AddModulesAsync(typeof(Interactions).Assembly, null);
                _client.InteractionCreated += HandleInteraction;
                _service.InteractionExecuted += InteractionExecuted;
            }

            await _service.RegisterCommandsGloballyAsync();
            _registered = true;
        }

        private async Task HandleInteraction(SocketInteraction interaction)
        {
            await _service.ExecuteCommandAsync(new SocketInteractionContext(_client, interaction), null);
        }

        /// <summary>Tells the user why a command didn't work. Without it Discord shows an endless "is thinking".</summary>
        private static async Task InteractionExecuted(ICommandInfo command, IInteractionContext context, IResult result)
        {
            if (result.IsSuccess || context.Interaction is IAutocompleteInteraction) { return; }

            string reason = result.Error == InteractionCommandError.UnmetPrecondition ? result.ErrorReason : "The command failed.";
            try
            {
                if (context.Interaction.HasResponded)
                {
                    await context.Interaction.FollowupAsync(reason, ephemeral: true);
                }
                else
                {
                    await context.Interaction.RespondAsync(reason, ephemeral: true);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to answer a command: {ex.Message}");
            }
        }
    }
}

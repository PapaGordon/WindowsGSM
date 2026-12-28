using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace WindowsGSM.DiscordBot.Modules
{
    // Without permission the list stays empty, so this needs no precondition
    public class AutocompleteCommandsModule : InteractionModuleBase<SocketInteractionContext>
    {
        private const int MAX_SUGGESTIONS = 25;
        private const int MAX_NAME_LENGTH = 100;

        [AutocompleteCommand("server", "start")]
        public Task StartAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "stop")]
        public Task StopAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "restart")]
        public Task RestartAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "send")]
        public Task SendAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "sendr")]
        public Task SendWithResponseAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "update")]
        public Task UpdateAutocomplete() => SuggestServers();

        [AutocompleteCommand("server", "backup")]
        public Task BackupAutocomplete() => SuggestServers();

        private async Task SuggestServers()
        {
            if (!(Context.Interaction is SocketAutocompleteInteraction interaction)) { return; }

            string input = interaction.Data.Current.Value?.ToString() ?? string.Empty;
            var serverIds = Permissions.GetServerIds(Context.User.Id.ToString(), Context.Interaction.IsDMInteraction);

            List<(string, string, string)> servers = Application.Current.Dispatcher.Invoke(() =>
                ((MainWindow)Application.Current.MainWindow).GetServerList(serverIds));

            var results = new List<AutocompleteResult>();
            foreach (var (id, status, name) in servers)
            {
                if (id != input && name.IndexOf(input, StringComparison.OrdinalIgnoreCase) < 0) { continue; }

                string text = $"{name} (ID: {id}, {status})";
                if (text.Length > MAX_NAME_LENGTH)
                {
                    string end = $"… (ID: {id}, {status})";
                    text = name.Substring(0, MAX_NAME_LENGTH - end.Length) + end;
                }
                results.Add(new AutocompleteResult(text, id));
            }

            await interaction.RespondAsync(results.Take(MAX_SUGGESTIONS));
        }
    }
}

using Discord;
using Discord.Rest;
using Discord.WebSocket;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace WindowsGSM.DiscordBot
{
    class Bot
    {
        private DiscordSocketClient _client;
        private SocketTextChannel _dashboardTextChannel;
        private RestUserMessage _dashboardMessage;
        private CancellationTokenSource _cancellationTokenSource;
        private Interactions _interactions;
        private bool _profileSet;

        public Bot()
        {
            Configs.CreateConfigs();
        }

        /// <summary>Connection settings, the checks in tests/DiscordBot put a local stand-in for Discord behind them</summary>
        internal DiscordSocketConfig Connection { get; } = new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages |
                             GatewayIntents.GuildMessageReactions | GatewayIntents.GuildMessageTyping |
                             GatewayIntents.DirectMessages | GatewayIntents.DirectMessageReactions |
                             GatewayIntents.DirectMessageTyping | GatewayIntents.MessageContent,
            // A computer clock that is a few seconds off would make every slash command fail
            UseInteractionSnowflakeDate = false
        };

        /// <summary>Why the last start failed</summary>
        public string StartError { get; private set; }

        public async Task<bool> Start()
        {
            // Always create a new client instance
            _client = new DiscordSocketClient(Connection);
            _client.Ready += On_Bot_Ready;
            _interactions = new Interactions(_client);
            _profileSet = false;

            try
            {
                await _client.LoginAsync(TokenType.Bot, Configs.GetBotToken());
                await _client.StartAsync();
            }
            catch (Exception ex)
            {
                // Without a connection the token may be fine
                bool badToken = ex is ArgumentException || (ex as Discord.Net.HttpException)?.HttpCode == System.Net.HttpStatusCode.Unauthorized;
                StartError = badToken ? "Bot Token is invalid." : ex.Message;
                await _client.DisposeAsync();
                return false;
            }

            // Listen Commands
            new Commands(_client);

            return true;
        }

        private async Task On_Bot_Ready()
        {
            try
            {
                await _interactions.Register();
            }
            catch (Exception ex)
            {
                Log($"Discord Bot could not register its slash commands: {ex.Message}");
            }

            await SetProfile();

            // Set initial presence
            int serverCount = 0;
            if (Application.Current != null)
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    MainWindow WindowsGSM = (MainWindow)Application.Current.MainWindow;
                    serverCount = WindowsGSM.ServerGrid.Items.Count;
                });
            }
            await _client.SetGameAsync($"{serverCount} game server{(serverCount != 1 ? "s" : string.Empty)}");

            // Start the background update loop
            _cancellationTokenSource?.Cancel();
            _cancellationTokenSource = new CancellationTokenSource();
            _ = Task.Run(() => StartDiscordPresenceUpdate(_cancellationTokenSource.Token));
        }

        /// <summary>Name and avatar, once per start. Ready also comes after every lost connection and Discord limits these changes.</summary>
        private async Task SetProfile()
        {
            if (_profileSet) { return; }
            _profileSet = true;

            try
            {
                using (Stream stream = Configs.GetBotCustomImage() ??
                    Application.GetResourceStream(new Uri("pack://application:,,,/Images/WindowsGSM.png")).Stream)
                {
                    await _client.CurrentUser.ModifyAsync(x =>
                    {
                        string name = Configs.GetBotName();
                        if (!string.IsNullOrWhiteSpace(name) && name != _client.CurrentUser.Username)
                        {
                            x.Username = name;
                        }
                        x.Avatar = new Image(stream);
                    });
                }
            }
            catch (Exception ex)
            {
                Log($"Discord Bot could not set its name and avatar: {ex.Message}");
            }
        }

        private static void Log(string text)
        {
            Application.Current?.Dispatcher.Invoke(() => ((MainWindow)Application.Current.MainWindow)?.DiscordBotLog(text));
        }

        private async Task StartDiscordPresenceUpdate(CancellationToken token)
        {
            while (_client != null && _client.CurrentUser != null && !token.IsCancellationRequested)
            {
                int serverCount = 0;
                if (Application.Current != null)
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        MainWindow WindowsGSM = (MainWindow)Application.Current.MainWindow;
                        serverCount = WindowsGSM.ServerGrid.Items.Count;
                    });
                }

                await _client.SetGameAsync($"{serverCount} game server{(serverCount != 1 ? "s" : string.Empty)}");

                try
                {
                    await Task.Delay(900000, token); // 15 minutes or until cancelled
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }
        }

        public async Task Stop()
        {
            if (_client != null)
            {
                try
                {
                    _cancellationTokenSource?.Cancel();
                }
                catch (Exception e)
                {
                    System.Diagnostics.Debug.WriteLine($"{e.Message}");
                }

                _client.Ready -= On_Bot_Ready;

                try
                {
                    await _client.StopAsync();
                    await _client.LogoutAsync();
                }
                catch (Exception e)
                {
                    System.Diagnostics.Debug.WriteLine($"{e.Message}");
                }

                _client.Dispose();
                _client = null;

                try
                {
                    if (_dashboardTextChannel != null && _dashboardMessage != null)
                    {
                        await _dashboardTextChannel.DeleteMessageAsync(_dashboardMessage);
                        _dashboardMessage = null;
                    }
                }
                catch
                {
                    // ignore
                }
            }
        }

        public string GetInviteLink()
        {
            return (_client == null || _client.CurrentUser == null) ? string.Empty : $"https://discordapp.com/api/oauth2/authorize?client_id={_client.CurrentUser.Id}&permissions=67497024&scope=bot%20applications.commands";
        }
    }
}

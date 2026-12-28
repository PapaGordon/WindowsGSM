using Discord;
using Discord.Net;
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
        private int _session; // Changes with every start and stop
        private string _connectionProblem;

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

        /// <summary>Called with the reason when the bot gives up, because Discord does not accept its token</summary>
        public Action<string> GaveUp;

        private const string BAD_TOKEN = "Discord does not accept the bot token.";

        /// <summary>Starts connecting. Without a network the bot keeps trying until it is stopped.</summary>
        public async Task Start()
        {
            // The setting in the Discord Developer Portal may have been changed since the last start
            Connection.GatewayIntents |= GatewayIntents.MessageContent;
            Interlocked.Increment(ref _session);
            await Connect();
        }

        private async Task Connect()
        {
            // Always create a new client instance
            _client = new DiscordSocketClient(Connection);
            _client.Ready += On_Bot_Ready;
            _client.Disconnected += On_Bot_Disconnected;
            _interactions = new Interactions(_client);
            _profileSet = false;
            _connectionProblem = null;

            // Listen Commands
            new Commands(_client);

            try
            {
                TokenUtils.ValidateToken(TokenType.Bot, Configs.GetBotToken());
                await _client.LoginAsync(TokenType.Bot, Configs.GetBotToken());
                await _client.StartAsync();
            }
            catch (Exception ex)
            {
                await GiveUp(ex is ArgumentException ? BAD_TOKEN : ex.Message);
            }
        }

        private async Task GiveUp(string reason)
        {
            await Stop();
            GaveUp?.Invoke(reason);
        }

        private const int AuthenticationFailed = 4004;
        private const int DisallowedIntents = 4014;

        // Not in the event itself: the connection waits for it, and it can't be closed from inside
        private Task On_Bot_Disconnected(Exception ex)
        {
            int session = _session;
            int? closeCode = (ex as WebSocketClosedException ?? ex?.InnerException as WebSocketClosedException)?.CloseCode;
            var refusal = ex as HttpException ?? ex?.InnerException as HttpException;

            if (closeCode == AuthenticationFailed || refusal?.HttpCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _ = Task.Run(() => session == _session ? GiveUp(BAD_TOKEN) : Task.CompletedTask);
            }
            else if (closeCode == DisallowedIntents && (Connection.GatewayIntents & GatewayIntents.MessageContent) != 0)
            {
                // Discord refuses the whole connection if the bot asks for something that is switched off in the Developer Portal.
                // Without the content of messages the text commands don't work, but the slash commands do.
                Connection.GatewayIntents &= ~GatewayIntents.MessageContent;
                Log("\"Message Content Intent\" is off, so only slash commands work. To use text commands as well, turn it on in the Discord Developer Portal under Bot and restart the bot.");
                _ = Task.Run(async () =>
                {
                    await Disconnect();
                    if (session == _session) { await Connect(); } // Not if it was switched off in the meantime
                });
            }
            else if (ex != null && !(ex is GatewayReconnectException) && _connectionProblem == null)
            {
                // Once per problem, the client tries again by itself
                _connectionProblem = (ex.InnerException ?? ex).Message;
                Log($"No connection to Discord, the bot keeps trying. Reason: {_connectionProblem}");
            }

            return Task.CompletedTask;
        }

        private async Task On_Bot_Ready()
        {
            if (!_profileSet || _connectionProblem != null) { Log($"Discord Bot connected as {_client.CurrentUser.Username}."); }
            _connectionProblem = null;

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

        public Task Stop()
        {
            Interlocked.Increment(ref _session);
            return Disconnect();
        }

        private async Task Disconnect()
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
                _client.Disconnected -= On_Bot_Disconnected;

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

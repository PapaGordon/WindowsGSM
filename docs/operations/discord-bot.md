# Discord bot

With the built-in Discord bot you can start, stop and update your servers from Discord, for example from your phone. The bot is your own: you create it in Discord's developer portal, and it runs inside WindowsGSM on your machine. It only works while WindowsGSM is running.

If you only want messages when something happens, use [Discord alerts](discord-alerts.md). They're simpler and don't need a bot.

## Create the bot in Discord

1. Open the [Discord Developer Portal](https://discord.com/developers/applications) and create a new application.
2. Open its **Bot** page and turn on **Message Content Intent**. The bot reads text commands as normal chat messages, and Discord only lets it do that with this setting. Since 1.25.6.0 the bot also starts without it, with slash commands only, and the log says so.
3. On the same page, create or reset the token and copy it. Discord shows it only once.

The token is the bot's password. Don't post it anywhere.

## Connect it in WindowsGSM

1. Click **Discord Bot** on the left edge.
2. Next to **Bot token**, click **Edit**, paste the token and click **Save**.
3. Next to **Command prefix**, click **Edit**. Enter a prefix, for example `!`, and if you like a name for the bot in the field below it. Click **Save**.
4. Turn on **Enable**. The **Bot log** should say `Discord Bot started.`
5. Click **Invite**. Your browser opens Discord's page for adding the bot to one of your Discord servers.
6. Turn on **Auto start** if the bot should come up together with WindowsGSM.

If the log says `Discord Bot failed to start`, it gives the reason after that, for example a wrong token or no connection to Discord. For a wrong token, copy it again from the developer portal. If the log says the bot started but it stays offline in Discord, check that **Message Content Intent** is on. Since 1.25.6.0 the bot waits for the network: without a connection the log says `No connection to Discord, the bot keeps trying.` and it connects as soon as it can.

## Decide who may use it

Nobody can use the bot until you add them to the **Admins**.

1. Click **Add admin** and enter the person's Discord user ID. To copy an ID, turn on **Developer Mode** in Discord's advanced settings and right-click the user.
2. Enter which servers this person may control. Since 1.25.6.0 WindowsGSM asks for them right away and a new entry starts without any server. Up to 1.25.5.0 a new entry started with access to all servers. To change it later, select the entry and click **Edit servers**:
   - `0` for all servers. Only people with `0` can list all servers and stop them all at once.
   - A list of server IDs such as `1,2,5` for just those.

Entering the admin ID `0` gives everyone who can write in a channel the bot sees the rights you set for that entry. It doesn't apply to direct messages. Think twice before you use it, and never combine it with server ID `0` on a public Discord.

**Remove** deletes the selected entry.

## Commands

Write the commands in a channel the bot can read, or send them to the bot as a direct message. With the prefix `!` they look like this:

| Command | What it does |
| --- | --- |
| `!wgsm` | Shows the list of commands. |
| `!wgsm check` | Shows what you're allowed to do. |
| `!wgsm list` | Lists all servers with ID, status and name. |
| `!wgsm start <ID>` | Starts a server. |
| `!wgsm stop <ID>` | Stops a server. |
| `!wgsm restart <ID>` | Restarts a server. |
| `!wgsm stopall` | Stops all servers. |
| `!wgsm update <ID>` | Updates a server. It has to be stopped. |
| `!wgsm backup <ID>` | Backs up a server. It has to be stopped. |
| `!wgsm send <ID> <command>` | Sends a command to the server's console. |
| `!wgsm sendR <ID> <command>` | Sends a command and posts what the server answered. Needs **Console inside WindowsGSM**. |
| `!wgsm players <ID>` | Lists the players, for games that report them. |
| `!wgsm serverStats <ID>` | Shows the server's name, addresses and player count. |
| `!wgsm stats` | Shows CPU, memory and disk usage of the machine and how many servers are running. |

The server ID is the number in the **ID** column.

### Slash commands

The bot also registers slash commands when it connects. Type `/` in Discord and pick one: `/list`, `/check`, `/stats`, `/start`, `/stop`, `/stopall`, `/restart`, `/send`, `/sendr`, `/update` and `/backup`. They do the same as the text commands and follow the same rights. An admin with single servers only sees and controls those, and `/stopall` needs access to all servers. If Discord refuses the registration, the **Bot log** says why and the text commands keep working. Since 1.27.0.0 both kinds give the same answers. When a server is busy, the answer says what it is doing and for how long.

## Good to know

- The bot shows the number of your game servers as its status in Discord.
- To give the bot its own picture, save it as `configs/discordbot/avatar.png` and restart the bot. A changed name also takes effect at the bot's next start.
- The token, prefix, name and admin list are stored as text files in `configs/discordbot`. Leave that folder out when you share your WindowsGSM folder with someone.
- What the bot did is logged in `logs/L<date>-DiscordBot.log`. Since 1.27.0.0 WindowsGSM deletes these logs after 90 days. **Days to keep history** under **Settings** changes that. [Logs](../reference/folders.md#logs)

## Who can read the file

Since 1.26.0.0 only administrators, Windows itself and the account WindowsGSM runs under can read the file with the bot's token. Anyone who works on the PC as an administrator can still read it. Since 1.27.0.0 the same goes for the bot's logs.

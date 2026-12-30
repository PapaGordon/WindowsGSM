# Folders and files

Everything WindowsGSM Evolved needs lives in the folder that contains `WindowsGSM.exe`. This page shows what is where, so you know what to back up, what you can delete and where to look when something goes wrong.

## The WindowsGSM folder

```text
WindowsGSM/
├─ WindowsGSM.exe
├─ servers/
│  ├─ 1/
│  │  ├─ serverfiles/      the game server itself
│  │  ├─ configs/          WindowsGSM's settings for this server
│  │  └─ cache/            which process belongs to this server
│  └─ 2/ ...
├─ backups/
│  └─ 1/                   backups of server 1
├─ bin/
│  └─ steamcmd/            SteamCMD and your Steam login
├─ configs/
│  └─ discordbot/          token, prefix and admin list of the Discord bot
├─ logs/
└─ plugins/
```

## Inside a server folder

`servers/<ID>/serverfiles` holds the game server as the game's developers ship it, plus your worlds, mods and the game's own config files. **Browse > Server files** opens it.

`servers/<ID>/configs` holds what WindowsGSM knows about the server. **Browse > Server configs** opens it.

| File | Purpose |
| --- | --- |
| `WindowsGSM.cfg` | Name, ports, start parameters and all switches of this server. [All settings](windowsgsm-cfg.md) |
| `BackupConfig.cfg` | What gets backed up, where to, and how many backups are kept. Created the first time you back up or open it. [Backups](../operations/backups.md) |
| `Crontab/` | Your scheduled tasks as `.csv` files. [Scheduled tasks](../operations/crontab.md) |
| `WorkshopMods.cfg` | The mod list for DayZ and Arma 3. You create it yourself. [Workshop mods](../operations/workshop.md) |

Some games add their own files here. The guide for the game mentions them.

`servers/<ID>/cache` is how WindowsGSM recognizes a server that was still running when WindowsGSM was closed. Leave it alone.

## Logs

| File in `logs/` | Content |
| --- | --- |
| `L<date>.log` | Everything from the **WindowsGSM log** pane, one file per day. This is the first place to look. |
| `L<date>-DiscordBot.log` | What the Discord bot did. |
| `CRASH_<date>.log` | Details when WindowsGSM itself crashed. Attach it when you report a bug. |
| `ERROR_<date>.log` | Since 1.26.0.0: an error in one spot that WindowsGSM got over without closing. Attach it as well. |
| `plugins/<name>.log` | Why a plugin couldn't be loaded. |
| `Server_<ID>_<program>_execLog.log` | Output of programs your scheduled tasks started. |
| `debugWebhook.log` | Discord's answer to the last alert. |

WindowsGSM doesn't delete old logs. Clear out the folder from time to time.

The game servers write their own logs inside `serverfiles`. Where exactly depends on the game.

## What to back up

- **Your worlds.** Set up [Backups](../operations/backups.md) and copy them to another drive or machine now and then.
- **`servers/<ID>/configs`** for each server. It's small and saves you from entering everything again.
- **`configs/`** if you use the Discord bot.

The game files in `serverfiles` can always be downloaded again. Your worlds and settings can't.

## What contains secrets

Be careful with these files when you share your folder, a screenshot or a log:

- `bin/steamcmd/userData.txt` and `bin/steamcmd/config/config.vdf`: your Steam login. [Steam account and password](../operations/steam-credentials.md)
- `configs/discordbot/token.txt`: the Discord bot's token.
- Since 1.26.0.0 WindowsGSM sets the Windows rights on the files with the Steam login and the bot's token, so that only administrators, Windows itself and the account WindowsGSM runs under can read them. It does that once. Single accounts you add by hand afterwards stay.
- `servers/<ID>/configs/WindowsGSM.cfg`: the Discord webhook URL and, if you set one, the RCON password.
- The game's own config files often contain server and admin passwords.

## Outside the folder

- The app's own settings (theme, **Start with Windows** and the like) are in the Windows registry under `HKEY_CURRENT_USER\SOFTWARE\WindowsGSM`.
- **Start with Windows** creates a scheduled task named `WindowsGSM`.
- **Firewall rules** creates rules in the Windows firewall.
- Some games save worlds or settings in the Windows user profile. Their guides say so.

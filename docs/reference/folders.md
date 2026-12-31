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
│  │  └─ cache/            which process belongs to this server and whether it should run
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

`servers/<ID>/cache` is how WindowsGSM recognizes a server that was still running when WindowsGSM was closed. Since 1.27.0.0 it also holds whether the server should be running. Leave it alone.

## Logs

| File in `logs/` | Content |
| --- | --- |
| `L<date>.log` | Everything from the **WindowsGSM log** pane, one file per day. This is the first place to look. |
| `L<date>-DiscordBot.log` | What the Discord bot did. |
| `history/<date>.jsonl` | Since 1.27.0.0: who did what with which server, one line each. Nothing in the window shows it yet. |
| `CRASH_<date>.log` | Details when WindowsGSM itself crashed. Attach it when you report a bug. |
| `ERROR_<date>.log` | Since 1.26.0.0: an error in one spot that WindowsGSM got over without closing. Attach it as well. |
| `plugins/<name>.log` | Why a plugin couldn't be loaded. |
| `Server_<ID>_<program>_execLog.log` | Output of programs your scheduled tasks started. |
| `debugWebhook.log` | Discord's answer to the last alert. |

Since 1.27.0.0 WindowsGSM deletes the history and the logs of the Discord bot after 90 days, because they contain names. **Days to keep history** under **Settings** changes the number, from 1 to 730. It is saved in `configs/history.json`. WindowsGSM doesn't delete the other logs. Clear them out from time to time.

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
- `servers/<ID>/configs/WindowsGSM.cfg`: the Discord webhook URL and, if you set one, the RCON password.
- The game's own config files often contain server and admin passwords.

## Who can use the folder

Since 1.26.0.1 WindowsGSM sets the Windows rights in its folder on the first start. It does that once.

| Part of the folder | Rights |
| --- | --- |
| `servers/<ID>/configs`, `backups/`, the files with the Steam login and the Discord bot's token, and since 1.27.0.0 `logs/history/` and the logs of the Discord bot | Only administrators, Windows itself (SYSTEM) and the account WindowsGSM runs under can read them. |
| The folder itself, `bin/`, `configs/`, `plugins/`, `servers/` and each `servers/<ID>/` | Other users of the PC can read. They can't change or add anything. |
| What is inside the servers you already have (`serverfiles/` and the other subfolders except `configs/`), the rest of `logs/`, folders you created yourself | Unchanged. |
| The game files of a server you add later | Other users of the PC can read them. They can't change them. |

This matters on a PC with more than one Windows account. If you are the only user, nothing changes for you.

- To let another account or a group work on settings or backups, allow it under **Properties > Security** of the folder. WindowsGSM doesn't change that afterwards.
- A folder whose rights you had separated yourself before (inheritance disabled) is left alone. If other users can read or change it, the WindowsGSM log has a line about it at every start.
- If one of these folders is a link or junction, the rights are set on the folder it points to.
- Backups in a folder you chose yourself keep their rights.
- **Restore** doesn't change these rights.
- If `WindowsGSM.exe` is directly on a drive, for example `D:\WindowsGSM.exe`, the drive, `bin/`, `configs/`, `plugins/` and `servers/` stay unchanged. Only the folder of each server, backups and credentials are protected.
- The game servers and their mods or plugins run under the same account as WindowsGSM. These rights don't protect against them.

## Outside the folder

- The app's own settings (theme, **Start with Windows** and the like) are in the Windows registry under `HKEY_CURRENT_USER\SOFTWARE\WindowsGSM`.
- **Start with Windows** creates a scheduled task named `WindowsGSM`.
- **Firewall rules** creates rules in the Windows firewall.
- Some games save worlds or settings in the Windows user profile. Their guides say so.

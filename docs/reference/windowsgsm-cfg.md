# All settings in WindowsGSM.cfg

Every server has a file `servers/<ID>/configs/WindowsGSM.cfg`. It stores what you set in the WindowsGSM window for that server. You rarely have to open it, because every value has a button or a switch. This page is for the times you want to know what a line means or need one of the few settings without a button.

## Format

```ini
servergame="Garry's Mod Dedicated Server"
servername="My First Server"
serverip="192.168.1.50"
serverport="27015"
```

One setting per line, the value in quotes. Switches are `"1"` for on and `"0"` for off. Lines starting with `//` are ignored.

## Editing by hand

1. Stop the server.
2. Choose **Browse > Server configs** and open `WindowsGSM.cfg` in a text editor.
3. Change the value and save.
4. Back in WindowsGSM, click **Edit config** and then **Save**. That makes WindowsGSM read the file again and update the server list.

Don't edit the file while you flip switches for the same server in the window. Each switch rewrites the file.

Write every line as `name="value"`. Since 1.25.6.0 spaces around the `=` and capitals in the name are accepted. Up to 1.25.5.0 a line with spaces there wasn't read, and the next save added a second line for the same setting.

## Basic settings

You set these under **Edit config**. They apply the next time the server starts.

| Setting | In the window | Meaning |
| --- | --- | --- |
| `servergame` | Game | The game, exactly as it appears in the install list. Don't change it unless a guide tells you to. |
| `servername` | Name | The name in the server list. Many games also use it as their public name. |
| `serverip` | IP address | The local address the server listens on. Set when you install the server. |
| `serverport` | Port | The game port. |
| `serverqueryport` | Query port | The port WindowsGSM and server browsers use to ask for the player count. |
| `servermap` | Start map | The first map, world or mission, depending on the game. |
| `servermaxplayer` | Max players | Player slots. Some games ignore it and take the number from their own config. |
| `servergslt` | GSLT | A Steam game server login token, for Source games that need one to be listed publicly. Leave it empty otherwise. |
| `serverparam` | Start parameters | Extra start parameters for the game. |

How a game uses these values is described in its guide. [Built-in servers](../servers/built-in-servers.md)

## CPU

| Setting | In the window | Meaning |
| --- | --- | --- |
| `cpupriority` | Priority | `0` Low, `1` Below normal, `2` Normal, `3` Above normal, `4` High, `5` Realtime. The default is `2`. Avoid Realtime, it can starve Windows itself. |
| `cpuaffinity` | CPU cores | One digit per CPU core, `1` for cores the server may use. The default is all cores. |

## Automation

| Setting | In the window | Default |
| --- | --- | --- |
| `autostart` | Auto start | off |
| `autorestart` | Restart after a crash | off |
| `autoupdate` | Auto update | off |
| `updateonstart` | Update on start | off |
| `backuponstart` | Backup on start | off |
| `restartonhang` | Restart when it hangs, since 1.25.6.0 | off |
| `consoledebug` | **Debug: on** in the console header, since 1.26.0.0. `1` shows debug lines under **All**. | `0` |
| `archived` | The day the server went into the archive, like `2026-12-30`. Empty means the server is in the list. Since 1.26.0.0. | empty |
| `warnplayers` | Warn players, since 1.25.7.0. [Warn players before a restart](../operations/warn-players.md) | off |
| `warnminutes` | Warning times under Edit config, up to 6 times from 1 to 120 minutes | empty, which means `15, 5, 1` |
| `warntext` | Warning text under Edit config, with `{minutes}` for the number | empty, which means `Server restarts in {minutes} minutes` |
| `warncommand` | Warning command under Edit config, with `{message}` for the text | empty, which means the game's own command, if WindowsGSM knows one |
| `autofirewall` | Firewall rules | on |
| `restartcrontab` | Scheduled restart | off |
| `crontabformat` | The schedule under Scheduled restart. [Examples](../operations/restart-schedules.md) | `0 */8 * * *` since 1.25.6.0, `0 6 * * *` before |
| `stoptimeout` | Stop time limit | empty, which means the game's default |

What each of them does: [Automation](../operations/automation.md) and [Firewall, ports and your router](../operations/network.md)

## Console

| Setting | In the window | Meaning |
| --- | --- | --- |
| `embedconsole` | Console inside WindowsGSM | Show the server's output inside WindowsGSM. |
| `showconsole` | Console window | Whether the server's own console window is visible. |
| `autoscroll` | Auto Scroll | Keep the newest console line in view. |

## Discord alerts

| Setting | In the window |
| --- | --- |
| `discordalert` | Discord alerts |
| `discordwebhook` | The webhook URL behind **Webhook** |
| `discordmessage` | The text behind **Message** |
| `autostartalert`, `autorestartalert`, `autoupdatealert`, `restartcrontabalert`, `crashalert` | The alert switches behind **What to report** |
| `autoipupdatealert` | Public IP |
| `skipusersetup` | Keep webhook name |
| `sendjoincodealert` | Join codes |

Details: [Discord alerts](../operations/discord-alerts.md)

## RCON

These three have no button. They're only needed if your scheduled tasks send commands over RCON. [Commands over RCON](../operations/crontab.md#commands-over-rcon)

| Setting | Meaning |
| --- | --- |
| `rconip` | The address the game's RCON listens on. |
| `rconport` | The RCON port. `0` means not set. |
| `rconpassword` | The RCON password, as set in the game's own config. |

The webhook URL and the RCON password are stored in readable form. Remove them before you share this file.

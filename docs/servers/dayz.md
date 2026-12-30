# DayZ

Pick **DayZ Dedicated Server** under **Install** or **Import**. WindowsGSM downloads the server with your saved Steam account, so that account needs access to the DayZ server (Steam app `223350`). [Steam account and password](../operations/steam-credentials.md)

## Settings in WindowsGSM

These fields in WindowsGSM control the server. On every start, WindowsGSM writes them into the server config or passes them as start parameters.

| WindowsGSM field | Default | Ends up in |
| --- | --- | --- |
| Name | The name you enter when installing | `hostname` in the config |
| Server IP | The host's local IPv4 address | `-ip` |
| Server Port | 2302 | `-port` |
| Query Port | 2305 | `steamQueryPort` in the config |
| Map | `dayzOffline.chernarusplus` | `-mission`, pointing to that folder in `mpmissions` |
| Max Players | 60 | `maxPlayers` in the config |

Each new DayZ server gets ports 10 higher than the previous one. If you run several servers, make sure their ports don't overlap. Behind a router you still have to forward the UDP ports yourself. **Firewall rules** takes care of the Windows firewall.

## Start parameters

New servers start with:

```text
-config=serverDZ.cfg -profiles=profile -doLogs -adminLog -freezeCheck
```

Port, IP and mission are added by WindowsGSM, so leave them out. Add `-netLog` if you need network logs.

To use your own config or profile folder, put the path in quotes if it contains spaces:

```text
-config="config\my server.cfg" -profiles="profiles\main" -doLogs -adminLog -freezeCheck
```

Create the config file before you point `-config` at it. Give it its own name, because a Steam validation can overwrite `serverDZ.cfg`.

## The server config

If the config file doesn't exist yet, WindowsGSM creates one. On every start it only updates `hostname`, `maxPlayers` and `steamQueryPort` and saves the previous version as `.bak` first. Passwords, gameplay settings, comments and mission classes stay exactly as you wrote them.

The mission you select under **Map** has to exist in `mpmissions` and wins over the mission in the config. For Livonia, select `dayzOffline.enoch`.

## Mods

WindowsGSM combines the mods from **Addons** with the ones in your `-mod` parameter, keeps their order and removes duplicates. `-serverMod` is handled separately.

To have WindowsGSM download your mods from the Workshop and keep them updated, use a mod list. [Workshop mods](../operations/workshop.md)

If `DZSALModServer.exe` is in the server folder, WindowsGSM starts the server through it. **Firewall rules** then allows both the launcher and `DayZServer_x64.exe`. Delete the launcher to go back to the normal server.

## Console

Turn on **Console inside WindowsGSM** and restart the server to see DayZ's log (the RPT file) in WindowsGSM. It follows the newest RPT in your profile folder and skips older sessions. If `-doLogs` is missing, WindowsGSM adds it. With `-noLogs` there's nothing to show, so remove it.

The pane shows the log only, DayZ doesn't take commands there. **Console window** shows or hides DayZ's own window.

## Stopping the server

**Stop** first sends CTRL+C and waits for DayZ to shut down, then tries to close its window. If the server still runs after 60 seconds, WindowsGSM ends the process. [Stop time limit](../operations/start-stop.md#how-long-a-stop-may-take) For planned shutdowns with warnings for your players, use DayZ's `messages.xml` and check in the RPT log that the server shuts down cleanly before you rely on automatic restarts.

## Restarts of the game itself

DayZ can shut itself down: with `#shutdown`, through a mod or through the restart schedule in `messages.xml`. With **Restart after a crash** on, WindowsGSM starts the server again afterwards.

A DayZ server can end with exit code -1 after such a shutdown, the same code a crash leaves behind. Up to 1.25.7.0 WindowsGSM went by that code, so such a restart was logged as `Server: Crashed | Exit code -1` and, with crash alerts on, sent an alert to Discord. Without **Restart after a crash**, the server also stayed in the list as a red **Crashed**.

Since 1.25.8.0 WindowsGSM reads the end of the server's own log, the `.RPT` file the server created in the profile folder when it started. A server that got through its shutdown writes this as its last line:

```text
--- Termination successfully completed ---
```

When the log ends with it, WindowsGSM writes `Server: Closed on its own`, sends no crash alert and starts the count of crashes in a row over. The line below names the exit code and the reason. A server that crashed doesn't get to that line and is reported as crashed, as before.

- The profile folder is the one from `-profiles=` in the start parameters, `profile` if you never set it.
- The log has to be the one this run created in the minute after its start. An older file with a clean end doesn't count, and subfolders aren't read.
- When two logs appeared in that minute, WindowsGSM takes neither and reports the end as before. That happens when two DayZ servers share one profile folder and start together. Give each server its own folder.
- Without logs there is nothing to read. A server started with `-noLogs` is reported as before.
- A server that ends in its first minute still counts as crashed. Going down right after the start is a failed start, whatever the log says.

## Bohemia's documentation

- [Server configuration](https://community.bistudio.com/wiki/DayZ:Server_Configuration)
- [Server messages](https://community.bistudio.com/wiki/DayZ:Server_Messages)
- [Hosting a server with SteamCMD (written for Linux)](https://community.bistudio.com/wiki/DayZ:Hosting_a_Linux_Server)

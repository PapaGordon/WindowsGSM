# WindowsGSM Evolved documentation

WindowsGSM Evolved installs, runs and updates game servers on Windows. These pages explain how to use it, from the first start to a server that looks after itself.

New here? Read the four pages under **Getting started** in order. After that, pick what you need.

For the download and the list of supported games, see the [project README](../README.md).

## Getting started

- [Game servers in plain words](getting-started/basics.md): what a dedicated server is, what you need and what the terms mean.
- [Install WindowsGSM Evolved](getting-started/install.md): download, first start, and how to switch over from WindowsGSM.
- [Your first server](getting-started/first-server.md): install a server, start it, join it and let friends in.
- [The main window](getting-started/main-window.md): every menu, button and switch in one place.

## Running servers

- [Start, stop and close](operations/start-stop.md): what the buttons do, what happens when you close the window, and how to update WindowsGSM without stopping your servers.
- [Automation](operations/automation.md): start with Windows, restart after a crash, update and restart on a schedule.
- [Backups](operations/backups.md): back up your worlds and restore them.
- [Firewall, ports and your router](operations/network.md): make a server reachable from the internet.
- [Import a server you already have](operations/import.md): take over an existing server folder.
- [Restart schedules to copy](operations/restart-schedules.md): ready-made lines for restarts every few hours or at fixed times.
- [Warn players before a restart](operations/warn-players.md): a countdown in the game's chat before a scheduled restart or an update.
- [Scheduled tasks with Crontab](operations/crontab.md): restarts, scripts and game commands at fixed times.
- [Discord alerts](operations/discord-alerts.md): get a message when a server crashes, restarts or updates.
- [Discord bot](operations/discord-bot.md): start and stop servers from Discord.

Steam and mods:

- [Steam account and password](operations/steam-credentials.md): for games that only download with an account, with the password saved encrypted.
- [Workshop mods for DayZ and Arma 3](operations/workshop.md): keep a list of mods up to date automatically.
- [Failed SteamCMD updates](operations/steam-updates.md): what the error means and how to repair a server that is stuck on an old build.
- [Console for Source servers](operations/source-console.md): see the output of Garry's Mod and other Source servers in WindowsGSM.

## Games

- [Built-in servers](servers/built-in-servers.md): the games we maintain ourselves and what they need before the first start.
- [Arma 3](servers/arma3.md): ports, `server.cfg`, mods and the two consoles.
- [ATM10](servers/atm10.md): the server pack, updates, your own mods and configs.
- [DayZ](servers/dayz.md): ports, missions, config, mods and the log console.
- [Enshrouded](servers/enshrouded.md): config, ports and player roles with their passwords.
- [Farming Simulator 22 and 25](servers/farming-simulator.md): Steam account, GIANTS web panel and ports.
- [Minecraft Java Edition (Vanilla)](servers/minecraft-java.md): Java, choosing the Minecraft version, RAM and updates.
- [Minecraft NeoForge](servers/minecraft-neoforge.md): NeoForge versions, Java, updates and backups.
- [Project Zomboid](servers/project-zomboid.md): first start, server INI, memory and ports.
- [SCP: Secret Laboratory](servers/scp-secret-laboratory.md): EULA, game config and LocalAdmin.
- [Valheim](servers/valheim.md): password, world, BepInEx mods and ports.

All other games in the install list work with the general pages above.

## Reference

- [Folders and files](reference/folders.md): what is stored where, what to back up and what contains secrets.
- [All settings in WindowsGSM.cfg](reference/windowsgsm-cfg.md): every setting of a server and its button in the window.
- [App settings](reference/settings.md): the options of the program itself.
- [Plugins](reference/plugins.md): add games that aren't built in.
- [Common problems](reference/troubleshooting.md): what the log lines mean and how to report a bug.

## Development

- [Building and releasing](development/build-and-release.md)
- [Changes inherited from Raziel7893](development/upstream-changes.md)
- [Changelog](../CHANGELOG.md)
- [Credits](../CREDITS.md)

WindowsGSM Evolved is free software under the [MIT License](../LICENSE). [Where it comes from](../README.md#where-it-comes-from)

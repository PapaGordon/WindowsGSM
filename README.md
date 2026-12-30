<img src="WindowsGSM/Images/WindowsGSM.png" alt="" width="72" align="right" />

# WindowsGSM Evolved

WindowsGSM Evolved is a free program for Windows that runs game servers for you.

A game server is the world you and your friends play in. It can run on your own PC or on a rented Windows machine, and it keeps going when you close the game. Setting one up by hand means downloading tools, writing start scripts and remembering to update and back up. This program does that for you. You pick a game from a list, it downloads the server, and from then on you start, stop, update and back it up with buttons in one window.

It works with more than 50 games, among them Minecraft, DayZ, Garry's Mod, Valheim, Project Zomboid and ARK: Survival Evolved. It's free, the code is open, and it sends no usage statistics.

**[Download the latest version](https://github.com/PapaGordon/WindowsGSM-Evolved/releases/latest)**, extract the ZIP and start `WindowsGSM.exe`. There's nothing else to install. If you've never run a game server, start with [Game servers in plain words](docs/getting-started/basics.md) and [Your first server](docs/getting-started/first-server.md).

![The main window of WindowsGSM Evolved: the server list on top, the selected server's settings at the bottom left and its console at the bottom right](docs/images/main-window.png)

[First steps](#first-steps) | [New in 1.25.8.0](#new-in-12580) | [What it does](#what-it-does) | [Supported servers](#supported-servers) | [Docs](#documentation) | [Where it comes from](#where-it-comes-from)

## First steps

1. Download the ZIP for 64-bit Windows from the [latest release](https://github.com/PapaGordon/WindowsGSM-Evolved/releases/latest). `WindowsGSM.exe` already contains the .NET runtime.
2. Extract the ZIP into its own folder on a drive with plenty of space and start `WindowsGSM.exe`.
3. Choose **Servers > Install server**, pick a game, give the server a name and click **Install**.
4. Select the server in the list and click **Start**.
5. Join it from your own network, then open it to your friends.

The [releases page](https://github.com/PapaGordon/WindowsGSM-Evolved/releases) of this repository is the only official download. We don't offer WindowsGSM Evolved anywhere else. If your copy came from another site, compare its SHA-256 with ours before you start it:

```powershell
Get-FileHash .\WindowsGSM.exe -Algorithm SHA256
```

Our values are in `WindowsGSM-v<version>-SHA256SUMS.txt`, attached to the release.

Never run a game server before? These pages take you through it:

- [Game servers in plain words](docs/getting-started/basics.md)
- [Install WindowsGSM Evolved](docs/getting-started/install.md)
- [Your first server](docs/getting-started/first-server.md)
- [Firewall, ports and your router](docs/operations/network.md)

Already using WindowsGSM? You can keep your folder and your servers. [Coming from WindowsGSM](docs/getting-started/install.md#coming-from-windowsgsm)

To update, you replace `WindowsGSM.exe`. Your servers can keep running while you do it. [Update WindowsGSM itself](docs/operations/start-stop.md#update-windowsgsm-itself)

## New in 1.25.8.0

A small version for everybody who runs DayZ. [Release notes](releases/v1.25.8.0.md)

- **A DayZ shutdown isn't a crash.** DayZ ends with the same exit code after a finished shutdown as after a crash. WindowsGSM now reads the end of the server's own log and only reports a crash when there was one.
- **Clearer log after a shutdown.** A server that closed on its own and is started again shows "Server: Started | Closed on its own".

## New in 1.25.7.0

The [release notes](releases/v1.25.7.0.md) have the full list.

- **Your players get a warning.** With the new switch **Warn players**, WindowsGSM writes a countdown into the game's chat before a scheduled restart or an automatic update. [Warn players before a restart](docs/operations/warn-players.md)
- **The window moves again.** In 1.25.6.0 it could not be moved by its title bar.

## New in 1.25.6.0

1.25.6.0 is a version of fixes. The [release notes](releases/v1.25.6.0.md) have the full list.

- **Servers that keep crashing stay off.** After 3 crashes in a row, each within 10 minutes of the start, **Restart after a crash** gives up and tells you why. Before, it started a broken server again and again.
- **Hanging servers are noticed.** A server that gives no answer for 5 minutes while its process keeps running shows as Not responding. With the new switch **Restart when it hangs**, WindowsGSM restarts it.
- **A shutdown isn't a crash.** A server that closes by itself, for example through a command in the game, is started again as before but no longer reported as crashed.
- **Backups reach further.** The default backup now includes saves that Project Zomboid, Farming Simulator, SCP: Secret Laboratory and The Forest keep outside the server folder.
- **Import keeps your settings.** Imported Minecraft, NeoForge, ATM10 and DayZ servers keep their port, slots, map and name.
- **FiveM and PocketMine-MP install again.** Both failed in 1.25.5.0.
- **Start with Windows works again.** Windows Defender blocked the way older versions set up the task.
- **Clearer words.** Log lines, Discord messages and the bot use the same names as the window.

## What 1.25.5.0 brought

- **A new name.** Versions up to 1.25.4.16 were called WindowsGSM - MeFriendos. The program file is still `WindowsGSM.exe`, your folders stay as they are and WindowsGSM plugins keep working.
- **A rebuilt main window.** The layout is the one you know, with clearer names, short explanations next to the switches and new icons. The settings of a server fit on the screen without scrolling. If you know the old names, the [changelog](CHANGELOG.md) lists old and new side by side.
- **Crashed servers stand out.** A server that crashed shows as Crashed in a red row, and a line above the list names it. Before, it only said Stopped.
- **Servers get time to save.** After Stop, Restart, a scheduled restart or an update, a server has 60 to 180 seconds to save and close, and you can set that time for each server. Before, most servers were ended after 10 seconds, some at once.
- **Safer backups.** A new backup only counts when it's complete, and older ones are removed after that. A restore either replaces everything or changes nothing. Project Zomboid worlds are part of the default backup.
- **Slash commands in Discord.** The Discord bot now offers `/start`, `/stop`, `/restart`, `/backup` and more when you type `/`, with rights per admin and server.
- **Many fixes.** Among them: closing WindowsGSM waits for all servers, installing never reuses a `serverfiles` folder that holds files, and deleting a server only removes its own firewall rules.
- **No statistics, no crash reports.** Older versions sent usage statistics to a Google Analytics account and posted crash logs to a Discord channel. Both are removed. Crash logs stay on your PC.

Everything else is in the [changelog](CHANGELOG.md) and the [release notes](releases/v1.25.5.0.md).

## What it does

- Installs game servers and keeps them updated, through SteamCMD or the game's own download.
- Starts, stops and restarts them, by hand or on a schedule.
- Brings a server back after a crash and after a reboot.
- Makes backups and restores them.
- Allows your servers in the Windows firewall.
- Shows each server's console and lets you send commands.
- Posts to Discord when a server crashes or updates, and can be controlled from Discord.
- Supports more than 50 games out of the box and more through plugins.

## What sets it apart

- **More games built in.** The servers in the first table below are part of the program, and we maintain them ourselves.
- **Workshop mods for DayZ and Arma 3** are updated before every start. If Steam can't be reached, the server still starts with the mods it has. [Workshop mods](docs/operations/workshop.md)
- **Steam passwords** can be saved encrypted for the Windows user that runs WindowsGSM. [Steam account and password](docs/operations/steam-credentials.md)
- **DayZ** keeps the server name, player slots and query port in its config in sync, lets you pick the mission and shows the server log inside WindowsGSM. [DayZ](docs/servers/dayz.md)
- **Minecraft** comes as Vanilla, NeoForge and ATM10. Vanilla can stay on one Minecraft release, NeoForge on one version family, and ATM10 keeps your extra mods when the pack updates.
- **Garry's Mod and other Source servers** keep their own console window and show their output in WindowsGSM as well. [Source console](docs/operations/source-console.md)
- **Firewall rules** can be switched on or off per server and is applied whenever you change it and before the server starts.
- **Time to save before a stop.** Every server gets 60 to 180 seconds to save and close before WindowsGSM ends its process, and you can set that time per server. [Stop time limit](docs/operations/start-stop.md#how-long-a-stop-may-take)
- **Failed Steam updates** are reported in the log, and a server that is stuck on an old build can be repaired. [Failed SteamCMD updates](docs/operations/steam-updates.md)
- **Usage statistics and crash reports** are removed as of 1.25.5.0. Up to 1.25.4.16, WindowsGSM sent statistics to a Google Analytics account by default and posted crash logs to a Discord channel. Crash logs now stay in your `logs` folder. WindowsGSM still goes online for its actual work: Steam, GitHub and the mod sites for downloads and updates, Discord if you set up alerts or the bot, and ipinfo.io when a feature needs your public IP.

All changes are listed in the [changelog](CHANGELOG.md).

## Supported servers

These servers are maintained by us and built in. Pick them under **Install** or **Import**. If you use a different WindowsGSM build, you can add them as standalone plugins instead. Each plugin has its own setup notes.

| | Built-in server | Query | Standalone plugin |
| --- | --- | --- | --- |
| <img src="WindowsGSM/Images/Games/arma3.png?raw=true" alt="" height="24" /> | Arma 3 Dedicated Server | A2S | [Plugin](https://github.com/PapaGordon/WindowsGSM.ARMA3) · [Download](https://github.com/PapaGordon/WindowsGSM.ARMA3/releases/latest) |
| <img src="WindowsGSM/Images/Games/dayz.png?raw=true" alt="" height="24" /> | DayZ Dedicated Server | A2S | [Plugin](https://github.com/PapaGordon/WindowsGSM.DayZ) · [Download](https://github.com/PapaGordon/WindowsGSM.DayZ/releases/latest) |
| <img src="WindowsGSM/Images/Games/enshrouded.png?raw=true" alt="" height="24" /> | Enshrouded Dedicated Server | A2S | [Plugin](https://github.com/PapaGordon/WindowsGSM.Enshrouded) · [Download](https://github.com/PapaGordon/WindowsGSM.Enshrouded/releases/latest) |
| <img src="WindowsGSM/Images/Games/fs22.png?raw=true" alt="" height="24" /> | Farming Simulator 22 Dedicated Server | | [Plugin](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator22) · [Download](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator22/releases/latest) |
| <img src="WindowsGSM/Images/Games/fs25.png?raw=true" alt="" height="24" /> | Farming Simulator 25 Dedicated Server | | [Plugin](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator25) · [Download](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator25/releases/latest) |
| <img src="WindowsGSM/Images/Games/atm10.png?raw=true" alt="" height="24" /> | Minecraft: All the Mods 10 (ATM10) | UT3 | [Plugin](https://github.com/PapaGordon/WindowsGSM.ATM10) · [Download](https://github.com/PapaGordon/WindowsGSM.ATM10/releases/latest) |
| <img src="WindowsGSM/Images/Games/neoforged.ico?raw=true" alt="" height="24" /> | Minecraft: NeoForge | UT3 | [Plugin](https://github.com/PapaGordon/WindowsGSM.Minecraft_NeoForge) · [Download](https://github.com/PapaGordon/WindowsGSM.Minecraft_NeoForge/releases/latest) |
| <img src="WindowsGSM/Images/Games/pz.png?raw=true" alt="" height="24" /> | Project Zomboid Dedicated Server | A2S | [Plugin](https://github.com/PapaGordon/WindowsGSM.ProjectZomboid) · [Download](https://github.com/PapaGordon/WindowsGSM.ProjectZomboid/releases/latest) |
| <img src="WindowsGSM/Images/Games/scpsl.png?raw=true" alt="" height="24" /> | SCP: Secret Laboratory Dedicated Server | | [Plugin](https://github.com/PapaGordon/WindowsGSM.SCPSL) · [Download](https://github.com/PapaGordon/WindowsGSM.SCPSL/releases/latest) |
| <img src="WindowsGSM/Images/Games/valheim.png?raw=true" alt="" height="24" /> | Valheim Dedicated Server | A2S | [Plugin](https://github.com/PapaGordon/WindowsGSM.Valheim) · [Download](https://github.com/PapaGordon/WindowsGSM.Valheim/releases/latest) |

<details>
<summary>All other built-in servers</summary>

| | Built-in server | Query |
| --- | --- | --- |
| <img src="WindowsGSM/Images/Games/7dtd.png?raw=true" alt="" height="24" /> | 7 Days to Die Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/arkse.png?raw=true" alt="" height="24" /> | ARK: Survival Evolved Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/avorion.png?raw=true" alt="" height="24" /> | Avorion Dedicated Server | |
| <img src="WindowsGSM/Images/Games/bt.png?raw=true" alt="" height="24" /> | Barotrauma Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/bw.png?raw=true" alt="" height="24" /> | BlackWake Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/ce.png?raw=true" alt="" height="24" /> | Conan Exiles Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/cs.png?raw=true" alt="" height="24" /> | Counter-Strike: 1.6 Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/cscz.png?raw=true" alt="" height="24" /> | Counter-Strike: Condition Zero Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/csgo.png?raw=true" alt="" height="24" /> | Counter-Strike: Global Offensive Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/css.png?raw=true" alt="" height="24" /> | Counter-Strike: Source Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/dod.png?raw=true" alt="" height="24" /> | Day of Defeat Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/dods.png?raw=true" alt="" height="24" /> | Day of Defeat: Source Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/dmc.png?raw=true" alt="" height="24" /> | Deathmatch Classic Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/eco.png?raw=true" alt="" height="24" /> | Eco Dedicated Server | |
| <img src="WindowsGSM/Images/Games/egs.png?raw=true" alt="" height="24" /> | Empyrion - Galactic Survival Dedicated Server | |
| <img src="WindowsGSM/Images/Games/gmod.png?raw=true" alt="" height="24" /> | Garry's Mod Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/gta5.png?raw=true" alt="" height="24" /> | Grand Theft Auto V Dedicated Server (FiveM) | FIVEM |
| <img src="WindowsGSM/Images/Games/hl2dm.png?raw=true" alt="" height="24" /> | Half-Life 2: Deathmatch Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/hlof.png?raw=true" alt="" height="24" /> | Half-Life: Opposing Force Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/heat.png?raw=true" alt="" height="24" /> | Heat Dedicated Server | |
| <img src="WindowsGSM/Images/Games/ins.png?raw=true" alt="" height="24" /> | Insurgency Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/inss.png?raw=true" alt="" height="24" /> | Insurgency: Sandstorm Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/l4d2.png?raw=true" alt="" height="24" /> | Left 4 Dead 2 Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/mcbe.png?raw=true" alt="" height="24" /> | Minecraft: Bedrock Edition Server | |
| <img src="WindowsGSM/Images/Games/mc.png?raw=true" alt="" height="24" /> | Minecraft: Java Edition Server | UT3 |
| <img src="WindowsGSM/Images/Games/mcpe.png?raw=true" alt="" height="24" /> | Minecraft: Pocket Edition Server (PocketMine-MP) | UT3 |
| <img src="WindowsGSM/Images/Games/mordhau.png?raw=true" alt="" height="24" /> | Mordhau Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/nmrih.png?raw=true" alt="" height="24" /> | No More Room in Hell Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/onset.png?raw=true" alt="" height="24" /> | Onset Dedicated Server | |
| <img src="WindowsGSM/Images/Games/olow.png?raw=true" alt="" height="24" /> | Outlaws of the Old West Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/ps.png?raw=true" alt="" height="24" /> | Post Scriptum Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/rok.png?raw=true" alt="" height="24" /> | Reign Of Kings Dedicated Server | |
| <img src="WindowsGSM/Images/Games/rcc.png?raw=true" alt="" height="24" /> | Ricochet Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/ror2.png?raw=true" alt="" height="24" /> | Risk of Rain 2 Dedicated Server (existing servers only, Steam no longer delivers it) | |
| <img src="WindowsGSM/Images/Games/rust.png?raw=true" alt="" height="24" /> | Rust Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/hl2dm.png?raw=true" alt="" height="24" /> | Source SDK Base 2013 Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/se.png?raw=true" alt="" height="24" /> | Space Engineers Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/sq.png?raw=true" alt="" height="24" /> | Squad Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/sw.png?raw=true" alt="" height="24" /> | Stormworks Dedicated Server | |
| <img src="WindowsGSM/Images/Games/tf2.png?raw=true" alt="" height="24" /> | Team Fortress 2 Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/tfc.png?raw=true" alt="" height="24" /> | Team Fortress Classic Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/tf.png?raw=true" alt="" height="24" /> | The Forest Dedicated Server | |
| <img src="WindowsGSM/Images/Games/unt.png?raw=true" alt="" height="24" /> | Unturned Dedicated Server | A2S |
| <img src="WindowsGSM/Images/Games/vts.png?raw=true" alt="" height="24" /> | Vintage Story Dedicated Server | |
| <img src="WindowsGSM/Images/Games/zps.png?raw=true" alt="" height="24" /> | Zombie Panic Source Dedicated Server | A2S |

</details>

The **Query** column shows how WindowsGSM reads the player count. Servers without an entry run the same way, but the list doesn't show how many players are online.

**Is your game missing?** The community has written plugins for many more games. The quickest way to find one is to search for the name of your game followed by "WindowsGSM" or "WGSM", for example [Palworld WindowsGSM](https://github.com/search?q=Palworld+WindowsGSM&type=repositories). You can use these plugins here too, because the plugin format is the same. We have not tested every single one. Plugins run with administrator rights, so only install them from sources you trust. [How plugins work](docs/reference/plugins.md)

## Documentation

The [documentation](docs/README.md) is part of this repository and of every download.

| If you want to | Read |
| --- | --- |
| Get your first server running | [Getting started](docs/README.md#getting-started) |
| Keep servers running by themselves, back them up, connect Discord | [Running servers](docs/README.md#running-servers) |
| Set up a specific game | [Games](docs/README.md#games) |
| Look up a file, a setting or an error | [Reference](docs/README.md#reference) |
| Build the program or follow its history | [Development](docs/README.md#development) |

## Where it comes from

WindowsGSM Evolved stands on other people's work, and we want that to be easy to see.

- **TatLead (BattlefieldDuck)** and the original contributors created [WindowsGSM](https://github.com/WindowsGSM/WindowsGSM). Most of what the program can do goes back to them.
- **Raziel7893** and the contributors to [his fork](https://github.com/Raziel7893/WindowsGSM) moved it to .NET 8 and improved backups, schedules and Discord webhooks. Our first release started from that fork. [What we inherited](docs/development/upstream-changes.md)
- **PapaGordon** maintains WindowsGSM Evolved, the server integrations and the standalone plugins for [MeFriendos](https://mefriendos.de/).
- Several built-in servers are based on plugins by other authors. They, the libraries we use and the owners of the game artwork are named in [CREDITS.md](CREDITS.md).

The code is free software under the [MIT License](LICENSE). The license file keeps the copyright notices of the original and of both forks. Notices for imported code and artwork are in [licenses](licenses/). Keep these files with the program if you pass it on.

WindowsGSM Evolved is not affiliated with the original project or with any game developer or publisher.

## Help and community

- Questions and feedback: [MeFriendos Discord](https://discord.gg/vNJPTWY3UW) and [mefriendos.de](https://mefriendos.de/)
- Bugs in WindowsGSM Evolved: [GitHub Issues](https://github.com/PapaGordon/WindowsGSM-Evolved/issues). [What to include](docs/reference/troubleshooting.md#report-a-bug)
- If you want to support the people who started all this, the original project's page is linked under **Help > About** in the program.

Thanks to everyone who tries our builds, shares logs and helps us track down bugs.

[![Latest release](https://img.shields.io/github/v/release/PapaGordon/WindowsGSM-Evolved)](https://github.com/PapaGordon/WindowsGSM-Evolved/releases/latest)
[![Build status](https://github.com/PapaGordon/WindowsGSM-Evolved/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/PapaGordon/WindowsGSM-Evolved/actions/workflows/build.yml)
[![MIT license](https://img.shields.io/github/license/PapaGordon/WindowsGSM-Evolved.svg?label=license)](LICENSE)
[![MeFriendos Discord](https://img.shields.io/badge/Discord-MeFriendos-5865F2?logo=discord&logoColor=white)](https://discord.gg/vNJPTWY3UW)

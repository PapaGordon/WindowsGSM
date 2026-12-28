# Game servers in plain words

If you have never run a game server, start here. This page explains the few terms the rest of the docs use. You don't need any of it by heart.

## What a dedicated server is

When you host a game from inside the game, the match ends when you leave. A dedicated server is a separate program that runs the world on its own. Your friends can join while you're offline, and the world keeps going as long as the server program runs.

Most games ship their server as its own download. It has no graphics, just a console window with text. WindowsGSM Evolved downloads that program for you, starts and stops it, keeps it updated and shows you what it is doing.

## What you need

- A PC or server with 64-bit Windows that stays on while people play.
- Enough disk space and memory for the game. A small Garry's Mod or Valheim server is modest. A big modded Minecraft pack or a DayZ server with many mods needs a lot more. The guide for each game says what to expect where we know it.
- An internet connection where you can forward ports in the router, if people outside your home should join. More on that in [Firewall, ports and your router](../operations/network.md).
- For some games a Steam account. Most servers download without one. [Steam account and password](../operations/steam-credentials.md)

## Words you'll run into

| Word | What it means |
| --- | --- |
| **Server ID** | The number WindowsGSM gives each server, starting at 1. The server's folder has the same number: `servers/1`, `servers/2` and so on. |
| **IP address** | The address of the machine. The local one (often `192.168.x.x`) works inside your home network. People on the internet need your public one. |
| **Port** | A number that tells the machine which program a connection is for. Every server needs its own. Players join with `IP:Port`, for example `203.0.113.5:27015`. |
| **Query port** | A second port that server browsers and WindowsGSM use to ask how many players are online. For many games it's the same number as the game port. |
| **Port forwarding** | A setting in your router that passes connections from the internet to the PC running the server. Without it, only people in your own network can join. |
| **Firewall** | The part of Windows that blocks incoming connections unless a program is allowed. WindowsGSM can allow your servers automatically. |
| **SteamCMD** | Valve's command line tool for downloading game servers. WindowsGSM downloads it by itself the first time it's needed and runs it for you. |
| **Start parameters** | Extra options passed to the server program when it starts, such as the game mode. Each game has its own. |
| **Console** | The text output of the server. Many servers also accept commands there. |
| **RCON** | A way to send commands to a running server over the network with a password. A few features can use it, none of them require it. |
| **Workshop** | Steam's mod platform. For DayZ and Arma 3, WindowsGSM can keep a list of Workshop mods up to date. |
| **Plugin** | A small file that teaches WindowsGSM a game it doesn't know yet. [Plugins](../reference/plugins.md) |

## How the pieces fit together

1. You install WindowsGSM Evolved once. [Install WindowsGSM Evolved](install.md)
2. Inside it you install one server per game or per world. Each one gets its own folder and its own settings. [Your first server](first-server.md)
3. You start a server and check that you can join. Then you open it to your friends.
4. When it runs the way you want, you switch on the automatic parts: start with Windows, restart after a crash, update, back up. [Automation](../operations/automation.md)

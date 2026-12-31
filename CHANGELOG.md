# Changelog

## 1.27.0.0 - 2026-12-31

- **Read this before you update: old Discord bot logs get deleted.** The first time this version opens, every `L<date>-DiscordBot.log` older than 90 days is gone. If you need them, copy them out of `logs` first. After that **Days to keep history** in **Settings** says how long they stay, up to 730 days.
- **A server you stopped stays off** when you close WindowsGSM and open it again, even with **Auto start** on. It used to come right back. After Windows restarts or you sign in again, every server with **Auto start** on starts, even one you stopped.
- Same for a server that crashed or closed on its own and wasn't restarted, or didn't come up at its last start. The log says why it's left off.
- A server that ended while WindowsGSM was closed is started again if **Restart after a crash** is on. Closing WindowsGSM with the X doesn't count, that stops the servers on purpose.
- If WindowsGSM ends in the middle of a restart, the server comes up the next time you open it. A cut off update runs again before the next start. After a cut off restore the server stays off until you restore the backup again. The log says where the old files are.
- Auto start no longer ends a server by force just because WindowsGSM lost track of it. It's left alone and the log says so.
- WindowsGSM does one thing at a time with a server now. Click something while a backup runs and the log answers "Backup has been running for 4 minutes." Discord too. **Kill process** still works during a start, a restart or a stop.
- New: `logs\history` has one file per day with who did what with which server. There's no view for it yet.
- The history has names from Discord in it, same as the bot logs. So both are deleted after 90 days, and only administrators, Windows itself and the account WindowsGSM runs under can read them. The other logs stay.
- An auto update that waits for a restart goes in with any restart, not just the scheduled one. The log ends with "Server: Started | Auto update" now.
- Every start reads `WindowsGSM.cfg` again. Only the Start button did that.
- The status no longer jumps to Stopped between backup, update and start.
- **Discord bot:** text commands and slash commands give the same answers. `list` shows the servers sorted by their number now, and `stopall` stops them in that order.
- The Steam password no longer goes on SteamCMD's command line.
- The Java installer only runs if Oracle signed it. Config templates come from a fixed version now.
- **Fixed:** the window could freeze when a server ended in the very moment WindowsGSM looked at it. The servers kept running, but nothing watched them anymore. Rare. Older versions have this bug too.
- **Fixed:** a server that crashed while another program had its `WindowsGSM.cfg` locked could take WindowsGSM down with it.
- **Fixed:** two backups of one server in the same second, the second one failed. And auto update could restart a server that already had the update.
- **Fixed:** stopping a DayZ server logged "Its process was ended by force", even after a clean shutdown. Nothing was lost, the message was just wrong. Now it only shows up when DayZ really didn't finish.
- If a stop or restart can't even begin, the server keeps running and the log says why.
- After a scheduled restart or an auto update, **Errors** and **Warnings** kept counting from before. Now the console starts over, like after a restart by hand. After a crash or a hang everything stays, so you can read what happened.
- **Minecraft, NeoForge and ATM10:** an error with a list in the middle counted twice. And the mod Crash Assistant in the mod list counted as an error.
- **DayZ:** more noise is debug now, like the trader lists of Expansion and complaints about DayZ's own models. Errors still show up.

More in the [release notes](releases/v1.27.0.0.md).

## 1.26.0.1 - 2026-12-30

- On its first start WindowsGSM sets the Windows rights in its folder once. That mostly matters on PCs with more than one Windows account. If you're the only one on the PC, you won't notice.
- The settings of your servers (`servers\<ID>\configs`), the `backups` folder and the files with the Steam login and the Discord bot's token can only be read by administrators, Windows itself and the account WindowsGSM runs under.
- Other users of the PC can read the WindowsGSM folder, `bin`, `configs`, `plugins`, `servers` and the folder of each server. They can't change or add anything there. Everything else inside the servers you already have (`serverfiles` and so on), `logs` and folders you made yourself keep their rights. With a server you add later, others can read the game files but not change them.
- If you give someone rights yourself afterwards under **Properties > Security**, WindowsGSM leaves that alone. Works for a group too. A folder where you had turned off inheritance before isn't touched at all. If others can read or change it, the log says so at every start.
- Backups in a folder you picked yourself stay as they are. If `WindowsGSM.exe` sits directly on a drive, like `D:\WindowsGSM.exe`, the drive, `bin`, `configs`, `plugins` and `servers` stay as they are too. Only the folder of each server, backups and credentials get protected.
- If one of these folders is a link or junction, the rights go on the folder it points to. Restoring a backup doesn't change these rights. And none of this protects against the game servers, mods and plugins. They run under the same account.
- The small cross behind the number at **Errors** and **Warnings** sat next to the tab. Now it's part of it. Same for the cross that clears the search, it's inside the search box now.

## 1.26.0.0 - 2026-12-30

- **Update with one click.** WindowsGSM looks for a new version at the start and once a day. A bar above the server list tells you. Nothing installs without a click.
- It downloads the EXE from the release page, checks the checksum, swaps it and opens again. Running servers keep running. If a server is busy or restarts within 15 minutes, the update waits.
- If the new version doesn't open, the old one comes back by itself. **Help** has **Go back to version ...** afterwards. **Look for updates** in **Settings** switches the looking off.
- This works from this version on. So this one still has to be swapped by hand.
- If a game doesn't write its console to a file, the console stays empty after the update until you restart the server, same as after a swap by hand.
- **Server archive.** **Servers > Archive server** puts a stopped server away. It's gone from the list, isn't started or updated, and the Discord bot doesn't see it. Files and settings stay.
- The archive is below the list. **Bring back** puts the server back.
- New kind of line: debug, in dark gray. That's what a server or mod writes all day and nobody needs. DayZ writes dozens of lines a second.
- Debug lines are hidden under **All** from the start. Hidden ones no longer push other lines out of the last 500. The new filter **Debug** at the end of the row shows only them, and **Debug: off** in the console's header mixes them in under **All**. The setting is per server.
- The numbers behind **Errors** and **Warnings** have a small cross now. It sets the number back to 0, the lines stay.
- The command field says why it's locked. It used to say "Type a command" every time.
- A server that was already running when WindowsGSM started still took commands, and they never arrived. Now the command field is locked and says why, and so does the Discord bot.
- Some games color their console lines for a terminal. Those codes showed up as "ESC[39m" in front of every line, now they're gone.
- **Garry's Mod and the other Source games:** chat with "error" in it no longer turns red. WindowsGSM now remembers who joined, so it knows the names. A line from \*DEAD\* or (TEAM) counts as chat too. A player named "Error" still gets red chat.
- **DayZ:** I moved the harmless flaws in models and configs of mods to debug ("No entry ...", "No components in ...", "Wrong inventory shape"). They were counted as errors and warnings. Broken materials and models in Garry's Mod are debug now too.
- A Lua error reported by a player counts once now. It used to count twice.
- SteamCMD hanging during an update used to leave the server off without a word. Now it's ended after 10 minutes of doing nothing and the server starts with the old files. The log and Discord say so.
- A failed update could end up in the log as "Updated". Now the log has the reason from SteamCMD, no matter how the update was started.
- An auto update that fails tries again after 6 hours, 3 times at most per version. It used to stop the server every 30 minutes.
- A server that doesn't come back after a scheduled restart, an update or a crash gets 3 tries if **Restart after a crash** is on. **Kill process** ends the tries. If it stays off, the list says Crashed and Discord gets a message. A server that shuts itself down within minutes 5 times in a row isn't started again.
- A backup setting that can't be read no longer deletes older backups.
- An error in one spot no longer closes the whole program. It's in the log and in `logs\ERROR_date.log`.
- A server whose plugin or settings can't be read used to just vanish from the list. Now the log names it.
- After a crash with **Update on start** or **Backup on start**, the player count and the hang detection were gone until the next restart. Fixed.
- **Minecraft, NeoForge and ATM10:** If the old Java process is still running and has the world open, WindowsGSM no longer starts, backs up or restores the server. The log names the process and its number. You have to end it yourself.
- ATM10 and NeoForge updates check the free space first and no longer freeze the window. A damaged ATM10 server pack ZIP stops the update and the server stays as it was.
- Closing or updating WindowsGSM while a server installs or imports now waits or asks. Enter in the closing question no longer stops all servers.
- The files with the Discord bot's token and the Steam login could be read by every Windows user on the PC. Now only administrators, Windows itself and the account WindowsGSM runs under can read them.
- Passwords in scheduled commands or ones sent from Discord no longer end up in the log. The Discord bot's player list works on full servers too, above roughly 60 players.
- The folder `WindowsGSM-Plugin-Development` with the old example plugins is gone, it was outdated. To start your own plugin use [WindowsGSM.Template](https://github.com/PapaGordon/WindowsGSM.Template), it runs a Necesse server.

## 1.25.9.0 - 2026-12-30

- The console has colors now. Errors are red, warnings yellow, network blue, players and chat green. The rest is gray.
- Colored lines also have a small sign in front.
- New filters above the console: **All**, **Errors**, **Warnings**, **Network**, **Players**. There is a search box too.
- The server list shows a red cross with a number when a server has new errors. Click the server and it's gone.
- The last 500 errors stay, even when the console has moved on.
- Minecraft, Garry's Mod and the other Source games, Project Zomboid, DayZ and Arma 3 have their own rules. All other games go by words like "error". That is wrong sometimes.
- In Garry's Mod a chat message with "error" in it can turn red. Chat isn't marked there.

## 1.25.8.0 - 2026-12-30

- **DayZ:** a server that shut itself down is no longer called crashed. DayZ can end with exit code -1 after a finished shutdown, the same code a crash leaves. On our server that meant a crash alert at every scheduled restart.
- WindowsGSM now reads the end of the `.RPT` log the server created at its start. "Termination successfully completed" there means "Server: Closed on its own" in the log and no crash alert.
- A real crash is still a crash. So is a server that ends in its first minute.
- All games: when a server closed on its own and is started again, the log says "Server: Started | Closed on its own". It used to say "Restart after a crash", which read like a crash that never happened. Discord gets "Restarted | Closed on its own".

More in the [release notes](releases/v1.25.8.0.md).

## 1.25.7.0 - 2026-12-30

- New switch **Warn players** for each server, off by default. Before a scheduled restart WindowsGSM writes "Server restarts in 15 minutes" into the game's chat, and again at 5 and 1 minute.
- Times and text can be changed under **Edit config**.
- **Auto update** warns too. With players online it waits for the countdown. An empty server is updated at once.
- An update that arrives shortly before a scheduled restart waits for it, so players see one countdown and one restart.
- It works right away for Minecraft (Java, PocketMine-MP, NeoForge, ATM10), Garry's Mod and 15 other Source and GoldSource games, Project Zomboid and Vintage Story. Other games need their chat command under **Warning command**. The list is in the [docs](docs/operations/warn-players.md).
- DayZ can't be warned this way, it takes no commands.
- Every warning is in the log as "Players warned:". If one can't be sent, the restart happens anyway.
- **Fixed:** the window can be moved by its title bar again. That broke in 1.25.6.0 with the move to .NET 10.
- **Project Zomboid:** stopping a server that WindowsGSM picked up while it was running also works when its RCON password was changed after the start. The server gets CTRL+C then and the world is saved.
- **Edit config** scrolls when the window is too small for it.
- **Discord bot:** the help and the server list show one entry per line. The two columns used to slip, so "Stop all servers" stood next to `!wgsm start`. The commands themselves always did the right thing.

More in the [release notes](releases/v1.25.7.0.md).

## 1.25.6.0 - 2026-12-29

A version of fixes, after tests with real servers of more than 40 games. The [release notes](releases/v1.25.6.0.md) have more, game by game.

- **Restart after a crash** gives up after 3 crashes in a row. The server stays off as Crashed and the log says why. It used to restart a broken server forever.
- A server that hangs is noticed. After 5 minutes without an answer the list shows **Not responding**. With the new switch **Restart when it hangs**, WindowsGSM restarts it.
- A server that closes on its own with exit code 0 is no longer called crashed.
- FiveM and PocketMine-MP can be installed and updated again.
- The addons SourceMod, MetaMod, AMX Mod X and Oxide load from their current sources.
- SteamCMD is tried up to three times when its first run fails. No more "Exit code: 7" and a second click on **Install**.
- Risk of Rain 2 and **DZSALModServer.exe** for DayZ are no longer offered. Nobody delivers them any more. What you have installed keeps running.
- Servers that kept running while WindowsGSM was closed get their stop command again. Their status and players are back at once.
- **Stop** shuts down a lot more games in order: 7 Days to Die, Empyrion, Conan Exiles, Heat, Insurgency: Sandstorm, Mordhau, Outlaws of the Old West, Space Engineers and Avorion. Blackwake is still ended at once, the game has no other way.
- Some of what the notes of 1.25.5.0 said about stopping was wrong, for 7 Days to Die and Blackwake among others. The release notes say what is true for each game.
- **Stop time limit** now holds for ATM10, NeoForge and DayZ too.
- The players column works for The Forest, Empyrion, Unturned, Rust, Reign of Kings, Blackwake, Heat and Space Engineers. It stays empty for Mordhau, Squad and current Minecraft: Bedrock Edition servers, they don't answer.
- Insurgency: Sandstorm signs in to Steam again. No More Room in Hell starts again, and Zombie Panic! Source no longer runs in LAN mode only.
- A new server never gets a port that another server is queried on, or an ID that still has files of a deleted server.
- **Import game server** keeps port, slots, map and name for Minecraft, NeoForge, ATM10 and DayZ.
- **Delete game server** deletes everything or nothing.
- **Backup** takes along saves that a game keeps outside its server folder: Project Zomboid with `-cachedir`, Farming Simulator 22 and 25, SCP: Secret Laboratory and The Forest.
- Updates of Minecraft: Bedrock Edition and Vintage Story keep your own packs and mods.
- The Discord bot waits for the network. Without a connection at the start it stayed off.
- A new bot admin starts without any server. An admin without a server list could control all of them.
- Log, Discord alerts and bot use the names from the window. Discord gets lines like "Restarted | Scheduled restart" now. If you filter by that text, change the filter.
- **Update Validate** is now **Check and repair files**.
- A new server is prefilled with `0 */8 * * *` as restart schedule, every eight hours. It was every day at 06:00. Existing servers keep theirs.
- **Start with Windows** is set up through the Task Scheduler itself, not through `schtasks`. Defender blocks that command, and the task would die after 3 days anyway.
- WindowsGSM runs on .NET 10. Nothing to install, the runtime is in the EXE. Plugins are compiled against .NET 10.
- The RedM plugin in the development folder loads the server from the current version list, like FiveM.

## 1.25.5.0 - 2026-12-28

The longer version is in the [release notes](releases/v1.25.5.0.md).

Name and privacy

- This program is now called **WindowsGSM Evolved**. Up to 1.25.4.16 it was WindowsGSM - MeFriendos.
- `WindowsGSM.exe`, the folders, `WindowsGSM.cfg` and the plugin interface keep their names. You update by replacing the EXE, and plugins keep working.
- **Send Statistics** is removed, with all of its code. It was on by default and sent Windows version, CPU, RAM and disk size at every start, and game and name of each running server every five minutes, to a Google Analytics account of the original project.
- Crash reports are removed. After a crash, the next start posted the crash log to a Discord channel. The address was hidden in the code and there was no setting for it. This came with the original code. No idea who reads that channel. Crash logs now stay in the `logs` folder as `CRASH_<date>.log`.
- The public IP is only looked up when a feature needs it. Older versions asked ipinfo.io every two minutes, on every installation.
- The Patreon button and **Donor Connect** are removed. Everyone can pick an **Accent color**.
- Removed an unused function that could download an updater EXE from the original project's repository.

Stopping servers

- Servers get time to save and close: 60 seconds, 120 for Project Zomboid, Valheim, Enshrouded, 7 Days to Die, ARK: Survival Evolved, Conan Exiles and Avorion, 180 for ATM10 and NeoForge. Up to now most were ended after 10 seconds, some at once.
- New field **Stop time limit** under **Edit config**, from 10 to 1800 seconds.
- Several games that were ended without warning get CTRL+C first. Not all of that held up, see 1.25.6.0.
- Project Zomboid gets `save` and `quit`, over RCON when the console isn't there.
- A Minecraft: Java Edition server that WindowsGSM picked up without the console gets `stop` over RCON and is no longer ended at once.
- Stopping several servers at the same time could end one of them without a clean shutdown. They take turns now.
- When a stop takes long, the log says that WindowsGSM is waiting. When the server has to be ended after the limit, Discord gets "Stop timed out, process ended".
- **Kill process** works while a server is saving and closing.
- Closing WindowsGSM asks first when servers are busy, then waits until all of them have stopped.

Main window

- The main window is rebuilt. Same layout, nothing removed, dark and light theme both stay.
- **Start**, **Stop** and **Restart** come first and have icons. The icons are Fluent UI System Icons by Microsoft (MIT License).
- A line next to the buttons says how many servers are running and how many players are online.
- A crashed server shows as **Crashed** in red. The list only said Stopped.
- The settings of a server fit without scrolling.
- The restart schedule is shown in words, like "Every 8 hours", with the next time.
- An empty console says why it is empty.
- **Settings**, **Plugins**, **What to report** and **CPU cores** follow the light theme. They were always dark.
- **About** names the original WindowsGSM by TatLead and Raziel7893's fork. **Licenses** shows the full license texts.
- New logo: three server towers that rise from left to right, on blue. The idea is from the original logo, the drawing is new.
- New names, for everyone who knows the old ones:
  - **Toggle Console** is now **Console window**, **Manage Addons** is now **Addons**, **Kill** is now **Kill process**.
  - **Auto Restart** is now **Restart after a crash**, **Auto Firewall** is now **Firewall rules**.
  - **Restart Crontab** is now **Scheduled restart**, and its **Edit** button is now **Change**.
  - **Discord Alert** is now **Discord alerts**. Its buttons **Edit**, **Set Message**, **Settings** and **Test Alert** are now **Webhook**, **Message**, **What to report** and **Send test**.
  - **Process Priority** is now **Priority**, **Set Affinity** is now **CPU cores**, **Embed Console** is now **Console inside WindowsGSM**, **Log** is now **WindowsGSM log**.
  - Menus: **Install GameServer**, **Import GameServer** and **Delete GameServer** are now **Install server**, **Import server** and **Delete server**. **Start All Servers**, **Stop All Servers** and **Restart All Servers** are now **Start all**, **Stop all** and **Restart all**. **Global Server List Check** is now **Steam server list check**, **Online Documentation** is now **Documentation**, **Software Updates** is now **Check for updates**.
  - **Settings**: **Start WindowsGSM on Login** is now **Start with Windows**, **Minimize on Start** is now **Start in tray**, **Auto Restart WindowsGSM on Crash** is now **Reopen after a crash**, **UI Animation** is now **Window animation**, **WindowsGSM Theme** is now **Accent color**.
  - **What to report** (was **Discord Alert Settings**): **Auto Start Alert**, **Auto Restart Alert**, **Auto Update Alert**, **Restart Crontab Alert** and **Crash** are now **Auto start**, **Restart after a crash**, **Auto update**, **Scheduled restart** and **Crash**. **Auto Ip Update** is now **Public IP**, **Skip User Setup** is now **Keep webhook name**, **Send Join Codes** is now **Join codes**.
  - **Edit config** (was **Edit WindowsGSM.cfg**): the fields lost the word "Server", so **Server Port** is now **Port**. **Server Maxplayer** is now **Max players**, **Server Start Param** is now **Start parameters**.
  - Install and import: **Set Account** is now **Steam account**, **Send Token** is now **Send code**, **Old Server Directory** is now **Server folder**.
  - Discord bot: **Bot Prefix** is now **Command prefix**, **Admin List** is now **Admins**, **Add Admin ID** is now **Add admin**, **Edit Server ID** is now **Edit servers**.
  - Other labels only lost their capitals, for example **Toggle console** and **Restore backup**. Many messages and questions are reworded and say what to do next.

Discord bot

- The slash commands work. They were in the code but never registered with Discord, so typing `/` showed nothing.
- Every slash command checks who sent it. An admin with single servers only sees and controls those.
- `send` says whether the command reached the console, and `backup` reports a failed backup as failed. It always said "Backup Complete".
- When the bot can't start, the log gives the real reason. It used to blame the token every time.
- A webhook that answers slowly is given up after 10 seconds. It could hold up the restart after a crash.

Backup and restore

- A backup only counts when it is complete, and older ones are removed after that. The oldest backup used to go first, so a failed backup could cost you one.
- **Backup** writes straight into the archive. No more copy of everything in the temp folder.
- Project Zomboid: the worlds in `servers\<ID>\Zomboid` are in the default backup now.
- **Restore backup** replaces everything or changes nothing. A failed restore could leave the server folder half deleted.
- It asks before it restores. One click was enough to replace the files.

Fixes

- A server that closes right after the start is reported as crashed. It could stay "Started" in the list.
- **Auto update** always starts the server again, also when the update failed.
- **Install server** and **Import server** never use a folder that already holds files. **Import server** deleted such a folder with everything in it.
- **Import plugin** finds the plugin anywhere in the ZIP. One broken plugin no longer keeps the others from loading, and its errors are in `logs\plugins`.
- A changed restart schedule applies while the server runs.
- Updates of FiveM, Vintage Story and PocketMine-MP download first and replace then. A failed download could cost you the server.
- Known limit: installing and updating FiveM ends with an error in this version, its download page has moved.
- Deleting server 1 also took the firewall rules of servers 10 to 19. Now only the rules of the deleted server go.
- `WindowsGSM.cfg`: a value without quotes is read correctly, and a full disk can't leave an empty config.
- A server bound to `0.0.0.0` shows its player count.
- Player names could be missing in the player list.
- Started by Windows at logon, WindowsGSM wrote some logs to the wrong place.
- The console follows the output while you are at the bottom and stays put after you scroll up. It could jump back to the top with every line.
- The console keeps its text after the server stops.
- **Hardware acceleration** worked the wrong way round.
- **Addons** for DayZ hid `@Trader` when `@TraderPlus` was active.
- **CPU cores** works on PCs with 32 or more cores.
- **Discord alerts**: a game name with quotes no longer breaks the alert, and the pause between two alerts of the same kind counts per server.
- **Addons** for GoldSource games: AMX Mod X and MetaMod-P were never recognized as installed.
- Without a network, the IP lookup for a new server ended in an error. WindowsGSM suggests 0.0.0.0 then.

## 1.25.4.16 - 2026-12-28

- Fixed a bug in 1.25.4.15: **Stop**, **Restart** and scheduled restarts ended ATM10 and NeoForge servers at once, without saving. Progress since the last autosave could be lost. 1.25.4.14 and older were fine.
- WindowsGSM no longer crashes at start when Defender blocks the command behind **Start WindowsGSM on Login**. Defender has reported `schtasks /create ... /sc onlogon` as `Trojan:Win32/Commando.C!ml` since 28 December 2026.
- The task is only created or removed when you flip the switch.

## 1.25.4.15 - 2026-12-28

- ATM10 and NeoForge servers save before they stop. They get `save-all flush`, WindowsGSM waits for `Saved the game` and sends `stop` then. In older versions the process was ended 30 seconds after `stop`, which could cut off a big world while it was saving.
- An ATM10 or NeoForge server that kept running while WindowsGSM was updated gets both commands over RCON.

## 1.25.4.14 - 2026-12-19

- The `console.log` of Garry's Mod and other Source servers gets a dated name before each start, like `console-20261218-233005.log`. All runs went into one file that kept growing.

## 1.25.4.13 - 2026-12-09

- **Update on Start** also works for restarts. A restart used to skip the update without a word, so a server could stay on an old build for days.

## 1.25.4.12 - 2026-12-08

- A failed SteamCMD update is no longer logged as `Server: Updated`. The log says `Server: Fail to update` with the installed and the available build.
- **Update Validate** repairs servers that are stuck on an old build because Steam no longer provides its file list.

## 1.25.4.11 - 2026-11-23

- The console of Source servers such as Garry's Mod stays hidden when Toggle Console is off. SRCDS brought it back shortly after the start.

## 1.25.4.10 - 2026-11-22

- Project Zomboid's RAM can be set with `-Xmx` and `-Xms` in the start parameters. Without them it stays at 16 GB.
- The docs are rewritten, and every built-in game has its own guide.

## 1.25.4.9 - 2026-11-22

- DayZ and Arma 3 still start with the installed Workshop mods when SteamCMD can't log in or download, for example while Steam Guard waits.
- Workshop updates only replace mods that changed and keep one backup. Every start copied all mods into a new backup, which could fill the drive.
- Workshop updates leave at least 5 GB free and are skipped otherwise.
- A Workshop download is tried once more when SteamCMD exits before the login.

## 1.25.4.8 - 2026-11-10

- Installs, updates and Workshop downloads with a Steam account use the login SteamCMD has saved, when it works for that account. That means fewer Steam Guard prompts. Otherwise the saved password is used.
- The password helper connects to Steam once after saving, so SteamCMD can keep the login.

## 1.25.4.7 - 2026-11-01

- Source servers stay on a normal Windows console, and WindowsGSM reads their output from the console log. This gets rid of the GetNumberOfConsoleInputEvents crash of Garry's Mod after its start.
- Project Zomboid and SCP: Secret Laboratory have their original game icons.

## 1.25.4.6 - 2026-10-30

- ATM10: `config/neovitae/materials.json` now comes from the pack and is no longer kept as a setting of the server. This fixes the registry mismatch with extra materials when joining.
- A manual update to the same version can repair this file, also when the server already reports 8.3. When the files match, nothing is reinstalled.
- The full update backup keeps the previous registry definitions. The docs list the materials the pack removed and what that means for a world.

## 1.25.4.5 - 2026-10-30

- The ATM10 update check no longer rejects the two CC:Tweaked versions that come with the server pack. What the pack brings stays as it is, and NeoForge picks the version.
- Additional mod bundles that overlap are still caught, and separate additional mods are kept.
- Both CC:Tweaked cases are tested inside the finished EXE as well.

## 1.25.4.4 - 2026-10-29

- ATM10: leftover older JARs are replaced when the new pack brings all of their mod IDs. This fixes the reported conflict between CC:Tweaked 1.113.1 and 1.120.2. Additional mods with their own IDs are kept. Bundles that overlap and have extra IDs still stop the update.
- DayZ and Arma 3 can download Workshop mods before each start, set up in a `WorkshopMods.cfg` per server.
- All mod folders are prepared first and every download is checked. Signing keys are managed, and when something fails the previous files come back.
- The docs explain the Workshop setup and what to do after an interrupted download.

## 1.25.4.3 - 2026-10-29

- ATM10 showed an outdated pack identity in BCC. After an update the log now has the version that is really installed, not the earlier result from the web.
- Additional ATM10 mod JARs are kept. WindowsGSM remembers by SHA-256 which files belong to the pack. The first migration needs the previous original server ZIP.
- An ATM10 update stops before it changes anything when files or mod IDs collide.
- ATM10 has its own logo, DayZ keeps its game image.
- The encrypted login is checked for the built-in servers with a Steam account and for all current MeFriendos plugins.
- The DayZAuto SDK example reads the login the central way and stops before a Workshop download when the login data can't be read.
- The standalone file name Minecraft_NeoForge is recognized next to the earlier NeoForge name. No double entries.
- The docs keep anonymous SteamCMD downloads and account logins apart and link the new standalone NeoForge plugin.

## 1.25.4.2 - 2026-10-29

- The saved Steam password can be encrypted for your Windows user (DPAPI). A setup script comes with it.
- New: Minecraft: NeoForge next to ATM10, with the official installers, a choice of version inside one Minecraft family and firewall rules per server.
- NeoForge has its official fox icon, with credits and license of the artwork.
- NeoForge updates make a full backup first and keep worlds, mods, configuration and JVM arguments.
- SteamCMD no longer gets a firewall rule on its own during installs and version checks. All server rules follow Auto Firewall.
- The Vanilla JAR is downloaded without asking for Java first, and the original installation error is kept.
- The built-in Vanilla Minecraft server is reworked. The Java Edition server name stays.
- Mojang downloads are checked before the runtime is replaced. The previous files are kept, and a failed switch is undone.
- Versions are read from the server JAR, and you can pin an exact stable release.
- The 64-bit Java version each release needs is detected. Your RAM parameters and server settings stay.
- Vanilla gets TCP game and UDP query rules per server, not a firewall exception for all of Java.
- The standalone plugin name Minecraft_Java is recognized. Vanilla has new checks for files, compiler and firewall.

## 1.25.4.1 - 2026-10-24

- DayZ shows its output inside WindowsGSM, read from the current RPT file in the profile folder.
- It follows new lines, a new log file and the shutdown, without showing older sessions again.
- The DayZ window is found reliably, and Toggle Console works when the window starts hidden.
- WindowsGSM no longer waits forever for a window, and the saved visibility stays.
- You can't type commands into the DayZ log view.

## 1.25.4.0 - 2026-10-24

- Arma 3, ATM10, Enshrouded, Farming Simulator 22 and 25, Project Zomboid, SCP: Secret Laboratory and Valheim are built in, with their icons.
- The standalone plugin repositories stay. Servers set up with those plugins are recognized without the plugin files.
- Install and Import don't show the bundled plugins twice.
- DayZ: fixes for name, slots and query port in the config, mission choice, custom config paths and doubled mod arguments.
- DayZ defaults are created locally. Other settings stay, and a changed config is backed up.
- The DayZ program file is found before Auto Firewall runs, and a stop tries a shutdown signal before it ends the process.
- Discord webhooks take the icons of the built-in games from this repository.
- Auto Firewall covers the game processes of Farming Simulator and SCP:SL. Each ATM10 server has its own rules for game and query port.
- When an update can't start its process, you get a normal SteamCMD error.

## 1.25.3.0 - 2026-10-22

First MeFriendos release from our own development branch.

- Auto Firewall has a switch per server. The setting is saved and applied before the server starts.
- Port rules you made by hand and the automatic rules of other servers are left alone.
- Plugins can use the shared helper that stops a process. This also fixes the solution build with the bundled Valheim example.
- Update checks and issue reports go to our repository.
- The window title shows the MeFriendos build name and version.
- Comes as a Windows x64 EXE with the .NET runtime inside.

Based on Raziel7893/WindowsGSM v1.25.2.2. See the [upstream changes](docs/development/upstream-changes.md) for what came from the parent fork.

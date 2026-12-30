# Changelog

## 1.25.9.0 - unreleased

- **The console has colors.** Errors are red, warnings yellow, lines about the network blue, players and chat green, everything else stays gray. Every colored line also has a small sign in front of it, a cross for an error, a triangle for a warning, a diamond for the network and a dot for players, so nobody has to tell the lines apart by color alone.
- Above the console you choose what to read: **All**, **Errors**, **Warnings**, **Network** or **Players**. Next to it is a search field that keeps only the lines with your text and marks the text in them. Search and choice work together, "timed out" under **Network** for example. Escape or the cross next to the field clears the search.
- **Errors** and **Warnings** show how many there were since the server started or the console was cleared. An error with a stack trace counts once, however many lines it has, and has one cross at its first line. A warning with a stack trace counts as one warning, and the trace below it does not count as an error.
- The list shows a red cross with a number next to the server name when its console has new errors: the ones that came since you last looked at that server. Select the server and the number goes away, the next error brings it back. **Errors** above the console still counts all of them. You see which server has something new to say without clicking through all of them.
- The console keeps the last 500 lines, as before. The last 500 errors, warnings, network lines and player lines are kept on top of that, so an error from an hour ago can still be read under **Errors** after the console has long moved on.
- Every game writes its console in its own way. Minecraft (Java, NeoForge, ATM10 and Bedrock), Garry's Mod and the other Source and GoldSource games, Project Zomboid and DayZ have rules of their own, and Arma 3 goes by the ones of DayZ. All other games and the plugins are sorted by words like "error", "warning" or "connected". That is less exact: a line can stay gray that you would call a warning, and an ordinary line with a word like "failed" or "error" in it can turn red and be counted. In Minecraft, DayZ and Project Zomboid, what players write or what they are called does not count as an error. Garry's Mod has no mark for chat in its console, it is just "Name: text", so a player who types "error" can turn a line red.
- Marking and copying work as before, with the mouse, CTRL+C and a right click for **Copy** and **Select all**.

## 1.25.8.0 - 2026-12-30

- **DayZ:** a server that shut itself down is no longer called crashed. A DayZ server can end with exit code -1 after a finished shutdown, the same code a crash leaves behind, and WindowsGSM went by that code. A shutdown through `#shutdown`, a mod or a restart schedule then left "Server: Crashed | Exit code -1" in the log and a crash alert in Discord, and without **Restart after a crash** a red **Crashed** in the list. On our own server that happened at every scheduled restart, three times a day. WindowsGSM now looks at the end of the server's own log, the `.RPT` file the server created in the profile folder when it started. When it ends with "Termination successfully completed", the log says "Server: Closed on its own", no crash alert goes out and the count of crashes in a row starts over.
- A DayZ server that crashed doesn't write that line, and is reported as crashed like before. So is one that ends in its first minute, because a server that goes down right after the start is a failed start, whatever its log says. An older log never counts, and when two logs appeared in the minute after the start, as with two servers that share one profile folder, WindowsGSM takes neither and reports the end as before.
- A server that closed on its own and is started again by **Restart after a crash** now gets "Server: Started | Closed on its own" in the log. Up to 1.25.7.0 that line was "Server: Started | Restart after a crash", right below "Server: Closed on its own", and read like a crash that never happened. The Discord alert says "Restarted | Closed on its own". This goes for every game.

## 1.25.7.0 - 2026-12-30

- New switch **Warn players** for each server, off by default. With it on, WindowsGSM writes into the game's chat before a scheduled restart, 15, 5 and 1 minute ahead: "Server restarts in 15 minutes".
- Times and text are yours to change under **Edit config**. **Warning times** takes up to 6 times from 1 to 120 minutes, like `30, 10, 1`. **Warning text** takes your own sentence, with `{minutes}` where the number belongs, for example `Neustart in {minutes} Minuten`. Empty fields use the defaults they show. A quotation mark in your text is sent as `'` and a semicolon as a comma, because several games read them as part of the command.
- **Auto update** warns as well. When an update arrives while players are online, they get the first warning, WindowsGSM waits that long and sends the later warnings in between, then it restarts the server. An empty server is updated at once, and the wait ends when the last player leaves. A server that doesn't tell WindowsGSM how many players are on it gets the full wait. Turning **Auto update** off during the wait cancels the update, and the log says so.
- When a scheduled restart is due within twice the longest warning time, the update waits for it and is installed with that restart. With the usual times that is a restart in the next 30 minutes, with a warning 120 minutes ahead it can be 4 hours. The players read one countdown and see one restart, and the log notes "An update is waiting".
- The message goes out with the chat command of the game: `say` for Minecraft (Java, PocketMine), NeoForge, ATM10, Garry's Mod, Counter-Strike (1.6, Condition Zero, Source, Global Offensive), Day of Defeat, Day of Defeat: Source, Deathmatch Classic, Half-Life: Opposing Force, Half-Life 2: Deathmatch, Left 4 Dead 2, No More Room in Hell, Ricochet, Team Fortress Classic, Team Fortress 2 and Zombie Panic Source, `servermsg` for Project Zomboid and `/announce` for Vintage Story. Every game in this list was tried with a real server. For other games and for plugins, enter the command under **Warning command** in **Edit config**, with `{message}` where the text belongs. Until then the switch is gray and says "Set a command in Edit config". A plugin can bring its own with a field `WarnCommand`.
- A server that WindowsGSM picked up while it was already running gets the message through its window, or over RCON for Minecraft, NeoForge, ATM10 and Project Zomboid, as far as RCON is set up in the files of the server. RCON is different in every game, so WindowsGSM only uses it where it knows the game. A game that takes no commands this way, like DayZ, can't be warned, and its switch says "This game takes no commands".
- Each warning is in the WindowsGSM log as "Players warned:" with the line that was sent. Over RCON, Project Zomboid confirms a message with "Message sent.", and the log shows that answer. When a warning can't be sent, the log says that too, and the restart happens all the same.
- Warnings whose time has already passed are left out. A server that starts 8 minutes before its restart only gets the warnings for 5 and 1 minute.
- **Fixed:** the window can be moved by its title bar again. In 1.25.6.0 it stayed where it was. A maximized window could not be pulled down from the top, and dragging the window to an edge of the screen did nothing. The same went for the **Licenses** window. The cause was the move to .NET 10.
- A maximized window follows a quick pull on its title bar. In all versions before, the window stayed maximized when the mouse had left the title bar before the window reacted.
- **Project Zomboid:** stopping a server that WindowsGSM picked up while it was running also works when the RCON password in the server files was changed after its start. WindowsGSM sees that the server refuses the login and sends CTRL+C instead, and the world is saved. Up to 1.25.6.0 it took the refused login for a sent command, waited out the time limit and then ended the server.
- **Edit config** scrolls when the window is too small for all its fields.
- **Discord bot:** the help of the bot (`!wgsm`) shows each command with its explanation in one line. Up to 1.25.6.0 commands and explanations stood in two columns, and as soon as one explanation wrapped, the ones below it slipped a line down: "Stop all servers" stood next to `!wgsm start`, "Start a server" next to `!wgsm stop`. The commands themselves always did what their name says.
- **Discord bot:** the server list (`!wgsm list`, `/list`) shows ID, status and name of a server in one line, for the same reason. A long server name used to push the names out of step with their IDs.

## 1.25.6.0 - 2026-12-29

- **Restart after a crash** now gives up on a server that keeps crashing. After 3 crashes in a row, with less than 10 minutes of running after each restart, the server stays off with the status Crashed and the WindowsGSM log says why. Before, WindowsGSM restarted a broken server forever.
- With **Discord alerts** on and **Crash** on under **What to report**, Discord gets a message with the status "Crashed repeatedly, not restarted".
- The count begins anew when you start, stop or restart the server, and after a scheduled restart or an automatic update. A crash after 10 minutes or more of running counts as the first of a new row.
- From the second crash in a row, **Backup on start** is skipped and the log notes it. Only the newest backups are kept, 3 by default, so the backups of a broken server would push out the good ones.
- WindowsGSM now notices a server that hangs. When a running server has answered queries since its last start and then gives no answer for 5 minutes, the list shows **Not responding** and the WindowsGSM log gets a line. When it answers again, the status goes back to Started.
- A server with the status Not responding shows its players as "– / 5", because nobody knows how many are still on it. It still counts as running in the line next to the buttons.
- Discord gets "Not responding, process running", and "Responding again" when the server answers again. Both belong to **Crash** under **What to report**.
- New switch **Restart when it hangs** for each server, off by default. With it on, WindowsGSM restarts a server after 5 minutes without an answer. The server gets its normal stop time to save first. The value is stored as `restartonhang` in the server's `WindowsGSM.cfg`.
- Such a restart counts like a crash for the limit of 3. At the limit WindowsGSM leaves the hanging server running and writes that to the log.
- After such a restart Discord gets "Restarted | Restart when it hangs", if **Restart after a crash** is on under **What to report**. If the server can't be started again, the list shows Crashed.
- A server that is still loading, or whose query port is wrong or blocked, is never reported as hanging, because WindowsGSM only judges a server that has already answered.
- Games that WindowsGSM can't query are not checked. The same goes for plugins that query through Epic Online Services, because the answer comes from a service of Epic Games and says nothing about the server itself. The switch is disabled for them.
- The smallest window height is now 690. It was 650. With the extra row for **Restart when it hangs**, the settings of a server still fit without scrolling.
- A server that closes on its own is no longer called crashed. When a server ends with exit code 0 after running for at least a minute, the log says "Server: Closed on its own" and explains it: a shutdown command in the game, a mod that restarts the server, or the game's own restart schedule, as DayZ has one. With **Restart after a crash** on, the server is started again as before. It doesn't count for the limit of 3, and Discord gets no crash message. A crash is logged with its exit code, for example "Server: Crashed | Exit code -1073741819".
- FiveM can be installed and updated again. The page WindowsGSM read the server builds from is gone. The builds now come from the version list of FiveM, and the default server files from the cfx-server-data project on GitHub.
- PocketMine-MP can be installed and updated again. PHP now comes from the PHP builds of the PocketMine team, in the version the installed PocketMine-MP asks for. An update first checks that the download really is a `.phar` program file and keeps the installed one if it isn't. A newer PHP brings its own `php.ini`. If yours differs, it stays next to the new one as `php.ini.before-wgsm` and the log says so.
- **Addons**: SourceMod, MetaMod and AMX Mod X load from their current sources, Oxide for Rust from its GitHub releases. Before, the fixed addresses pointed at versions from 2020 or at files that no longer exist.
- A download that is cut off no longer leaves half a file behind. This goes for games, addons and config templates. The file that was there before stays, and the message names the host that didn't answer.
- SteamCMD is asked again, up to three times, when it ends with "Missing configuration" or reports a game as installed without having loaded a file. Both happen on its first run right after it has updated itself. Before, the installation ended with "Exit code: 7" and you had to click **Install** again. Seen with Conan Exiles, Counter-Strike: Source, Insurgency, Outlaws of the Old West, Risk of Rain 2 and Zombie Panic Source.
- Empyrion - Galactic Survival installs without a Steam account. WindowsGSM asked for one, although the server is free to download.
- When an installation can't start, the window now shows the reason. Before, it only said that the program file of the game was missing.
- When SteamCMD reports success, but the program file of the server isn't there, the installation now ends with "Install failed. Steam sent no server files." and the install log explains: "SteamCMD reported success, but the program file of the server is not there. Steam sent no files for this game. Some servers are only offered to a Steam account that owns the game, and some are no longer offered at all."
- Risk of Rain 2 is no longer offered under **Install server**. Its server was last updated in May 2022, and Steam now sends an empty package for it, so an installation could only fail. A server you already have keeps running, and its folder can still be imported.
- **DZSALModServer.exe** is no longer offered for DayZ. Its provider has taken the download down. A file that is already in the server folder is still used.
- A server that was already running when WindowsGSM was opened, for example after you replaced the EXE, now gets its stop command again. This goes for Source and GoldSource games, Rust, Barotrauma, Reign of Kings, Heat, FiveM, Avorion and Minecraft. Before, **Stop** and **Restart** could only end the process of such a server.
- Scheduled console commands reach such a server as well.
- For Source games, DayZ and Arma 3, **Console inside WindowsGSM** continues to show the output of such a server, with the last lines from before WindowsGSM was opened.
- The status and the players of running servers are back right after WindowsGSM is opened. Before, the list stayed empty until the first answer of each server.
- **Crashed** stays in the list after WindowsGSM is closed and opened again. A server that ended while WindowsGSM was closed shows Crashed too, and its log says "[NOTICE] The server was running when WindowsGSM was last open. It has ended since then."
- A crash of a server that WindowsGSM picked up while it was running is now recognized as a crash. Windows forgets how a process ended unless a program holds on to it, so such a crash was logged as "Closed on its own".
- **Stop** found no window for some servers and ended them at once. WindowsGSM hides the window of a server, and Windows only reports visible windows. The window is now remembered from the start and found again when it is hidden.
- While WindowsGSM was attached to the console of one server, to send CTRL+C or to find its window, a server started in that moment could end up in the same console. A later CTRL+C then went to both. Starts and console work now wait for each other. This also holds for SteamCMD when it opens its own window.
- **Stop time limit** now also holds for ATM10, NeoForge and DayZ. ATM10 and NeoForge waited at least 180 seconds and DayZ at least 40, whatever the field said. Two thirds of the time are for saving, the rest for closing.
- **Stop** now reaches Empyrion - Galactic Survival, and Conan Exiles with **Console inside WindowsGSM**. Both run without a console and keep a hidden window that shuts the server down in order. WindowsGSM now asks that window to close. Before, it found nothing to ask and ended the process at once.
- 7 Days to Die never got the request to shut down. The server takes neither CTRL+C nor a close request for its window, so **Stop** waited the whole time limit and then ended the process. WindowsGSM now sends `shutdown` to the Telnet console of the game, on this computer only, with the port and password from `serverconfig.xml`. The server saves and closes within seconds. If `TelnetEnabled` is off there, WindowsGSM can only wait for the time limit and end the process, as before. The notes of 1.25.5.0 said 7 Days to Die now gets its full time to save. It got the time, but not the request.
- Blackwake stayed in its menu at the first start after an installation, played the menu music and opened no port. The game creates `Admin.txt` and `Mod.txt` at that start and then can't read them. WindowsGSM now puts both files in place before the start, empty, so the first start already runs as a server.
- Blackwake is ended at once, as it always was. The game has no console and no command to shut down, and a request to close its hidden window makes it crash. The log now says so: "[NOTICE] This game has no way to shut down in order, so WindowsGSM ended its process." The notes of 1.25.5.0 named Blackwake among the games that get CTRL+C first. That was wrong, nothing changed for it then.
- Insurgency: Sandstorm, Mordhau and Outlaws of the Old West now shut down in order with **Console inside WindowsGSM** as well. In that mode they had no console that could take CTRL+C, so **Stop** ended the process at once. The notes of 1.25.5.0 said these games get CTRL+C first. That was only true with the switch off. They now start with `-log` in both modes, and WindowsGSM keeps the console they open hidden. The console window that Squad and Post Scriptum left on the desktop in this mode is hidden as well.
- Rust is no longer reported as ended by force after a normal stop. Rust saves on `quit` and then ends its own process with the exit code Windows also uses for a kill, so every stop logged "The server did not shut down normally."
- Outlaws of the Old West saves and closes its log within seconds, but its program stays open. WindowsGSM waited for the time limit, ended the program and warned about lost changes. It now closes the program once the log of the server says it is done, and writes "[NOTICE] The server finished shutting down, but its program stayed open. WindowsGSM closed it." Plugins can report the same with a method `bool HasShutDown(DateTime stopRequestedUtc)`.
- Insurgency: Sandstorm now and then does the same. Its log is closed a second after the stop, and the program is still there a minute later. WindowsGSM closes it the same way and writes the same notice.
- Heat now takes its shutdown command. Its console reads the keyboard itself and never saw text that was only posted to its window, so every **Stop** ended Heat by force after the time limit. WindowsGSM now types `/shutdown` into that console as key presses.
- Reign of Kings and Heat shut down in order, but the small program WindowsGSM starts them through stays open. WindowsGSM waited for the time limit and then warned about lost changes. It now sees that the server itself is gone, closes what is left and writes the same notice.
- Space Engineers has the same habit: it unloads the world and signs off from Steam, and its program stays open. WindowsGSM closes it once its log says "Steam closed".
- Space Engineers with **Console inside WindowsGSM** was ended at once. It ran with `-noconsole` in that mode and had nothing that could take a stop. It now starts with `-console` in both modes and gets CTRL+C. WindowsGSM keeps the console window hidden.
- Conan Exiles gets 300 seconds to stop by default. It needed just under two minutes in our tests, which was too close to the 120 seconds it had.
- Avorion with **Console inside WindowsGSM** did not take `/save` and `/stop` and was ended after the time limit. It now gets CTRL+C when it is still running 10 seconds after `/stop`.
- Onset no longer offers **Console inside WindowsGSM**. The server ends with an error right after the start in that mode. A server that had the switch on runs in its own window.
- A game that doesn't offer **Console inside WindowsGSM** always runs in its own window. Before, a switch left on from an older version could still start it the other way.
- When a server ends because Windows can't find a DLL it needs (exit code -1073741515), the log now says so and names the folders `_CommonRedist` and `Engine\Extras\Redist` of the server, where games keep the installers that Steam would run and SteamCMD doesn't.
- The players column works for more games. The Forest and Empyrion answer the Steam query and were never asked. Unturned answers on its game port and was asked on the next one. Rust refuses a query port that is its game port and picked the next one itself, so WindowsGSM asked the wrong port. Rust now gets `+server.queryport` on its start line, unless you have set one yourself. Reign of Kings answers on the port its settings file calls `steamAuthPort`. Servers you already have keep their settings: for these games WindowsGSM now asks the port the game really uses, whatever **Query port** under **Edit config** says.
- The players column works for Blackwake, Heat and Space Engineers. Blackwake answers on the port its `Server.cfg` calls `sport`, Heat on `steamAuthPort` from its settings file, Space Engineers on its game port. All three were asked on a port nobody listens on.
- A server that answers a query with 0 slots, as Reign of Kings does, shows the slots from **Edit config**. Before, the column said "0 / 0".
- Insurgency: Sandstorm signs in to Steam again. The start line always carried `-GSLTToken=`, also when no token was set, and Steam refuses a login with an empty token. The server ran, but answered no queries. The token is now only passed when there is one. A server name with spaces also arrives complete, it was cut off after the first word.
- No More Room in Hell stopped at the start with the Windows message "Entry Point Not Found" for `steamclient.dll`. The server brings Steam files that don't fit together. Zombie Panic! Source brings none and ran in LAN mode only ("Unable to load Steam support library"). Both now get the files from SteamCMD before every start. A file that is replaced stays next to the new one with the ending `.before-wgsm`.
- Minecraft: Bedrock Edition: the players column only works for servers that still answer the status question of the older network protocol RakNet. Current servers, seen with 1.26.71, only speak NetherNet and have no such question. Their column stays empty, and **Restart when it hangs** never acts on them, because WindowsGSM only judges a server that has answered before.
- Barotrauma shows its players when the server is public. A server with `IsPublic="False"` in `serversettings.xml` opens no query port, so its players column stays empty.
- Mordhau: the players column stays empty. The current server opens no query port, also when it is started by hand without WindowsGSM, so there is nobody to ask.
- Squad: the players column stays empty. Since version 7 the server keeps its place in the server list at Epic and no longer answers the Steam query, although it still opens the query port.
- A new server never gets a port that another server uses as its query port. Project Zomboid gets two ports, because it needs the one after its game port as well. A Zomboid server that doesn't run on port 16261 gets that second port at every start with `-udpport`, so two servers on one machine don't both take 16262. A `-udpport` in the start parameters or a `UDPPort` you changed in the INI file counts instead.
- A new server never gets an ID under which files or backups of an earlier server are left. Before, only the `serverfiles` folder was looked at, so a new server could take over the backups of a deleted one and delete them when it made its own. The log names each ID that was skipped and why.
- **Import game server** keeps the port, the slots, the map and the name of the imported server for Minecraft, NeoForge, ATM10 and DayZ. These games get their values written into `server.properties` or `serverDZ.cfg` at every start, and the first start after an import wrote the values of a new server over what the imported one had set. The log says what was taken over, for example "Import: Taken from the files of this server: port 25570, 50 slots." A port that another server here already uses is not taken, and the log says which port the server gets instead.
- **Import game server** no longer treats a folder as free when files lie next to its `serverfiles` folder.
- **Delete game server** deletes everything or nothing. Before, a file that was still open in another program stopped the deletion halfway and left a server without config in the list. Now the log says "Nothing was deleted, because a program still uses a file or folder of this server." What Windows can't remove right away is removed at the next start of WindowsGSM.
- A `WindowsGSM.cfg` that another program has open for a moment, for example a backup tool or an editor, no longer makes a setting fall back to its default. WindowsGSM waits and tries again. If a setting can't be saved, the log says so and names the reason.
- `WindowsGSM.cfg` is also read with spaces around the equals sign and with capitals in the names, as it looks after editing by hand.
- **Backup** takes along the saves that a game keeps outside its server folder: Project Zomboid with `-cachedir`, Farming Simulator 22 and 25, SCP: Secret Laboratory and The Forest. This applies as long as the backup config of the server still has its default. The log names each of these folders, and **Restore backup** puts them back. Plugins can name such folders in a method `string[] GetSaveFolders()`.
- **Restore backup** keeps a link inside the server folder as a link and puts the files behind it. Before, the link became a copy of the folder.
- Servers of the same game can share a save folder outside their server folders, for example two Farming Simulator servers under one Windows user. **Restore backup** no longer replaces such a folder while another server that uses it is running. The log names that server and nothing is changed. When the other server is stopped, the restore goes through and the log notes that this server now has the saves from the backup as well.
- The update of Minecraft: Bedrock Edition replaces the server all at once or not at all. Before, an update that was cut off left a mix of old and new files.
- It also keeps what is yours: packs you added to `behavior_packs` and `resource_packs`, `server.properties`, `allowlist.json`, `permissions.json`, the `config` folder and the worlds. Before, the two pack folders were deleted and written anew, so your own packs were gone after every update. The packs of the game are still replaced, and files that a later version of the game adds arrive as well.
- The update of Vintage Story keeps your own files in `Mods`.
- **Import plugin** keeps the folders inside a plugin ZIP. Before, all files landed in one folder.
- The Discord bot waits for the network. Without a connection at the start of WindowsGSM it used to stay off until you started it by hand. Now it keeps trying and the log says "No connection to Discord, the bot keeps trying." with the reason. With a wrong token it stops and says "Discord does not accept the bot token."
- When **Message Content Intent** is off for the bot in the Discord Developer Portal, the bot now starts with slash commands only and the log says how to turn text commands on. Before, it didn't connect at all.
- A new bot admin starts without any server. Before, an admin without a server list could control all servers. **Add admin** now asks for the user ID and then for the servers: IDs separated by commas, 0 for all servers, empty for none. Admins you already have keep what they had.
- The log, the Discord alerts and the answers of the Discord bot now use the names from the window. The log says "Restart after a crash", "Scheduled restart" and "Check and repair files" where it said "Auto Restart", "Restart Crontab" and "Update | Validate". Scheduled commands are logged as "Scheduled command: ...", "Scheduled RCON command: ..." and "Scheduled program: ...".
- After a restart Discord gets "Restarted | Restart after a crash", "Restarted | Restart when it hangs" or "Restarted | Scheduled restart". After an automatic start or update it gets "Started | Auto start" or "Updated | Auto update". If you filter these messages in Discord by their text, adjust the filter.
- **Update Validate** in the **Update** menu is now **Check and repair files**. The button above the console says **Auto scroll: on** or **Auto scroll: off**.
- Questions are asked inside the window, with buttons that say what they do. Before, some were Windows message boxes with "Yes" and "No" in the language of Windows under an English question.
- A new server is prefilled with `0 */8 * * *` as its restart schedule: every eight hours, at 00:00, 08:00 and 16:00. It was `0 6 * * *`, every day at 06:00. **Scheduled restart** itself stays off until you turn it on, and existing servers keep the schedule they have.
- Long lines in the WindowsGSM log now wrap. Before, the end of a longer notice was cut off until you scrolled sideways.
- The buttons under a question leave room around their label. Longer ones like **Stop and close** touched the border.
- **Start with Windows** is set up through the Task Scheduler of Windows itself, not through the command `schtasks` any more. Windows ended a task created that way after three days, and with it WindowsGSM. Microsoft Defender has also blocked that command line since the end of December 2026, which made WindowsGSM crash at start with the switch on. A task you already have is replaced the next time you turn the switch on.
- Java versions are compared by number. Before, they were compared as text, so Java 9 counted as newer than Java 21.
- WindowsGSM now runs on .NET 10. .NET 8 gets no more security updates since November 2026. The release still carries its own runtime, so nothing has to be installed. Plugins are compiled against .NET 10 as well.
- The release ZIP is built by `tools/Build-ReleaseZip.ps1`. Links in its pages that point at files outside the ZIP now lead to GitHub. Before, the README in the ZIP showed no pictures and three links led nowhere.
- The release text names the releases page of this repository as the only official download and lists the SHA-256 of the EXE and the ZIP, taken from the files that are uploaded.
- The RedM plugin in the development folder loads the server from the current version list, like FiveM.

## 1.25.5.0 - 2026-12-28

- This fork is now called **WindowsGSM Evolved**. The title bar, **About**, the tray icon, the file properties and the name in Discord messages show the new name. Versions up to 1.25.4.16 were called WindowsGSM - MeFriendos.
- `WindowsGSM.exe`, the folders, the registry path, the scheduled task, `WindowsGSM.cfg` and the plugin interface keep their names. You update by replacing the EXE as before, and WindowsGSM plugins keep working.
- **Send Statistics** is removed, with all of its code. With the switch on, which was the default, WindowsGSM sent the Windows version, CPU, RAM and disk size at every start, and the game and name of each running server every five minutes, to a Google Analytics account of the original project. The stored setting is now set to off, so an older version doesn't begin sending again, and the stored random client ID is deleted.
- Crash reports are removed. After a crash, the next start posted the crash log (error text and stack trace) to a Discord channel. The address was hidden in the code, there was no setting for it and nothing in the app mentioned it. This came with the original code and we don't know who reads that channel. Crash logs now stay in the local `logs` folder as `CRASH_<date>.log`.
- The leftover file `logs\latest_crash_wgsm_temp.log` is deleted at start, so an older version can't send it later.
- The public IP is only looked up when a server has Discord alerts with **Public IP** on under **What to report**. Before, WindowsGSM asked ipinfo.io every two minutes on every installation. The server stats of the Discord bot and **Steam server list check** still look it up when you use them.
- Servers get time to save and close. After **Stop**, **Restart**, a scheduled restart, **Auto update** and when you close WindowsGSM, a server now has 60 seconds before its process is ended. Project Zomboid, Valheim, Enshrouded, 7 Days to Die, ARK: Survival Evolved, Conan Exiles and Avorion have 120 seconds, ATM10 and NeoForge 180. Before, the process was ended after 10 seconds, for some games at once or after 1 to 30 seconds. When the server closes sooner, WindowsGSM continues right away.
- New field **Stop time limit** under **Edit config** sets this time per server, from 10 to 1800 seconds. An empty field uses the default of the game and shows it. The value is stored as `stoptimeout` in the server's `WindowsGSM.cfg`.
- ARK: Survival Evolved, Blackwake, Onset, Outlaws of the Old West, Stormworks and The Forest were ended without any warning. With the embedded console (**Console inside WindowsGSM**), the same happened to Eco, Insurgency: Sandstorm, Mordhau, Post Scriptum, Risk of Rain 2, Space Engineers, Squad and Unturned. They now get CTRL+C first. If that can't be sent, WindowsGSM closes the server window.
- Avorion with the embedded console gets `/save` and `/stop`, as it already did with its own window.
- 7 Days to Die had its window closed right after CTRL+C and was ended a second later. Minecraft: Bedrock Edition was ended about five seconds after `stop`. Both now get their full time.
- Project Zomboid gets `save` and `quit` through the embedded console. Without that console WindowsGSM sends both over RCON, with `RCONPort` and `RCONPassword` from the server's INI file, and without RCON it sends CTRL+C. Before, the server only got CTRL+C.
- A Minecraft: Java Edition server that WindowsGSM picked up without the console gets `stop` over RCON, with the settings from `server.properties`, or CTRL+C when RCON is off. Before, it was ended at once.
- ATM10 and NeoForge servers without console and without RCON get CTRL+C. In 1.25.4.16 they were still ended at once.
- Stopping several servers at the same time could end one of them without a clean shutdown, because WindowsGSM can only be attached to one server console at a time. The stops now take turns at that step.
- When a stop takes longer than 15 seconds, the server log says that WindowsGSM is waiting and names the time limit. When WindowsGSM has to end a server after the limit, the log says so, and with **Discord alerts** on and **Crash** on under **What to report**, Discord gets a message with the status "Stop timed out, process ended".
- **Kill process** now works while a server is saving and closing. Before, it did nothing during a stop. During a restart, the server starts again afterwards.
- Plugins can set their own default with the field `public int StopSeconds`. A plugin that ends the process itself in its `Stop` function still does that, and the server log notes it.
- The main window is rebuilt. The layout stays: the server list on top, the settings of the selected server at the bottom left, its console at the bottom right. Nothing was removed. The dark and the light theme both stay.
- The buttons above the list are no longer colored blocks in capital letters. **Start**, **Stop** and **Restart** come first, then **Console window**, **Update**, **Backup** and **Addons**. **Kill process** stands alone on the right.
- **Start**, **Stop**, **Restart** and **Kill process** have icons. The menus and the bar on the left have new icons. All of them are Fluent UI System Icons by Microsoft (MIT License) and follow the dark and the light theme. The old icon files from the original are removed.
- A line next to the buttons says how many servers are running and how many players are online.
- A crashed server now shows as **Crashed** in the list, in red, and the line next to the buttons names it. A click on that line selects the server, the first one if several crashed. Before, the list only said Stopped. The status stays until you start, update or back up the server.
- With **Restart after a crash** on, a crashed server shows Restarting and then Started. If that restart fails, it shows Crashed. Before, a failed automatic restart left "Restarting" in the list for good.
- Each status has a colored dot, and stopped servers are paler. Players show as "2 / 40". While a running server doesn't answer queries, the list shows "– / 40". Uptime shows as "10 h 23 min". The PID column moved to the end.
- The settings of the selected server start with its name and **Edit config**. Below are the switches for starting and updating, then **Scheduled restart**, **Discord alerts** and **Console inside WindowsGSM** with **Priority** and **CPU cores**. Labels are short. Where the name alone doesn't say enough, a gray line below explains it.
- These settings fit without scrolling, also in the smallest window. The divider between the list and the lower half stays where you put it, also after a restart.
- The restart schedule is shown in words below **Scheduled restart**, for example "Every 8 hours", with the next time. Point at it to see the crontab line. A schedule without a simple description shows as "Custom schedule".
- **Priority** is a drop-down list. It was a slider.
- The console header names the selected server. An empty console says why it is empty: no output yet, the server uses its own window, the game can't be shown there, or the server was already running when WindowsGSM started, for example after you replaced the EXE. In that last case WindowsGSM can't show the output or send commands until the server is started again through WindowsGSM. **Stop** and **Restart** work as usual.
- New: **Open log folder** above the WindowsGSM log opens the `logs` folder.
- On a new installation the window opens at 1280 x 800. It was 1000 x 650, which is still the minimum.
- The list no longer redraws completely every second. Only values that changed are updated. A list sorted by a column is still sorted again each second.
- **Settings**, **Plugins**, **What to report** and **CPU cores** follow the light theme. They were always dark.
- The area behind an open panel or dialog is darkened. In the dark theme it turned white before.
- Buttons in the side panels, for example **Save** under **Edit config**, are no longer in capital letters.
- The status "Backuping" is now "Backing up", and "Backuped" is now "Backed up".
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
- The Patreon button, **Donor Connect** and its key check at windowsgsm.com are removed. Everyone can pick an **Accent color** under **Settings**.
- **Website**, **Discord** and **Documentation** open mefriendos.de/windowsgsm, the MeFriendos Discord and the docs in this repository.
- **About** names the original WindowsGSM by TatLead and Raziel7893's fork. **Licenses** opens a window with the full license texts of the program, the built-in plugins and all included libraries, plus the notes on images. **Original** opens the original's GitHub page.
- New logo: three server towers that rise from left to right, on blue. It keeps the idea of the original WindowsGSM logo, three server towers, and is drawn new for this project. You see it on the EXE, in the title bar, on the tray icon, on the splash screen, at **About** in the menu, as the default plugin picture, as the avatar of the Discord bot and as the default picture in Discord alerts.
- Discord alerts load the avatar and the status pictures from this repository. The status pictures are new.
- Removed an unused function that could download an updater EXE from the original project's repository.
- Discord bot: the slash commands now work. They were in the code but were never registered with Discord, so typing `/` showed none of them. The bot now registers `/list`, `/check`, `/stats`, `/start`, `/stop`, `/stopall`, `/restart`, `/send`, `/sendr`, `/update` and `/backup` when it connects, and they show up in every Discord server the bot is in. If Discord refuses the registration, the Discord bot log says why and the text commands keep working.
- Discord bot: every slash command checks who sent it. An admin who only has single servers under **Edit servers** sees only those in `/list` and in the suggestions, and can only control those. `/stopall` needs access to all servers. Without permission, or with a server ID that doesn't exist, the bot now says so.
- Discord bot: `stats` now works for bot admins who only have access to single servers. Before, the bot didn't answer. A backup or update started with a text command no longer holds up all other commands until it is done.
- Discord bot: `send` says whether the command reached the server console and, if not, why. Before, it said "Command sent" also for a console that only displays logs. `sendr` shows what the server wrote in the second after the command. `backup` reports a failed backup as failed. Before, it always said "Backup Complete". `stopall` names the number of servers it could not stop.
- Discord bot: when the bot can't start, the log gives the reason, for example no connection to Discord. Before, it always said the bot token was invalid. A long server list and a player list with more than 25 players are shortened with a note, before the bot sent nothing. Name and avatar are set once per start, not after every reconnect.
- **Backup** writes the archive under a temporary name and only counts it when it is complete. Older backups are removed after that. Before, the oldest backup was deleted first, so a failed backup could cost you one. A failed backup leaves no half-written ZIP behind.
- **Backup** writes the files straight into the archive. Before, it copied everything to the Windows temp folder first, which needed the space a second time. A path under `saveslocation` that doesn't exist is named in the server log, and if none of them exist the backup fails. Before, it wrote an empty backup. Files that another program holds open, such as logs, can be backed up. A backup folder inside a saved folder is left out.
- Project Zomboid: the worlds in `servers\<ID>\Zomboid` are now in the backup, as long as `saveslocation` in the backup config still names only the default `serverfiles` folder. They are next to that folder, so the default missed them. If you changed `saveslocation`, add the folder there yourself.
- **Restore backup** now either replaces everything or changes nothing. The current files are moved aside first and deleted only when the restore is complete. If anything fails, they are moved back. A damaged archive or a folder that is still in use changes nothing. Before, a failed restore could leave the server folder half deleted. During the restore the drive needs room for the current files and the restored ones. A server folder that is a link to another drive stays a link.
- **Restore backup** now asks before it restores, names the backup, and says that files created or changed after the backup are lost. Before, one click on **Restore** replaced the files at once.
- **Restore backup** now puts back a single file. When `saveslocation` in the backup config names a file and not a folder, the restore failed with an error if the file still existed, and created a folder with the file's name if it was missing. Older backups work too.
- Closing WindowsGSM: it now asks first when servers are being updated, backed up, restored or deleted, and names them. It then waits until all servers have stopped, also those that were still starting or already stopping. Before, it could close while they were still at it. A second click on X while it waits offers to close at once.
- Closing WindowsGSM: the tray icon is removed right away. Before, it stayed until the mouse moved over it. The window size is saved, also when you close a maximized window, which keeps the size it had before.
- A server that closes again right after the start is now reported as crashed. Before, it could stay "Started" in the list. An error inside a plugin during start or update is written to the server log, and the server goes back to Stopped. Before, the status stayed at "Starting" or "Updating".
- **Auto update** always starts the server again, also when the update failed. Before, an error during the update could leave the server off.
- **Install server** and **Import server** never use a folder that already holds files. A folder under `servers` with files but without `WindowsGSM.cfg` is not in the list. Before, **Import server** deleted such a folder with everything in it. Now both take the next free ID and the server log notes it. A failed import removes only its own unfinished copy, and an error in the plugin during install is shown.
- Plugins: **Import plugin** now finds the plugin folder anywhere in the ZIP. This also covers release ZIPs with a version in the name and a folder around the plugin. Before, it took the folder name from the name of the ZIP file, so a ZIP with another name ended up in the wrong folder or failed. A ZIP without a plugin gives a message. For a plugin that fails to load, `logs\plugins\<file>.log` lists the compiler errors with their lines. One broken plugin no longer keeps the others from loading.
- **Scheduled restart**: a changed schedule applies while the server runs. Before, it only applied after the next start. Scheduled programs with a full path as command now write their output log. An RCON schedule without `rconport` gives a message in the server log, and so does any other error in a scheduled task. Before, such an error could stop the schedule of that server.
- Updates of FiveM, Vintage Story and PocketMine-MP deleted the installed files before the download. When the download failed, the server was gone. Now the download is finished and checked first, and if anything fails the installed server stays as it was. For Vintage Story, only the files from the download are replaced. Before, everything in `serverfiles` except the `data` folder was deleted.
- Known limit: the download page for FiveM has moved, so **Install server** and **Update** for FiveM currently end with an error. An installed FiveM server is not changed by that.
- `WindowsGSM.cfg`: a value without quotes, for example after editing by hand, is read correctly. Before, it lost its first and last character, and an empty value caused an error. When a setting is saved, WindowsGSM writes a second file first and then replaces the old one, so a full disk or a crash can't leave an empty config.
- Without a network connection, looking up the IP of the PC for a new server ended in an error. WindowsGSM now suggests 0.0.0.0, which listens on every address.
- Deleting a server removed the firewall rules of every server whose ID starts with the same digits. Deleting server 1 also took the rules of servers 10 to 19. Now only the rules of the deleted server go. Deleting a Minecraft, NeoForge or ATM10 server also removes its port rules. Before, they stayed behind.
- **CPU cores**: a selection saved on a PC with more cores no longer breaks the setting, and on PCs with 32 or more cores the selection is applied correctly.
- **Discord alerts**: a webhook that fails or answers slowly is given up after 10 seconds. Before, it could hold up the restart after a crash. A game name with quotes no longer breaks the alert. The pause between two alerts of the same kind now counts per server. Before, all servers shared it, so an alert for one server could be dropped because of another.
- **Addons** for DayZ: a mod was hidden from the list when its name was part of an active mod's name, for example `@Trader` with `@TraderPlus` active. **Addons** for GoldSource games: AMX Mod X and MetaMod-P were never recognized as installed.
- A server bound to `0.0.0.0` is now queried at `127.0.0.1`, so its player count shows. Before, the query went to `0.0.0.0` and got no answer.
- The player list query (A2S) asked for its challenge with the wrong request, so the player names could be missing. It now follows the protocol, with and without a challenge.
- Started by Windows at logon, WindowsGSM ran with `system32` as its working folder, so some log files went to the wrong place or could not be written. It now always uses its own folder.
- Console: new lines are now added to the text. Before, the whole text was replaced for every new line, which could throw the view back to the top. With **Auto scroll** off it did so with every line. Now the view follows the output while you are at the bottom, stays where you are after you scroll up, and follows again when you go back to the bottom.
- Console: a line could be left out when the new text was exactly as long as the old one. It now shows up.
- Console: the output of a server stays readable after the server stops. It is cleared at the next start or restart. Before, the console was empty as soon as the server had stopped.
- **Hardware acceleration** under **Settings** worked the wrong way round. On now means the window is drawn by the GPU, off means by software.
- **Public IP** and **Keep webhook name** under **What to report** show the values of the selected server. Before, they kept the state of the server you looked at last.

## 1.25.4.16 - 2026-12-28

- Fixed a bug in 1.25.4.15: **Stop**, **Restart** and scheduled restarts of ATM10 and NeoForge servers ended the server process immediately without saving, because the stop didn't get the server's settings. Progress since the last world save (autosave) could be lost. 1.25.4.14 and older were not affected. The server now saves first (`save-all flush`, waits for `Saved the game`) and then stops.
- WindowsGSM no longer crashes at start when Microsoft Defender blocks the command behind **Start WindowsGSM on Login** (`schtasks /create ... /sc onlogon`, reported as `Trojan:Win32/Commando.C!ml` since a signature update on 28 December 2026). Before, the scheduled task was rewritten on every start, and with the switch on a blocked command ended WindowsGSM with "Access is denied".
- The task is now created or removed only when you flip the switch. An existing task stays as it is. If the command is blocked, WindowsGSM keeps running and writes an error to its log.

## 1.25.4.15 - 2026-12-28

- ATM10 and NeoForge servers save before they stop. **Stop**, **Restart** and the restart crontab now send `save-all flush`, wait up to two minutes for `Saved the game` in `logs/latest.log` and then send `stop`. The process is only ended when the server still runs three minutes after the stop began, and never sooner than one minute after `stop`. Before, it was ended 30 seconds after `stop`, which could cut off a big modded world while it was still saving.
- An ATM10 or NeoForge server that kept running while WindowsGSM was updated is picked up without the embedded console. Stopping it now sends `save-all flush` and `stop` over RCON, with the settings from `server.properties`. Before, such a server was ended at once without saving. Without RCON and without its own console window that is still the case.

## 1.25.4.14 - 2026-12-19

- The `console.log` of Garry's Mod and other Source servers with the embedded console gets a dated name such as `console-20261218-233005.log` before each start. Before, all runs went into one file that kept growing and could never expire by age. The file of a running server is locked and stays as it is.

## 1.25.4.13 - 2026-12-09

- **Update on Start** now also works for restarts. Before, a restart with the Restart button or the restart crontab skipped the update silently, so a server could stay on an old build for days. Only the start after a stop or a crash updated it. WindowsGSM now checks for an update on every restart and logs `Action: Update | Update on Start`.

## 1.25.4.12 - 2026-12-08

- A failed SteamCMD update is no longer logged as `Server: Updated`. WindowsGSM now checks whether Steam really finished it and otherwise logs `Server: Fail to update` with the installed and the available build. The Discord bot reports it the same way.
- **Update Validate** repairs servers that are stuck on an old build because Steam no longer provides its file list. SteamCMD reports this as `No connection` or `state is 0x6 after update job`, and no update could succeed until now.

## 1.25.4.11 - 2026-11-23

- The console of Source servers such as Garry's Mod stays hidden when Toggle Console is off. SRCDS shows its console again shortly after start, and when WindowsGSM had hidden it before that, the window stayed visible. WindowsGSM now keeps it in line with Toggle Console for as long as the server runs.

## 1.25.4.10 - 2026-11-22

- Project Zomboid's RAM can be set with `-Xmx` (and `-Xms`) in the start parameters. Without them it stays at 16 GB as before.
- The docs are rewritten to be easier to follow, and every built-in game now has its own guide.

## 1.25.4.9 - 2026-11-22

- DayZ and Arma 3 still start with the installed Workshop mods when SteamCMD cannot log in, download or confirm an update (for example while Steam Guard waits for confirmation). The skipped update is logged as a notice. A start is only cancelled when a configured mod folder is missing or a recovery is pending.
- Workshop updates only replace mods whose files changed and keep only the latest backup in `.wgsm-workshop-backups`. Previously every start copied all mods into a new backup and could fill the drive.
- Workshop updates leave at least 5 GB free and skip the update otherwise. A full drive could make SteamCMD lose its saved login, which then asked for Steam Guard again.
- When SteamCMD exits before reaching the login (for example because another instance is still closing), the Workshop download is retried once. Parallel Workshop jobs wait up to ten minutes for each other.

## 1.25.4.8 - 2026-11-10

- Uses SteamCMD's saved login for account-based installs, updates and Workshop downloads when it works for that account, avoiding repeated Steam Guard prompts. Falls back to the saved password otherwise.
- The password helper now connects to Steam once after saving, so SteamCMD can keep the login.

## 1.25.4.7 - 2026-11-01

- Keeps Source servers on a native Windows console and reads embedded output from their console log, avoiding Garry's Mod's GetNumberOfConsoleInputEvents crash after initialization.
- Uses the original Project Zomboid and SCP: Secret Laboratory game icons.

## 1.25.4.6 - 2026-10-30

- Synchronizes ATM10's pack-defined config/neovitae/materials.json instead of keeping an old registry definition as a server preference. This fixes the reproduced extra-material registry mismatch when joining.
- Allows a manual same-version update to repair this file even when the server already reports 8.3. Matching files still skip the reinstall.
- Keeps previous registry definitions in the full update backup and documents the official material removals and their world impact.

## 1.25.4.5 - 2026-10-30

- Fixes the ATM10 update check rejecting both CC:Tweaked versions shipped in the server pack. Pack-supplied candidates stay unchanged and NeoForge handles version selection.
- Keeps conflict protection for overlapping additional mod bundles and preserves separate additional mods.
- Tests both CC:Tweaked update cases directly inside the final self-contained EXE as well as source fixtures.

## 1.25.4.4 - 2026-10-29

- Replaces leftover older ATM10 JARs when all their mod IDs are supplied by the incoming pack, fixing the reported CC:Tweaked 1.113.1 / 1.120.2 conflict. Additional mods with separate IDs are kept; overlapping bundles with extra IDs still stop the update.
- Adds optional DayZ and Arma 3 Workshop downloads before each start through per-server WorkshopMods.cfg files.
- Stages all configured mod folders, checks per-item download success, manages signing keys and restores previous files on activation failure.
- Includes Workshop setup and interrupted-deployment recovery instructions.

## 1.25.4.3 - 2026-10-29

- Fixes ATM10's stale BCC pack identity and refreshes the installed version after updates instead of logging the earlier web result.
- Preserves additional ATM10 mod JARs with a SHA-256 pack ownership inventory; first-time migration needs the previous original server ZIP.
- Stops ATM10 updates before activation on unresolved file or mod-ID collisions.
- Uses the native ATM10 logo and keeps the native DayZ game image.
- Checks encrypted login compatibility for the built-in account-based servers and all current standalone MeFriendos plugins.
- Updates the DayZAuto SDK example to use the central credential reader and stop before a Workshop download when login data is unreadable.
- Recognizes the standalone Minecraft_NeoForge filename alongside the earlier NeoForge identifier, without duplicate server choices.
- Documents anonymous SteamCMD downloads separately from account login and links the new standalone NeoForge plugin.

## 1.25.4.2 - 2026-10-29

- Supports optional Windows user-bound DPAPI encryption for the saved Steam password, with a setup script.
- Adds Minecraft: NeoForge beside ATM10, using official installers, version selection within a chosen Minecraft family and per-server firewall rules.
- Gives NeoForge its own official fox icon, with the original artwork credits and license.
- Stages NeoForge updates with a full backup while preserving worlds, mods, configuration and JVM arguments.

- Removes unconditional SteamCMD firewall allowances from installation and version checks; all server rules follow Auto Firewall.
- Downloads the Vanilla JAR without requiring Java first and preserves the original installation error.
- Reworks the built-in Vanilla Minecraft server and keeps the existing Java Edition server name.
- Validates Mojang downloads before replacing the runtime, keeps previous runtime files and recovers failed activations.
- Reads versions directly from the server JAR and supports exact stable release pins.
- Detects each release's required 64-bit Java version and preserves existing RAM parameters and server settings.
- Uses central per-server TCP game and UDP query rules for Vanilla instead of adding a global Java firewall exception.
- Recognizes the standalone Minecraft_Java plugin identifier and adds Vanilla filesystem/compiler/firewall checks.

## 1.25.4.1 - 2026-10-24

- Adds embedded DayZ console output from the current RPT file in the configured profile folder.
- Follows new log lines, rotation and shutdown output without replaying older sessions.
- Fixes native DayZ window detection and keeps Toggle Console working when the window starts hidden.
- Stops waiting indefinitely for a native window and keeps the saved visibility setting.
- Disables command entry for the DayZ log view.

## 1.25.4.0 - 2026-10-24

- Builds in Arma 3, ATM10, Enshrouded, Farming Simulator 22/25, Project Zomboid, SCP: Secret Laboratory and Valheim, including their icons.
- Keeps standalone plugin repositories available and recognizes existing plugin server names without requiring the plugin files.
- Hides duplicate entries for the bundled plugins in Install and Import.
- Fixes DayZ name, slot and query-port synchronization, mission selection, custom config paths and duplicate mod arguments.
- Creates DayZ defaults locally, keeps unrelated settings and backs up changed configurations.
- Resolves the DayZ executable before central Auto Firewall runs and tries a shutdown signal before forced termination.
- Uses this fork for built-in game icons in Discord webhooks.
- Covers the Farming Simulator and SCP:SL game processes in Auto Firewall, and uses separate game/query port rules for each ATM10 server.
- Returns a normal SteamCMD error when an update cannot start a process.

## 1.25.3.0 - 2026-10-22

First MeFriendos release from our own development branch.

- Includes the per-server Auto Firewall switch with saved settings and synchronization before startup.
- Keeps manual port rules and other servers' automatic rules unchanged.
- Makes the shared process-stop helper accessible to plugins, fixing the solution build for the bundled Valheim example.
- Uses our repository for software update checks and issue reports.
- Shows the MeFriendos build name and version in the window title.
- Ships a Windows x64 executable with the .NET runtime included.

Based on Raziel7893/WindowsGSM v1.25.2.2. See the [upstream changes](docs/development/upstream-changes.md) for what came from the parent fork.

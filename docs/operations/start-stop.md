# Start, stop and close

## Starting a server

Select the server and click **Start**. Before the server itself starts, WindowsGSM does what you switched on for it:

1. **Backup on start** makes a backup.
2. **Update on start** downloads the newest version of the game server.
3. **Firewall rules** makes sure the Windows firewall lets the server through.

Then the status goes from `Starting` to `Started`. If the server doesn't come up, the log shows `Server: Failed to start` followed by an `[ERROR]` line with the reason.

## Stopping and restarting

- **Stop** asks the server to shut down the way the game intends, for example with its `quit` or `stop` command, and waits for it to save and close. If the process is still there when its time limit is up, WindowsGSM ends it and writes that into the log.
- **Restart** stops the server and starts it again. With **Update on start** on, the update runs in between.
- **Kill process** ends the process at once. The game can't save anything. Use it only when a server no longer reacts. It also works while a server is stopping and, since 1.27.0.0, while it is starting or restarting.

Since 1.27.0.0 WindowsGSM does one thing at a time with each server. If you click something while a backup or an update is running, the log tells you what is running and for how long, for example `Update has been running for 4 minutes.`

**Actions > More...** has the same actions for all servers: **Start all**, **Start all with Auto start**, **Stop all** and **Restart all**.

## How long a stop may take

Saving a big world takes time, so every server gets a time limit for closing. The limit is 60 seconds for most games, 120 for Project Zomboid, Valheim, Enshrouded, 7 Days to Die, ARK: Survival Evolved and Avorion, 180 for ATM10 and NeoForge, and 300 for Conan Exiles (120 up to 1.25.5.0). It applies to **Stop**, **Restart**, **Scheduled restart**, **Auto update** and to closing WindowsGSM. It's an upper limit. As soon as the server has closed, WindowsGSM carries on.

You can change the limit for one server under **Edit config** in the field **Stop time limit**, from 10 to 1800 seconds. Leave the field empty to use the game's default, which the empty field shows. Up to 1.25.5.0 a value below 180 had no effect for ATM10 and NeoForge, and a value below 40 none for DayZ.

When a stop takes longer than 15 seconds, the log says `Waiting for the server to save and close` and names the limit. If the server is still running when the time is up, WindowsGSM ends the process and logs `The server did not close within <n> seconds`. Changes since the game's last save may then be lost, so check the world and raise the limit for this server. With **Discord alerts** and **Crash** on, you also get a Discord message with the status `Stop timed out, process ended`.

What exactly a server is sent when it stops depends on the game. The guides for the individual games describe it. Before 1.25.6.0 we stopped a real server of more than 40 of the built-in games this way. Blackwake is the exception: the game has no way to shut down in order, so WindowsGSM ends its process and says so in the log.

## When a server stops by itself

If a server's process ends while its status is `Started`, WindowsGSM logs `Server: Crashed` and the list shows `Crashed` in a red row until you start the server again. That also happens when the game shuts itself down, for example through an in-game command or its own restart timer. With **Restart after a crash** on, WindowsGSM starts it again right away. Since 1.25.6.0 it gives up after 3 crashes in a row.

Since 1.25.6.0 a server that closes by itself is told apart from a crash. When it ends with exit code 0 after at least a minute, the log says `Server: Closed on its own`. With **Restart after a crash** on it is started again as before, but it doesn't count for the limit of 3 and Discord gets no crash message. [Automation](automation.md#come-back-after-a-crash)

The next line in the log is then `Server: Started | Closed on its own`. Up to 1.25.7.0 it was `Server: Started | Restart after a crash`. That named the switch that started the server, not a crash.

DayZ is a special case. A DayZ server can end with exit code -1 after a finished shutdown, the same code a crash leaves behind. Up to 1.25.7.0 a shutdown through `#shutdown`, a mod or a restart schedule of the game was therefore logged as `Server: Crashed | Exit code -1`. Since 1.25.8.0 WindowsGSM reads the end of the `.RPT` file the server created in the profile folder when it started. When it ends with `Termination successfully completed`, the server closed on its own. [DayZ](../servers/dayz.md#restarts-of-the-game-itself)

A server that hangs while its process keeps running is a different case: [When a server hangs](automation.md#when-a-server-hangs)

Since 1.26.0.0 two more cases are handled. A server that doesn't come back after a scheduled restart, an update or a crash gets 3 tries, if **Restart after a crash** is on. **Kill process** ends the tries. If it still doesn't start, the list shows `Crashed` and Discord gets "Failed to start, server is off". Without the switch, the message comes after the first failed start. And a server that shuts itself down 5 times in a row, each time after less than 10 minutes of running, isn't started again. Discord gets "Keeps closing, not restarted".

## Hiding and closing WindowsGSM

There are three ways to get the window out of sight, and they do different things:

| What you do | What happens to your servers |
| --- | --- |
| **Hide** in the title bar, or minimize | Nothing. WindowsGSM keeps running in the notification area next to the clock. Click its icon to open the window again. |
| Close the window with **X** | WindowsGSM warns you how many servers are running, and names servers that are being updated, backed up or restored. If you confirm, it stops them all, waits until they have saved and closed, and exits. A second click on **X** while it waits offers to close at once. |
| End `WindowsGSM.exe` in Task Manager | The servers keep running without WindowsGSM. At its next start it finds them again and shows them as `Started`. |

While WindowsGSM isn't running, nothing watches your servers: no automatic restarts, no updates, no scheduled tasks and no Discord alerts. A server that ends in that time stays off until WindowsGSM is back.

## Opening WindowsGSM again

Since 1.27.0.0 WindowsGSM remembers for every server whether it should be running. For a server with **Auto start** on, that means:

- **You close WindowsGSM and open it again:** What was running comes back. What you stopped stays off.
- **Windows restarts, or you sign in again:** Every server with **Auto start** on starts, even one you had stopped before. If it should stay off, switch off its **Auto start**.

Scheduled restarts work as before.

Here is every case after closing and reopening WindowsGSM:

| The server | What happens |
| --- | --- |
| Is still running | WindowsGSM picks it up and shows it as `Started`. |
| Was off. You stopped it, it crashed or closed on its own and wasn't restarted, or its last start failed. | It stays off, also with **Auto start** on. The log then says `Auto start leaves the server off` and why. A crashed server still shows `Crashed`. |
| Was running when you closed WindowsGSM with **X** | It starts again if **Auto start** is on. |
| Ended while WindowsGSM wasn't running | It starts again if **Auto start** or **Restart after a crash** is on. |
| Was in the middle of a restart | The restart is finished, also without **Auto start**, unless you had closed WindowsGSM with **X**. |
| Was in the middle of an update | The update runs again before the next start. |
| Was in the middle of a restore | It stays off until you restore the backup again. The log says where the files from before are. |

After Windows restarts or you sign in again, only **Auto start** counts. Servers without it stay off, even if they were running before.

The first time you open 1.27.0.0 after an older version, WindowsGSM has nothing to go by yet. That one time **Auto start** starts every server that has it on, as before.

## Update WindowsGSM itself

Since 1.26.0.0 WindowsGSM updates itself with one click. It looks for a new version when it starts and once a day, and shows a bar above the server list when there is one. Nothing is installed until you click **Install now**. **Release notes** shows what changed, **Later** closes the bar.

After the click, WindowsGSM downloads `WindowsGSM.exe` from the release page, compares it with the checksum of the release, swaps the file and opens again. Your servers keep running. If a server is busy at that moment, or a scheduled restart is due within 15 minutes, the update waits for it, and the bar says what it is waiting for.

If the new version doesn't open, the old one comes back by itself. After an update, **Help > Go back to version ...** returns to the version you had before. It is kept next to the program as `WindowsGSM.exe.old`.

Good to know:

- This works from 1.26.0.0 on. To get from an older version to 1.26.0.0 you still replace the file by hand, as described below.
- Some games don't write their console to a file. For their running servers the console stays empty after an update, until you restart the server. The same happens after a swap by hand.
- **Look for updates** under **Settings** switches the daily look off. **Help > Check for updates** still asks when you want it to.

### By hand

You can also replace the file yourself.

1. Download the new `WindowsGSM.exe` or the ZIP from the [releases page](https://github.com/PapaGordon/WindowsGSM-Evolved/releases).
2. Open Task Manager, go to **Details**, select `WindowsGSM.exe` and choose **End task**. Don't use **End process tree**, because that ends the game servers too.
3. Keep a copy of the old `WindowsGSM.exe`, then put the new one in its place. The folders `servers`, `configs`, `plugins`, `bin`, `backups` and `logs` stay as they are.
4. Start WindowsGSM. It picks up the running servers.

Pick a quiet moment for this. A server that ends in the minutes without WindowsGSM is only started again once WindowsGSM is back, and only with **Auto start** or **Restart after a crash** on. If you come from 1.26.0.1 or older, switch off **Auto start** one more time for servers you stopped on purpose, or they start together with the new version. [Opening WindowsGSM again](#opening-windowsgsm-again)

Each release lists what changed and anything you should know before updating. [Changelog](../../CHANGELOG.md)

## Deleting a server

**Servers > Delete server** removes the selected server after a confirmation. The server has to be stopped. WindowsGSM deletes the whole folder `servers/<ID>` with the game files, worlds and settings, and removes the firewall rules WindowsGSM created for it. Backups you made earlier stay in the backup folder.

There's no undo. Make a backup first if you might want the world back.

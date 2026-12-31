# The main window

Everything you do with a server happens in one window. This page goes through it from top to bottom, so you know where to look.

![The main window with two example servers, both running](../images/main-window.png)

## Title bar

- **Website** and **Discord** open our project page and the MeFriendos Discord.
- **Hide** sends WindowsGSM to the notification area next to the clock. Your servers keep running. Click the WindowsGSM icon there to bring the window back. Minimizing the window does the same.

Closing the window with **X** is different: it stops all running servers after a warning. [Start, stop and close](../operations/start-stop.md)

## Left edge

The narrow bar on the left switches between three views:

- **Home** is the server list described on this page.
- **Dashboard** shows CPU, memory and disk usage of the machine, how many servers are installed and running, and a chart of the players on each server.
- **Discord Bot** sets up remote control through Discord. [Discord bot](../operations/discord-bot.md)

At the bottom of the bar:

- **Plugins** lists the plugins that are loaded and lets you add more. [Plugins](../reference/plugins.md)
- **Settings** holds the options of the app itself. [App settings](../reference/settings.md)

## Menu bar

| Menu | What's in it |
| --- | --- |
| **Servers** | **Install server** downloads a new server. **Import server** takes over a server folder you already have. **Archive server** puts a stopped server away without deleting anything, see [The archive](#the-archive). **Delete server** removes the selected server and its files. |
| **Actions** | Start, stop and restart the selected server. **More...** does the same for all servers at once. Also **Toggle console**, **Update**, **Check and repair files** (called **Update Validate** up to 1.25.5.0), **Backup** and **Restore backup**. |
| **Browse** | Opens folders of the selected server in Explorer: **Server files**, **Server configs**, and under **Server backups** the backup files and the backup settings. |
| **Tools** | **Steam server list check** asks Steam whether your server is listed publicly. **Install addons** adds mod frameworks to servers that support them, such as SourceMod or Oxide. |
| **Help** | **Documentation** opens these docs. **Report an issue** opens our issue tracker. **Check for updates** checks for a newer version. After an update with one click, **Go back to version ...** brings the previous version back. **About** shows the version and where the program comes from. Its **Licenses** button opens a window with all license texts. |

## Server list

Each row is one server.

| Column | Meaning |
| --- | --- |
| **ID** | The server's number. Its folder is `servers/<ID>`. |
| The icon | The game. Hover over it to read the game's name. |
| **Status** | What the server is doing, with a colored dot: `Stopped`, `Starting`, `Started`, `Stopping`, `Restarting`, `Updating`, `Backing up`, `Restoring`, `Deleting`, `Crashed` or `Not responding`. |
| **Server name** | The name you gave it. Since 1.25.9.0 a red cross with a number next to it shows new errors in the server's console. [Colors and filters](#colors-and-filters) |
| **IP address**, **Port**, **Query port** | Where the server listens. Players join with IP and port. |
| **Map** | The start map or world, for games that have one. |
| **Players** | Players online and the maximum, for example `2 / 40`, read from the running server every few seconds. A stopped server shows `0 / 40`. A running server that doesn't answer this question shows a dash in place of the first number, and not every game answers it. A server with the status `Not responding` shows the dash too. |
| **Uptime** | How long the server has been running, for example `10 h 23 min`. |
| **PID** | The Windows process ID while the server runs. Empty when it's stopped. |

Click a row to select it. The buttons above the list and the switches below it always act on the selected server.

A server whose process ended without you stopping it shows `Crashed` in a red row. The status stays until you start, update or back up the server. [When a server stops by itself](../operations/start-stop.md#when-a-server-stops-by-itself)

Since 1.25.6.0, a running server that answered before and then gives no answer for 5 minutes shows `Not responding`. Its process is still there, so it still counts as running. The status goes back to `Started` when the server answers again. [When a server hangs](../operations/automation.md#when-a-server-hangs)

### The update bar

Since 1.26.0.0 WindowsGSM looks for a new version when it starts and once a day. When there is one, a bar above the server list says so, for example "Version 1.26.1.0 is out, you have 1.26.0.0. Your servers keep running during the update." **Install now** installs it, **Release notes** opens the page of the release, **Later** closes the bar. Nothing is installed without a click. [Update WindowsGSM itself](../operations/start-stop.md#update-windowsgsm-itself)

### The archive

A server you don't need right now doesn't have to be deleted. Stop it, select it and choose **Servers > Archive server**. It leaves the list, is no longer started or updated, and the Discord bot doesn't see it. Its files, settings and backups stay where they are.

The archive is a line below the list that says how many servers are in it. Open it and click **Bring back** next to a server to put it into the list again. Since 1.26.0.0.

## Buttons above the list

| Button | What it does |
| --- | --- |
| **Start** | Starts the server. If you switched them on, a backup and an update run first. |
| **Stop** | Asks the server to shut down and waits for it. |
| **Restart** | Stops and starts it again. |
| **Console window** | Shows or hides the server's own console window, for games that have one. |
| **Update** | Downloads the newest version of the game server. Only works while the server is stopped. |
| **Backup** | Makes a backup now. Only works while the server is stopped. |
| **Addons** | Switches installed mods on and off. Available for DayZ and for Source games such as Garry's Mod or Counter-Strike: Source. |
| **Kill process** | Stands alone on the right. Ends the process immediately. Nothing gets saved. For servers that hang. It also works while a server is starting, restarting or stopping. |

Buttons that make no sense in the current state are grayed out. You can't start a running server or update one that hasn't stopped yet.

The line next to the buttons says how many servers are running and how many players are online. When a server has crashed, the line names it instead. Click it to jump to that server.

## Bottom left: the selected server's settings

![The settings of the selected server](../images/server-settings.png)

The name of the selected server stands on top, with its game, its number and **Edit config** next to it. That button opens the basic settings: name, IP, ports, player slots, map and start parameters. [All settings](../reference/windowsgsm-cfg.md)

Below that:

- The switches **Auto start**, **Restart after a crash**, **Update on start**, **Auto update**, **Backup on start**, **Restart when it hangs** and **Warn players** automate the server. Where the name alone doesn't say enough, a gray line explains it. [Automation](../operations/automation.md)
- **Firewall rules** allows the server in the Windows firewall. [Firewall, ports and your router](../operations/network.md)
- **Scheduled restart** restarts the server at fixed times. The schedule is shown in words, for example "Every day at 6:00 AM", with the next time. **Change** sets a different one. [Automation](../operations/automation.md#restart-on-a-schedule)
- **Discord alerts** posts to a Discord channel when the server starts, crashes or updates. [Discord alerts](../operations/discord-alerts.md)
- **Console inside WindowsGSM** shows the server's output in the console on the right. It's grayed out for games that don't support it and takes effect at the next start.
- **Priority** and **CPU cores** decide how much CPU time the server gets and which CPU cores it may use. Leave both alone unless you have a reason.

Below that is the **WindowsGSM log**. Every action WindowsGSM takes shows up here with the time and the server's number, for example `[#3] Server: Started`. When something doesn't work, the reason is almost always in these lines. The window keeps the last 50 lines. The full log of each day is in the `logs` folder, which **Open log folder** opens.

## Bottom right: the console

The header names the selected server. With **Console inside WindowsGSM** on, the server's output appears here. For games that accept commands, type one into the field below and press Enter or **Send**. When the field is locked, it says why: "This game takes no commands", "Commands work once the server is running" or "Commands work again once you restart the server here". The last one is for a server that was already running when WindowsGSM started. **Auto scroll: on** keeps the newest line in view. Click it to switch that off. **Clear** empties the pane. What a server wrote stays readable after it stops and is cleared at its next start.

An empty console says why it's empty: the server hasn't written anything yet, it uses its own console window, the game can't be shown here, or the server was already running when WindowsGSM started. In that last case WindowsGSM can't show the output or send commands until the server has been started again through WindowsGSM. **Stop** and **Restart** still save and close Minecraft, NeoForge, ATM10, Project Zomboid and Valheim servers in that case. Since 1.25.6.0 they also send the stop command to Source and GoldSource games, Rust, Barotrauma, Reign of Kings, Heat, FiveM and Avorion, and Source games, DayZ and Arma 3 keep showing their output. Up to 1.25.5.0 such a server was ended when its time limit was up.

The window remembers its size for the next start. It can't get smaller than 1000 x 690, so the settings of the selected server always fit without scrolling. Up to 1.25.5.0 the smallest height was 650.

### Colors and filters

Since 1.25.9.0 the lines in the console have a color by what they are about. Colored lines also have a sign in front, so the color is never the only hint:

| Kind | Color | Sign | What it covers |
| --- | --- | --- | --- |
| Errors | red | cross | What the game reports as an error. |
| Warnings | yellow | triangle | What the game reports as a warning. |
| Network | blue | diamond | Ports, connections, Steam, RCON. |
| Players | green | dot | Who joins, who leaves, and the chat. |
| Everything else | gray | none | |
| Debug | dark gray | none | What a server or a mod writes all day and nobody needs. Since 1.26.0.0. |

The console stays dark in the light theme too, so the colors look the same in both.

Above the console you choose what to see: **All**, **Errors**, **Warnings**, **Network**, **Players** or **Debug**. **Errors** and **Warnings** show how many there were since the server started or since you clicked **Clear**. Since 1.27.0.0 a scheduled restart and an automatic update start at zero too, like a restart by hand. When WindowsGSM restarts a server after a crash or a hang, or because it closed on its own, the old lines and numbers stay, so you can read what happened. An error with a stack trace counts once, however many lines it has, and gets one cross at its first line. A warning with a stack trace counts as one warning. When nothing fits your choice, the console says so, for example "No errors so far."

Since 1.26.0.0 the numbers behind **Errors** and **Warnings** have a small cross. It sets the number back to 0. The lines themselves stay.

Debug lines are hidden under **All** unless you ask for them. Some games write a lot of them, DayZ dozens a second, and they would push everything else out of sight. **Debug** at the end of the row shows only these lines. **Debug: off** in the header of the console switches to **Debug: on** and mixes them in under **All**. That choice is kept per server. Hidden debug lines don't count for the last 500 lines the console keeps.

The field **Search the console** keeps only the lines with your text and marks the text in them. It works together with the choice on its left: "timed out" under **Network**, a player's name under **Players**. Escape or the cross in the field brings everything back.

In the server list, a red cross with a number next to the server name counts the new errors: the ones that came since you last had that server's console in front of you. Select the server and the number goes away, the next error brings it back. From 1,000 on it shows "999+". While the window is minimized or hidden in the tray, nothing counts as looked at, so the numbers wait for you.

Good to know:

- The console keeps the last 500 lines, as before. On top of that it keeps the last 500 errors, warnings, network lines and player lines. An error from an hour ago can still be read under **Errors** after the console has moved on.
- Every game writes its console in its own way. Minecraft (Java, NeoForge, ATM10), Minecraft: Bedrock Edition, Garry's Mod and the other Source and GoldSource games, Project Zomboid and DayZ have rules of their own, and Arma 3 goes by the ones of DayZ. In Minecraft, DayZ and Project Zomboid the chat and the names of players don't count as errors. Since 1.26.0.0 that also goes for Garry's Mod and the other Source games: WindowsGSM remembers who joined, so it knows the names. Only a player who is called "Error" still gets red chat. All other games and the plugins are sorted by words like "error", "warning" or "connected". That is less exact: a line can end up gray that you would call a warning, and a harmless line with "failed" in it turns red.
- Some games call things errors that are none. A modded Minecraft server can write dozens of them while it starts and run fine afterwards, and DayZ writes hundreds. WindowsGSM counts what the game says, it doesn't judge it. Look at a server once after it has started. From then on a number in the list means that something happened.
- Marking and copying work as before, with the mouse, CTRL+C, and a right click for **Copy** and **Select all**.
- With **Auto scroll** on, the console moves along with new lines. Scroll up and it stays where you are reading. Scroll back down to the end and it moves along again.

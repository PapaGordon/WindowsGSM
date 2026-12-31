# Automation

A server that needs you at the keyboard isn't much of a server. These switches let it look after itself. Each one belongs to the selected server and is saved the moment you flip it.

## The switches

| Switch | What it does |
| --- | --- |
| **Auto start** | Starts this server together with WindowsGSM. Since 1.27.0.0 a server you stopped stays off when you only close WindowsGSM and open it again. After a restart of Windows it starts too. [Opening WindowsGSM again](start-stop.md#opening-windowsgsm-again) |
| **Restart after a crash** | Starts the server again when its process ends unexpectedly. Gives up after 3 crashes in a row. |
| **Auto update** | Checks every 30 minutes whether the game has a new server version. If so, it stops the server, updates and starts it again. |
| **Update on start** | Updates before every start, including restarts. |
| **Backup on start** | Makes a backup before the server starts. |
| **Restart when it hangs** | Restarts the server when it has stopped answering for 5 minutes while its process keeps running. Since 1.25.6.0. |
| **Warn players** | Writes into the game's chat before a scheduled restart or an automatic update, 15, 5 and 1 minute ahead. Since 1.25.7.0. [Warn players before a restart](warn-players.md) |
| **Scheduled restart** | Restarts the server on a schedule and runs your scheduled tasks. |

All of them are off for a new server.

## Come back after a reboot

To have your servers return after Windows restarts, you need two things:

1. **Auto start** on each server that should come back.
2. **Start with Windows** under **Settings** on the left edge. It creates a Windows scheduled task named `WindowsGSM` that starts the program about ten seconds after you sign in.

WindowsGSM starts when a user signs in, not when Windows boots. On a machine nobody sits at, set Windows up to sign in automatically, or the servers wait for the next login.

**Start in tray** in the same place starts WindowsGSM hidden in the notification area.

## Come back after a crash

**Restart after a crash** covers the game server. When the process disappears, WindowsGSM logs `Server: Crashed`, runs **Backup on start** and **Update on start** if they're on, and starts the server again. The log then says `Server: Started | Restart after a crash` (`Server: Started | Auto Restart` up to 1.25.5.0). Since 1.25.8.0 a server that closed on its own and is started again gets `Server: Started | Closed on its own` instead.

It reacts to every exit it didn't cause itself. If your game has its own shutdown timer or you stop the server with an in-game command, **Restart after a crash** brings it back too. Use **Stop** in WindowsGSM when you want a server to stay off.

Since 1.27.0.0 this also covers a server that ended while WindowsGSM itself wasn't running. It is started when you open WindowsGSM again, unless you had closed WindowsGSM with **X**. After a restart of the PC only **Auto start** brings a server back.

Since 1.25.6.0, WindowsGSM stops trying when a server keeps crashing. It counts the crashes in a row. A crash belongs to the row when the server ran for less than 10 minutes since its last start. After the third one the server stays off with the status `Crashed`, and the log says:

```text
[NOTICE] The server crashed 3 times in a row and never ran longer than 10 minutes after a restart. WindowsGSM will not restart it again. Check the game's own log, then start it by hand.
```

The count starts over when you start, stop or restart the server, after a scheduled restart and after an automatic update. A server that runs for hours between its crashes is restarted every time.

From the second crash in a row, **Backup on start** is skipped and the log notes it. Only the newest backups are kept, 3 by default, so the backups of a broken server would push out the good ones. [Backups](backups.md)

**Reopen after a crash** under **Settings** covers WindowsGSM itself. If the program crashes, it starts again after ten seconds and finds the running servers. The crash details are saved in `logs/CRASH_<date>.log`.

Since 1.26.0.0 the same care goes for starting. With **Restart after a crash** on, a server that doesn't come back after a scheduled restart, an update or a crash gets 3 tries. A server that shuts itself down 5 times in a row, each time after less than 10 minutes of running, stays off. [When a server stops by itself](start-stop.md#when-a-server-stops-by-itself)

## When a server hangs

A server can stop working while its process keeps running. Nobody can join, but for Windows nothing has happened, so **Restart after a crash** doesn't react.

Since 1.25.6.0, WindowsGSM notices this through the question it already asks every few seconds for the player count. When a server has answered since its last start and then gives no answer for 5 minutes, the list shows `Not responding`, the players show as `- / 40` with a dash for the unknown number, and the log says:

```text
[NOTICE] The server has not answered queries for 5 minutes, but its process is still running. It may be hanging.
```

When the server answers again, the status goes back to `Started`.

Without the switch, WindowsGSM only tells you. With **Restart when it hangs** on, it restarts the server at that point. The restart works like the **Restart** button: the server gets its [stop time limit](start-stop.md#how-long-a-stop-may-take) to save and close, and if it is too stuck for that, its process is ended when the time is up. **Update on start** runs if it's on. No backup is made. If the server can't be started again, the list shows `Crashed`, and if it can, Discord gets a [restart message](discord-alerts.md#what-gets-posted) like after a crash, with the status `Restarted | Restart when it hangs`.

Such a restart counts like a crash and belongs to the same row. At the third in a row, WindowsGSM leaves the hanging server running and says so in the log.

What WindowsGSM can't judge:

- A server that hasn't answered yet since its start. That covers a server that is still loading and one whose query port is wrong or blocked. Neither is ever reported as hanging.
- Games that WindowsGSM can't ask for players, and plugins that ask through Epic Online Services. There the answer comes from a service of Epic Games and says nothing about the server itself. For these games the switch is grayed out and the line below it reads "WindowsGSM can't check this game".

## Stay up to date

- **Update on start** is the calm option. The server only updates when it starts anyway, so nobody is kicked in the middle of a session. Combine it with a scheduled restart at night and the server is never more than a day behind.
- **Auto update** is the fast option. An update is installed within half an hour, but the players online get disconnected without a warning. Since 1.25.7.0 you can turn on **Warn players**: the update then waits until the players have read a countdown in the chat. [Warn players before a restart](warn-players.md)

If an update fails, the server starts with the files it has and the log shows `Server: Failed to update` with the reason. [Failed SteamCMD updates](steam-updates.md)

For DayZ and Arma 3, Workshop mods are updated before every start on top of this. [Workshop mods](workshop.md)

Since 1.26.0.0 a failed update no longer costs you the server. When SteamCMD hangs, it is ended after 10 minutes of doing nothing, and the server starts with the files it had. The log says so, and Discord does when the update ran by itself. An **Auto update** that fails is tried again after 6 hours, at most 3 times for the same version of the game.

## Restart on a schedule

Many game servers run better with regular restarts. Turn on **Scheduled restart** and click **Change** next to it to set when. The schedule uses the cron format with five fields: minute, hour, day of month, month and weekday.

| Schedule | Meaning |
| --- | --- |
| `0 */8 * * *` | Every eight hours, at 00:00, 08:00 and 16:00. This is what a new server starts with since 1.25.6.0. |
| `0 6 * * *` | Every day at 06:00. This was the default up to 1.25.5.0. |
| `30 4 * * 1` | Every Monday at 04:30. |

WindowsGSM shows the schedule in words, for example "Every 8 hours", and the next restart below it, so you can check that it means what you intended. A schedule it has no simple words for shows as "Custom schedule". Times are the local time of the machine. A changed schedule applies right away, also while the server runs. More lines to copy, and how to change them: [Restart schedules to copy](restart-schedules.md)

The same switch also activates your own scheduled tasks, such as warning messages before the restart or scripts. [Scheduled tasks with Crontab](crontab.md)

## A setup that works for most servers

- **Auto start** and **Restart after a crash** on.
- **Update on start** on, **Auto update** off.
- **Scheduled restart** on, at an hour when few people play.
- **Backup on start** on, after you pointed the backup at your world folder. Otherwise every start copies the whole game. [Backups](backups.md)
- **Start with Windows** on in the app settings.

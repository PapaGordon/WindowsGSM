# Automation

A server that needs you at the keyboard isn't much of a server. These switches let it look after itself. Each one belongs to the selected server and is saved the moment you flip it.

## The switches

| Switch | What it does |
| --- | --- |
| **Auto start** | Starts this server whenever WindowsGSM starts. |
| **Restart after a crash** | Starts the server again when its process ends unexpectedly. |
| **Auto update** | Checks every 30 minutes whether the game has a new server version. If so, it stops the server, updates and starts it again. |
| **Update on start** | Updates before every start, including restarts. |
| **Backup on start** | Makes a backup before the server starts. |
| **Scheduled restart** | Restarts the server on a schedule and runs your scheduled tasks. |

All of them are off for a new server.

## Come back after a reboot

To have your servers return after Windows restarts, you need two things:

1. **Auto start** on each server that should come back.
2. **Start with Windows** under **Settings** on the left edge. It creates a Windows scheduled task named `WindowsGSM` that starts the program about ten seconds after you sign in.

WindowsGSM starts when a user signs in, not when Windows boots. On a machine nobody sits at, set Windows up to sign in automatically, or the servers wait for the next login.

**Start in tray** in the same place starts WindowsGSM hidden in the notification area.

## Come back after a crash

**Restart after a crash** covers the game server. When the process disappears, WindowsGSM logs `Server: Crashed`, runs **Backup on start** and **Update on start** if they're on, and starts the server again. The log then says `Server: Started | Auto Restart`.

It reacts to every exit it didn't cause itself. If your game has its own shutdown timer or you stop the server with an in-game command, **Restart after a crash** brings it back too. Use **Stop** in WindowsGSM when you want a server to stay off.

**Reopen after a crash** under **Settings** covers WindowsGSM itself. If the program crashes, it starts again after ten seconds and finds the running servers. The crash details are saved in `logs/CRASH_<date>.log`.

## Stay up to date

- **Update on start** is the calm option. The server only updates when it starts anyway, so nobody is kicked in the middle of a session. Combine it with a scheduled restart at night and the server is never more than a day behind.
- **Auto update** is the fast option. An update is installed within half an hour, but the players online get disconnected without a warning.

If an update fails, the server starts with the files it has and the log shows `Server: Fail to update` with the reason. [Failed SteamCMD updates](steam-updates.md)

For DayZ and Arma 3, Workshop mods are updated before every start on top of this. [Workshop mods](workshop.md)

## Restart on a schedule

Many game servers run better with a daily restart. Turn on **Scheduled restart** and click **Change** next to it to set when. The schedule uses the cron format with five fields: minute, hour, day of month, month and weekday.

| Schedule | Meaning |
| --- | --- |
| `0 6 * * *` | Every day at 06:00. This is the default. |
| `0 */8 * * *` | Every eight hours, at 00:00, 08:00 and 16:00. |
| `30 4 * * 1` | Every Monday at 04:30. |

WindowsGSM shows the schedule in words, for example "Every 8 hours", and the next restart below it, so you can check that it means what you intended. A schedule it has no simple words for shows as "Custom schedule". Times are the local time of the machine. A changed schedule applies right away, also while the server runs.

The same switch also activates your own scheduled tasks, such as warning messages before the restart or scripts. [Scheduled tasks with Crontab](crontab.md)

## A setup that works for most servers

- **Auto start** and **Restart after a crash** on.
- **Update on start** on, **Auto update** off.
- **Scheduled restart** on, at an hour when few people play.
- **Backup on start** on, after you pointed the backup at your world folder. Otherwise every start copies the whole game. [Backups](backups.md)
- **Start with Windows** on in the app settings.

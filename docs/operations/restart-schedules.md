# Restart schedules to copy

**Scheduled restart** restarts a server at times you choose. You enter the times as one short line, a so-called cron expression. This page explains that line and gives you examples you can copy.

## Where to enter it

1. Select the server.
2. Click **Change** next to **Scheduled restart**, paste one of the lines below and confirm.
3. Turn on **Scheduled restart**.

WindowsGSM then shows the schedule in words, for example "Every 8 hours", and the next restart behind it. Check that this is what you meant. A changed schedule applies right away, also while the server runs.

## How the line is built

The line has five parts, separated by spaces:

```text
minute  hour  day of month  month  weekday
```

A `*` means "every". So `0 4 * * *` reads: at minute 0 of hour 4, on every day, in every month, on every weekday. That is every day at 04:00.

Hours go from 0 to 23, so 16 is 4 PM. All times are the local time of the PC that runs WindowsGSM.

## Every few hours

```text
0 */8 * * *
```

This restarts the server every 8 hours, at 00:00, 08:00 and 16:00. Since 1.25.6.0 it is the schedule a new server starts with. Up to 1.25.5.0 that was `0 6 * * *`, once a day at 06:00.

To get another interval, change the number after the `/`:

| Line | Restarts at |
| --- | --- |
| `0 */12 * * *` | 00:00 and 12:00 |
| `0 */8 * * *` | 00:00, 08:00 and 16:00 |
| `0 */6 * * *` | 00:00, 06:00, 12:00 and 18:00 |
| `0 */4 * * *` | 00:00, 04:00, 08:00 and so on |
| `0 */3 * * *` | 00:00, 03:00, 06:00 and so on |
| `0 */2 * * *` | Every even hour |
| `0 * * * *` | Every full hour |

Use a number that divides 24 evenly: 1, 2, 3, 4, 6, 8 or 12. The count starts again at midnight every day. With `0 */5 * * *` the server restarts at 00:00, 05:00, 10:00, 15:00 and 20:00, and then already 4 hours later at 00:00.

The interval always starts at midnight. If you want 8 hours apart but at other times, list the hours yourself, as in the next section.

## At fixed times of the day

| Line | Restarts |
| --- | --- |
| `0 4 * * *` | Every day at 04:00 |
| `30 5 * * *` | Every day at 05:30 |
| `0 4,16 * * *` | Every day at 04:00 and 16:00 |
| `0 6,14,22 * * *` | Every day at 06:00, 14:00 and 22:00 |

Change the first number for the minute and the second for the hour. Several hours are separated by commas, without spaces.

## Only on certain days

The last part is the weekday: 0 is Sunday, 1 is Monday, and so on up to 6 for Saturday. You can also write `Mon`, `Tue` and so on.

| Line | Restarts |
| --- | --- |
| `0 5 * * 1` | Every Monday at 05:00 |
| `0 5 * * 1-5` | Monday to Friday at 05:00 |
| `0 5 * * 6,0` | Saturday and Sunday at 05:00 |
| `0 5 1 * *` | On the first day of every month at 05:00 |

## What doesn't work

- Sunday is `0`. A `7` isn't accepted.
- Short forms such as `@daily` aren't accepted, and neither is a sixth part for seconds.
- If WindowsGSM can't read the line, it shows "Not a valid schedule" and the server isn't restarted.
- A schedule WindowsGSM has no simple words for shows as "Custom schedule". It still works. The next restart behind it tells you when.

## Good to know

- Only a running server is restarted. A restart that falls into a time when the server is stopped or WindowsGSM is closed is skipped, not made up for later.
- The restart works like the **Restart** button: the server gets its [stop time limit](start-stop.md#how-long-a-stop-may-take) to save and close.
- Pick times when few people play, and tell your players. Since 1.25.7.0 the switch **Warn players** writes a countdown into the game's chat before each restart. [Warn players before a restart](warn-players.md)
- [Crontab Guru](https://crontab.guru/) explains any line in words, if you want to build your own.

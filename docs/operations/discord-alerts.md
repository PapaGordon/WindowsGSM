# Discord alerts

WindowsGSM can post to a Discord channel when something happens to a server on its own: it was started automatically, it crashed, it stopped answering, it updated or it restarted on schedule. You set this up per server.

It uses a Discord webhook, which is an address that lets a program post into one channel. You don't need a bot for this.

## Set it up

1. In Discord, open **Server Settings > Integrations > Webhooks** and create a webhook for the channel the alerts should go to. Copy its URL. You need the permission to manage webhooks on that Discord server.
2. In WindowsGSM, select the game server.
3. Under **Discord alerts**, click **Webhook**, paste the webhook URL and click **Save**.
4. Turn on **Discord alerts**.
5. Click **Send test**. A message with the status `Webhook Test Alert` should appear in your channel.

Treat the webhook URL like a password. Anyone who has it can post into your channel. It's stored in the server's `WindowsGSM.cfg`, so cut it out before you share that file.

## What gets posted

Each alert shows the server's name, the game, the status, and the address and port from the server list. Note that this is the address from the **IP address** column, which is usually the local one.

| Alert | When it's sent |
| --- | --- |
| **Auto start** | WindowsGSM started the server by itself because **Auto start** is on. |
| **Restart after a crash** | The server was started again after a crash. Since 1.25.6.0 also when WindowsGSM restarted a server that hung. The status is `Restarted \| Restart after a crash` or `Restarted \| Restart when it hangs`. Since 1.25.8.0 a server that closed on its own and was started again is reported as `Restarted \| Closed on its own`. Up to 1.25.5.0 it was `Restarted \| Auto Restart`. |
| **Crash** | The server's process ended unexpectedly. Also covers a server that hangs or didn't close in time, see the statuses below. |
| **Auto update** | **Auto update** installed a new version. |
| **Scheduled restart** | The server restarted on its schedule. |
| **Public IP** | Your public IP address changed. WindowsGSM checks every two minutes while the server runs and posts the new address. |
| **Join codes** | The server printed a line with a join code in its console. Needs **Console inside WindowsGSM**. Useful for games that create a new code at every start. |

Click **What to report** under **Discord alerts** to choose which of them you want. For a new server, all are on except **Public IP**.

**Crash** sends one of these statuses:

| Status | Meaning |
| --- | --- |
| `Crashed` | The process ended unexpectedly. |
| `Crashed repeatedly, not restarted` | The server crashed 3 times in a row and **Restart after a crash** gave up. The server stays off until you start it. Since 1.25.6.0. |
| `Not responding, process running` | The server has given no answer for 5 minutes, but its process is still there. With **Restart when it hangs** on, WindowsGSM restarts it right after this message, unless the server has reached the limit of 3 in a row. Once the server is running again, Discord gets `Restarted \| Restart when it hangs`. That message belongs to **Restart after a crash**, not to **Crash**. Since 1.25.6.0. |
| `Responding again` | A server that was not responding answers again. Since 1.25.6.0. |
| `Keeps closing, not restarted` | The server shut itself down 5 times in a row, each time after less than 10 minutes of running. It stays off until you start it. Belongs to **Crash**. Since 1.26.0.0. |
| `Failed to start, server is off` | The server didn't come back after a scheduled restart, an update or a crash. With **Restart after a crash** on it gets 3 tries first, without it the message comes after the first failed start. Belongs to **Crash**. Since 1.26.0.0. |
| `Update failed, old version kept` | An update that ran by itself, through **Update on start** or **Auto update**, failed or SteamCMD hung. The server runs with the files it had. An update you clicked yourself only reports this in the log. Belongs to **Auto update** or **Crash**. Since 1.26.0.0. |
| `Stop timed out, process ended` | The server didn't close within its [stop time limit](start-stop.md#how-long-a-stop-may-take) and WindowsGSM ended it. |

How WindowsGSM decides that a server crashes too often or hangs: [Automation](automation.md#come-back-after-a-crash)

Starting, stopping or restarting a server by hand doesn't send an alert. Repeated crash and restart alerts are held back for half a minute, so a server that keeps crashing doesn't flood the channel. `Crashed repeatedly, not restarted` is always sent.

## Mention someone

**Message** adds a text above each alert. Use it to ping a person or a role:

```text
<@123456789012345678> the server needs attention
```

The number is the Discord user ID. For a role, write `<@&ROLE_ID>`. To copy IDs, turn on **Developer Mode** in Discord's advanced settings, then right-click the user or role.

## Name and picture

Alerts are posted as "WindowsGSM Evolved" with the program's logo. To use the name and picture you gave the webhook in Discord, turn on **Keep webhook name** in the alert settings.

## If nothing arrives

- **Send test** is grayed out while **Discord alerts** is off.
- Check that you pasted the complete webhook URL.
- A webhook that was deleted in Discord stops working without a message in the WindowsGSM log. Create a new one and paste its URL.
- Discord's answer to the last alert is saved in `logs/debugWebhook.log`.

For your public IP address, WindowsGSM asks the service ipinfo.io. It only does so when a server has **Discord alerts** and **Public IP** switched on, when someone asks the Discord bot for server stats, or when you run **Steam server list check**.

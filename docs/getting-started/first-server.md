# Your first server

This walk-through installs a Garry's Mod server, because it downloads without a Steam account and starts without any setup. The steps are the same for every other game. Where a game needs something extra, its own guide says so. [Built-in servers](../servers/built-in-servers.md)

## 1. Install the server

1. In the menu bar, choose **Servers > Install server**.

   ![The Servers menu with Install server, Import server, Archive server and Delete server](../images/servers-menu.png)

2. Under **Game**, pick **Garry's Mod Dedicated Server**.
3. Under **Server name**, enter a name. This is the name in the WindowsGSM list, and many games start with it as their public server name.
4. Click **Install**.

WindowsGSM now downloads SteamCMD (only the first time) and then the game server. The **Install log** shows what's happening. A Garry's Mod server is a few gigabytes, so this can take a while.

When it's done, the panel closes, the server shows up in the list and the log at the bottom left says `Install: Success`.

If the download fails, the progress line shows `Install failed` with a reason. Check your internet connection and free disk space and click **Install** again.

### Games that need a Steam account

For games like DayZ, Arma 3 or Farming Simulator, the **Steam account** button becomes active. It opens a small text file where you enter a Steam login before you click **Install**. If Steam asks for a Steam Guard code during the download, type it into the field next to **Send code** and click that button. The details, and how to store the password encrypted, are in [Steam account and password](../operations/steam-credentials.md).

## 2. Start it

1. Click the server in the list.
2. Click **Start**.

The status changes to `Starting` and then to `Started`. The **PID** column shows a number, which is the server's process in Windows. The log says `Server: Started`.

WindowsGSM picked the settings for you:

- **IP address** is your PC's address in your home network.
- **Port** is the game's usual port, 27015 for Garry's Mod. If another server in your list already uses it, the new one gets the next free one.
- **Map** and **Players** start with the game's defaults.

To change them, click **Edit config** at the bottom left. Changes apply the next time the server starts. [All settings](../reference/windowsgsm-cfg.md)

## 3. Join it yourself

Start the game on a PC in the same network, open its console or its direct connect dialog and enter the address from the list, for example:

```text
connect 192.168.1.50:27015
```

If you play on the same PC that runs the server, the same address works.

Once you're in, the **Players** column in WindowsGSM shows `1/24` within a few seconds.

## 4. Let friends join

People in your home network can join with the address above. People on the internet need two more things:

1. **The Windows firewall has to let the server through.** With **Firewall rules** on, which is the default, WindowsGSM does that when the server starts.
2. **Your router has to forward the server's ports to your PC.** That's a setting in the router and the one step WindowsGSM can't do for you.

Then give your friends your public IP address and the port. [Firewall, ports and your router](../operations/network.md) walks you through both.

## 5. Stop it

Click **Stop**. WindowsGSM asks the server to shut down and waits for it. Use **Kill process** only when a server hangs, because it ends the process at once and the game gets no chance to save.

## What next

- Change the game's own settings. **Browse > Server files** opens the server's folder. Where each game keeps its config is described in its guide.
- Have the server come back by itself after a crash or a reboot. [Automation](../operations/automation.md)
- Make backups before you change things. [Backups](../operations/backups.md)
- Get to know the rest of the window. [The main window](main-window.md)

# Install WindowsGSM Evolved

WindowsGSM Evolved is a single program file. There's no installer and nothing to set up in Windows first.

## What you need

- 64-bit Windows 10 or 11, or Windows Server 2016 or newer.
- An account that is allowed to run programs as administrator. WindowsGSM needs that to manage the Windows firewall and the server processes, so Windows asks for permission each time you start it.

The .NET runtime is built into `WindowsGSM.exe`. You don't have to install it.

## Download and first start

1. Open the [latest release](https://github.com/PapaGordon/WindowsGSM-Evolved/releases/latest) and download `WindowsGSM-v<version>-win-x64.zip`.
2. Create a folder for it, for example `D:\WindowsGSM`. Pick a drive with plenty of free space, because every game server you install later lands inside this folder.
3. Extract the ZIP into that folder.
4. Start `WindowsGSM.exe` and confirm the Windows prompt.

The [releases page](https://github.com/PapaGordon/WindowsGSM-Evolved/releases) on GitHub is the only official download. We don't offer WindowsGSM Evolved anywhere else. If your copy came from another site, compare its SHA-256 with ours before you start it:

```powershell
Get-FileHash .\WindowsGSM.exe -Algorithm SHA256
```

Our values are in `WindowsGSM-v<version>-SHA256SUMS.txt`, attached to the release.

The ZIP also contains this documentation, the license files and a helper for saving a Steam password encrypted. You only need the helper for games that download with a Steam account.

## What appears in the folder

On the first start, WindowsGSM creates these folders next to `WindowsGSM.exe`:

| Folder | What's in it |
| --- | --- |
| `servers` | One numbered folder per game server, with the game files and its settings. |
| `backups` | Backups of your servers, unless you choose another place. |
| `bin` | Tools WindowsGSM downloads when it needs them, such as SteamCMD. |
| `configs` | Settings of WindowsGSM itself, for example for the Discord bot. |
| `logs` | What WindowsGSM did and when, one file per day. |
| `plugins` | Plugins for additional games. |

The folder is self-contained. To move WindowsGSM to another drive or machine, stop all servers, close WindowsGSM and move the whole folder. [Folders and files](../reference/folders.md) describes the layout in detail.

A few settings of the app itself, like the theme or **Start with Windows**, are stored in the Windows registry of your user account and not in the folder.

## Good to know

- Only one WindowsGSM can run from the same folder. If you start it twice, the second one tells you so and closes.
- You can keep a second, separate installation in another folder, for example for testing. Give its servers different ports. Both installations share the app settings, because those are stored per Windows user.
- Keep the ZIP's `LICENSE`, `CREDITS.md` and `licenses` folder with the program if you pass it on.

## Coming from WindowsGSM

If you already use the original WindowsGSM or another fork of it, you can keep your installation. WindowsGSM Evolved uses the same folders and the same settings files.

1. Make a copy of your WindowsGSM folder, or at least of `WindowsGSM.exe`, the `configs` folder and each `servers/<ID>/configs` folder.
2. End `WindowsGSM.exe` in Task Manager under **Details** with **End task**. Your game servers keep running.
3. Replace `WindowsGSM.exe` with ours and start it.

Your servers, plugins, Steam login and Discord settings are still there. Servers that ran with one of the plugins we've built in continue with the built-in version. [Servers you set up with a plugin](../servers/built-in-servers.md#servers-you-set-up-with-a-plugin)

To go back, close WindowsGSM Evolved the same way and put your old `WindowsGSM.exe` back.

## Updating later

**Help > Check for updates** tells you whether a newer version exists. WindowsGSM doesn't replace itself. How to swap the file without stopping your servers is described in [Start, stop and close](../operations/start-stop.md#update-windowsgsm-itself).

Next: [Your first server](first-server.md)

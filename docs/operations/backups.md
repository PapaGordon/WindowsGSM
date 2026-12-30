# Backups

A backup is a ZIP file of the folders you care about, usually the world or save folder. WindowsGSM makes one when you ask for it or before every start, and deletes the oldest ones so the drive doesn't fill up.

## Make a backup

1. Stop the server. Backups only run while it's stopped, so no file is caught half-written.
2. Click **Backup**.

The status shows `Backing up`, and the log ends with `Server: Backed up`. If something went wrong, it says `Server: Failed to back up` with the reason above it. The file lands in `backups/<server ID>` next to `WindowsGSM.exe` and is named `WGSM-Backup-Server-<ID>-<date and time>.zip`. **Browse > Server backups > Backup files** opens that folder.

With **Backup on start** on, the same happens before every start, including the automatic start after a crash. Since 1.25.6.0 there is one exception: from the second crash in a row the backup is skipped, so a broken server doesn't push out your good backups. [Automation](automation.md#come-back-after-a-crash) A manual **Restart** and a scheduled restart don't make a backup.

## Choose what gets backed up

Out of the box, a backup contains the server's whole `serverfiles` folder, which means the complete game. That works, but it's slow and large. Point the backup at your saves and it becomes quick and small.

Open **Browse > Server backups > Backup configs**. This opens `BackupConfig.cfg` from the server's `configs` folder:

```ini
// Location where backup archives will be stored
backuplocation="D:\WindowsGSM\Backups\1"
saveslocation="D:\WindowsGSM\Servers\1\serverfiles"
maximumbackups="3"
```

| Setting | What to enter |
| --- | --- |
| `backuplocation` | The folder for the ZIP files. Another drive is a good idea, so a broken disk doesn't take the server and its backups with it. WindowsGSM creates the folder if it's missing. |
| `saveslocation` | The folders to back up, separated by `;`. Use full paths. Windows variables such as `%APPDATA%` work, which helps with games that save into the user profile. |
| `maximumbackups` | How many backups to keep. Once a new backup is complete, the oldest ones beyond this number are deleted. |

The file is read again for every backup, so you don't have to restart anything after editing it.

Where a game keeps its world is described in its guide. Two examples:

```ini
// Minecraft: the world folder
saveslocation="D:\WindowsGSM\servers\2\serverfiles\world"

// Valheim with our default start parameters: worlds are in save-data
saveslocation="D:\WindowsGSM\servers\3\serverfiles\save-data"
```

A path under `saveslocation` that doesn't exist is named in the log. If none of them exist, the backup fails, so you never end up with an empty ZIP.

Project Zomboid keeps its worlds in `servers\<ID>\Zomboid`, next to `serverfiles`. They are part of the backup as long as `saveslocation` still names only the default `serverfiles` folder. If you change `saveslocation`, add that folder yourself.

Since 1.25.6.0 the default backup also takes along the saves of Project Zomboid with `-cachedir`, Farming Simulator 22 and 25, SCP: Secret Laboratory and The Forest, which these games keep outside the server folder. The log names each of these folders, and **Restore backup** puts them back. This applies as long as `saveslocation` still has its default.

Two servers of the same game can share such a folder, for example two Farming Simulator servers under one Windows user. A restore doesn't replace it while the other server is running. The log names that server and nothing is changed. Stop it and restore again. The other server then has the saves from the backup as well, and the log notes that too.

For every other game, and for all games up to 1.25.5.0, the default backup covers `serverfiles` only. If a game keeps worlds or settings somewhere else, add that folder to `saveslocation`.

Check the paths on your own machine before you rely on them, and open one backup ZIP to see that your world is really in it.

## Restore a backup

1. Stop the server.
2. Choose **Actions > Restore backup**.
3. Pick a backup from the list. The newest is on top.
4. Click **Restore**. WindowsGSM names the backup and asks once more before it replaces anything.

WindowsGSM replaces each backed-up folder or file with its copy from the ZIP. Everything that was in those folders before is gone, including progress made after the backup. If you're unsure, copy the current folder somewhere else first.

A restore either replaces everything or changes nothing. The current files are moved aside first and only deleted when the restore is complete. If the ZIP is damaged or a folder is still in use, they are moved back. For that, the drive needs room for the current files and the restored ones at the same time.

The ZIP remembers which folders it came from. A restore puts them back in the same places, even if you changed `saveslocation` since.

## Good to know

- A backup is written under a temporary name and only counts when it's complete. A failed backup leaves no half-written ZIP behind and costs you none of the older ones.
- `maximumbackups` counts per server. Three backups of a 20 GB folder are 60 GB.
- A backup on the same machine doesn't help when the machine is gone. Copy important worlds somewhere else from time to time.
- Deleting a server in WindowsGSM leaves its backups in place.
- Since 1.26.0.0 a backup setting that can't be read deletes nothing. Before that, older backups could be removed in such a case.
- Minecraft, NeoForge and ATM10: when an old Java process of the server is still running and has the world open, WindowsGSM doesn't start, back up or restore that server. The log names the process and its number. End it yourself, for example in Task Manager, and try again. Since 1.26.0.0.
- Some games bring their own protection on top of this. Minecraft and ATM10 updates in WindowsGSM keep the replaced server files, and Workshop updates keep the previous version of each mod. Those are described in the guides for these features and don't replace a world backup.

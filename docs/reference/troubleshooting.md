# Common problems

Start with the **WindowsGSM log** pane at the bottom left. Every line begins with the time and the server's number, and the line after a failure usually says why. The full log of each day is in `logs/L<date>.log`.

## The server doesn't start

| What the log says | What to do |
| --- | --- |
| `[ERROR] IP address is not valid.` or `Port number is not valid.` | Open **Edit config** and correct the address or port. The address has to be one this PC really has. |
| `[ERROR] Exit Code: ...` right after the start | The game server closed immediately. Turn on **Console inside WindowsGSM** or **Console window** and start again to see the game's own message. Common reasons are a port that's already in use, a broken config file or a missing requirement such as Java. |
| `Server: Fail to start \| Automatic firewall rule could not be removed` | **Firewall rules** is off, and the rule WindowsGSM had created earlier couldn't be removed. Check the `[ERROR] Firewall rules:` line above it. |
| `Server: Fail to start` with an `[ERROR]` that names a file or setting | The game is missing something it needs before the first start, for example an accepted EULA or a password. The guide for the game explains it. [Built-in servers](../servers/built-in-servers.md) |

## The server starts, but nobody can join

Work through [Firewall, ports and your router](../operations/network.md). In short: check the port forwarding in the router, the Windows firewall and whether your public address changed.

## The server keeps restarting or shows "Crashed"

WindowsGSM logs `Server: Crashed` and shows that status in the list whenever a running server's process ends without WindowsGSM stopping it. With **Restart after a crash** on, it's started again.

- If you shut the server down from inside the game, that counts too. Use **Stop** in WindowsGSM when it should stay off.
- If it happens by itself, look at the game's own logs in `serverfiles` for the reason. WindowsGSM only sees that the process is gone.

## Updates fail

`Server: Fail to update` is followed by the reason. For Steam games, see [Failed SteamCMD updates](../operations/steam-updates.md). If Steam keeps asking for a code, see [Steam Guard keeps asking](../operations/steam-credentials.md#steam-guard-keeps-asking).

`[NOTICE] Fail to get remote build.` means WindowsGSM couldn't find out the newest version this time. It tries again at the next check.

## Stopping takes long or the log says "did not close within"

`[NOTICE] The server did not close within <n> seconds, so WindowsGSM ended its process` means the server was still running when its time limit was up. Changes since the game's last save may be lost, so check the world. If it happens again, raise **Stop time limit** under **Edit config** for this server. [Stop time limit](../operations/start-stop.md#how-long-a-stop-may-take)

`[NOTICE] The server did not shut down normally. Its process was ended by force` shows up when a plugin ended the server itself instead of waiting. The time limit can't change that. Report it to the plugin's author.

## A server is missing from the list

A server only shows up when its folder contains `configs/WindowsGSM.cfg` and WindowsGSM knows its game.

- If it was installed with a plugin, the plugin may have failed to load. Click **Plugins** on the left edge and check the failed count. [Plugins](plugins.md)
- If `WindowsGSM.cfg` was damaged or deleted, the server is skipped. Its game files are still in `servers/<ID>/serverfiles`. Restore the file from a backup, or install a new server of the same game and copy your worlds and configs over.

## A folder under servers isn't in the list

`[NOTICE] This server folder holds files but has no WindowsGSM.cfg, so it is not in the list` appears when a numbered folder under `servers` has game files but no settings, usually a leftover from the case above. WindowsGSM never installs or imports into such a folder. It takes the next free number and leaves the old folder alone. Look into that folder before you delete it.

## "Another instance is already running"

WindowsGSM is already open, possibly hidden in the notification area next to the clock. Click its icon there.

## WindowsGSM itself crashed

WindowsGSM writes the details to `CRASH_<date>.log` in the `logs` folder. Your game servers keep running through such a crash, and WindowsGSM finds them again at its next start.

Turn on **Reopen after a crash** in the [app settings](settings.md) so WindowsGSM comes back by itself after ten seconds. The log then says `WindowsGSM crashed unexpectedly` and names the crash file.

## Report a bug

**Help > Report an issue** opens our issue tracker on GitHub. Please include:

- the WindowsGSM version from **Help > About**,
- the game and what you did,
- the lines from the log around the problem,
- the `CRASH_<date>.log` if WindowsGSM crashed.

Remove passwords, tokens, webhook URLs and your public IP address from anything you post. You can also ask on the [MeFriendos Discord](https://discord.gg/vNJPTWY3UW).

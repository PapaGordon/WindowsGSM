# Common problems

Start with the **WindowsGSM log** pane at the bottom left. Every line begins with the time and the server's number, and the line after a failure usually says why. The full log of each day is in `logs/L<date>.log`.

## The server doesn't start

| What the log says | What to do |
| --- | --- |
| `[ERROR] IP address is not valid.` or `Port number is not valid.` | Open **Edit config** and correct the address or port. The address has to be one this PC really has. |
| `[ERROR] Exit Code: ...` right after the start | The game server closed immediately. Turn on **Console inside WindowsGSM** or **Console window** and start again to see the game's own message. Common reasons are a port that's already in use, a broken config file or a missing requirement such as Java. |
| `Server: Failed to start \| Automatic firewall rule could not be removed` | **Firewall rules** is off, and the rule WindowsGSM had created earlier couldn't be removed. Check the `[ERROR] Firewall rules:` line above it. |
| `Server: Failed to start` with an `[ERROR]` that names a file or setting | The game is missing something it needs before the first start, for example an accepted EULA or a password. The guide for the game explains it. [Built-in servers](../servers/built-in-servers.md) |
| `Server: Crashed \| Exit code -1073741515` right after the start | Windows couldn't find a DLL the server needs. Steam installs such files along with a game, SteamCMD doesn't. Look for installers in the server's folders `_CommonRedist` and `Engine\Extras\Redist` and run them. ARK: Survival Evolved, for example, needs the DirectX runtime from June 2010. Since 1.25.6.0 the log shows the exit code and this hint. |
| 7 Days to Die closes after a few seconds, and its own log shows `[EOS] Failed creating DeviceId: OperationWillRetry` and `NoLoginTicket` | Epic's sign-in turns the new server away. We saw this on two PCs in late December 2026, with and without WindowsGSM, and found no official statement on it. What worked for us: set `crossplatform=NONE` and `serverplatforms=Steam,LAN` in `platform.cfg`, and `EACEnabled` and `ServerAllowCrossplay` to `false` in `serverconfig.xml`. The server then takes Steam players only and runs without Easy Anti-Cheat. |

## The server starts, but nobody can join

Work through [Firewall, ports and your router](../operations/network.md). In short: check the port forwarding in the router, the Windows firewall and whether your public address changed.

## The server keeps restarting or shows "Crashed"

WindowsGSM logs `Server: Crashed` and shows that status in the list whenever a running server's process ends without WindowsGSM stopping it. With **Restart after a crash** on, it's started again.

- If you shut the server down from inside the game, that counts too. Use **Stop** in WindowsGSM when it should stay off.
- A DayZ server that shut itself down, on its own schedule or after `#shutdown`, could be logged as `Server: Crashed | Exit code -1` up to 1.25.7.0, although nothing was wrong. Since 1.25.8.0 WindowsGSM tells such a shutdown from a crash. [DayZ](../servers/dayz.md#restarts-of-the-game-itself)
- If it happens by itself, look at the game's own logs in `serverfiles` for the reason. WindowsGSM only sees that the process is gone.

`[NOTICE] The server crashed 3 times in a row and never ran longer than 10 minutes after a restart` means **Restart after a crash** gave up, and the server stays off with the status `Crashed`. This exists since 1.25.6.0. Find the reason in the game's own logs, fix it and click **Start**. That also sets the count back. [Come back after a crash](../operations/automation.md#come-back-after-a-crash)

`[NOTICE] Backup on start skipped because the server crashed again right after a restart` is part of the same protection. A server that crashes in a row would otherwise fill your backups with copies of its broken state and push out the good ones.

## The server stays off after WindowsGSM was opened

Since 1.27.0.0 WindowsGSM doesn't start every server with **Auto start** when you open it again. The log says why. [Opening WindowsGSM again](../operations/start-stop.md#opening-windowsgsm-again)

| What the log says | What to do |
| --- | --- |
| `[NOTICE] Auto start leaves the server off, because ...` | The server was off before you closed WindowsGSM, and the rest of the line says how it got there. Click **Start** if it should run. |
| `[NOTICE] The restore of ... was interrupted` | WindowsGSM ended in the middle of a restore, so the files of the server can be a mix of old and new. Restore the backup again with **Actions > Restore backup**. If the files from before the restore still exist, the line names their folder. **Start** works too, but the server then runs with the files as they are. |
| `[NOTICE] ... still runs from the folder of this server, but it isn't the one WindowsGSM started` | A program with the name of the server's process runs from the server's folder, but it isn't the process WindowsGSM had noted. WindowsGSM leaves it alone and doesn't start the server. If it's a leftover, click **Start**. WindowsGSM first ends every program that runs from this server's folder. To keep that program, leave the server off. |
| `[NOTICE] Can't ... the server right now` | WindowsGSM is still doing something else with this server. The line says what and for how long. Wait for it to finish. |

## The server shows "Not responding"

The server's process is running, but it hasn't answered WindowsGSM's question for players for 5 minutes, after it had answered before. The log says `[NOTICE] The server has not answered queries for 5 minutes`. This exists since 1.25.6.0.

- Try to join, or look at the console. If the server is fine and only the answer is missing, nothing has to be done. The status goes back to `Started` with the next answer.
- If it really hangs, click **Restart**. If it doesn't close within its stop time limit, WindowsGSM ends the process. **Kill process** ends it at once, without saving.
- To have WindowsGSM restart such a server by itself, turn on **Restart when it hangs**. [When a server hangs](../operations/automation.md#when-a-server-hangs)

If the log says the server has `crashed or hung 3 times in a row`, WindowsGSM has stopped restarting it and leaves it running. Look for the reason in the game's own logs, then restart it by hand.

## Updates fail

`Server: Failed to update` is followed by the reason. For Steam games, see [Failed SteamCMD updates](../operations/steam-updates.md). If Steam keeps asking for a code, see [Steam Guard keeps asking](../operations/steam-credentials.md#steam-guard-keeps-asking).

`[NOTICE] Failed to get remote build.` means WindowsGSM couldn't find out the newest version this time. It tries again at the next check.

## Stopping takes long or the log says "did not close within"

`[NOTICE] The server did not close within <n> seconds, so WindowsGSM ended its process` means the server was still running when its time limit was up. Changes since the game's last save may be lost, so check the world. If it happens again, raise **Stop time limit** under **Edit config** for this server. [Stop time limit](../operations/start-stop.md#how-long-a-stop-may-take)

`[NOTICE] The server did not shut down normally. Its process was ended by force` shows up when a plugin ended the server itself instead of waiting. The time limit can't change that. Report it to the plugin's author.

## A server is missing from the list

A server only shows up when its folder contains `configs/WindowsGSM.cfg` and WindowsGSM knows its game.

- If it was installed with a plugin, the plugin may have failed to load. Click **Plugins** on the left edge and check the failed count. [Plugins](plugins.md)
- If `WindowsGSM.cfg` was damaged or deleted, the server is skipped. Its game files are still in `servers/<ID>/serverfiles`. Restore the file from a backup, or install a new server of the same game and copy your worlds and configs over.

## A folder under servers isn't in the list

A notice that the folder `holds files but no WindowsGSM.cfg, so it is not in the list` appears when a numbered folder under `servers` has game files but no settings, usually a leftover from the case above. WindowsGSM never installs or imports into such a folder. It takes the next free number and leaves the old folder alone. Look into that folder before you delete it.

## "Another instance is already running"

WindowsGSM is already open, possibly hidden in the notification area next to the clock. Click its icon there.

## "Start with Windows" doesn't start WindowsGSM

Up to 1.25.5.0 the switch runs the Windows command `schtasks` to create a scheduled task named `WindowsGSM`. Since a signature update on 28 December 2026, Microsoft Defender can block that command and report it as `Trojan:Win32/Commando.C!ml`. WindowsGSM keeps running then and writes `[ERROR] Could not create the scheduled task for Start with Windows` to its log. The task isn't created, although the switch still shows on.

Since 1.25.6.0 WindowsGSM sets the task up through the Task Scheduler of Windows itself, without that command. If that fails too, the same error line appears in the log. Windows also ended a task created by `schtasks` after three days, and WindowsGSM with it. To replace such a task, turn the switch off and on again.

- Open the Windows **Task Scheduler** and look for a task named `WindowsGSM`. If it's there, WindowsGSM starts about ten seconds after you sign in, whatever the switch shows.
- A task that already exists keeps working. WindowsGSM only creates or removes it when you flip the switch, not at every start.
- Turning the switch off removes the task. On 1.25.5.0 or older, leave the switch alone if your task works, because turning it on again may be blocked.

Versions before 1.25.4.16 closed at start with "Access is denied" in this case.

## The window can't be moved

In 1.25.6.0 the window stayed where it was when you pulled its title bar. A maximized window could not be pulled down from the top, and dragging it to an edge of the screen did nothing. 1.25.7.0 fixes this. [Update WindowsGSM itself](../operations/start-stop.md#update-windowsgsm-itself)

Until you update: a double click on the title bar or the maximize button switches between maximized and normal size, and the edges of the window still change its size.

## WindowsGSM itself crashed

WindowsGSM writes the details to `CRASH_<date>.log` in the `logs` folder. Your game servers keep running through such a crash, and WindowsGSM finds them again at its next start.

Turn on **Reopen after a crash** in the [app settings](settings.md) so WindowsGSM comes back by itself after ten seconds. The log then says `WindowsGSM crashed unexpectedly` and names the crash file.

Since 1.26.0.0 an error in one spot no longer closes the whole program. WindowsGSM writes it to its log and to `ERROR_<date>.log` in the `logs` folder and keeps going.

## Report a bug

**Help > Report an issue** opens our issue tracker on GitHub. Please include:

- the WindowsGSM version from **Help > About**,
- the game and what you did,
- the lines from the log around the problem,
- the `CRASH_<date>.log` if WindowsGSM crashed, and the `ERROR_<date>.log` of that day if there is one.

Remove passwords, tokens, webhook URLs and your public IP address from anything you post. You can also ask on the [MeFriendos Discord](https://discord.gg/vNJPTWY3UW).

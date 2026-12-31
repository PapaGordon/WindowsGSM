# App settings

These settings belong to WindowsGSM Evolved itself and apply to all servers. Open them with **Settings** at the bottom of the left edge. They're saved for your Windows user.

| Setting | What it does |
| --- | --- |
| **Hardware acceleration** | On means the graphics card draws the window, off means Windows draws it by software. Only touch it if the window flickers or looks wrong. |
| **Window animation** | Turns the window's fade effects on or off. |
| **Dark theme** | Switches between a light and a dark window. |
| **Start with Windows** | Starts WindowsGSM about ten seconds after you sign in to Windows. It creates a scheduled task named `WindowsGSM` for that. Antivirus software can block this, see [Common problems](troubleshooting.md#start-with-windows-doesnt-start-windowsgsm). |
| **Start in tray** | Starts WindowsGSM hidden in the notification area next to the clock. |
| **Look for updates** | Looks for a new version of WindowsGSM at the start and once a day and shows a bar above the server list when there is one. It never installs on its own. Since 1.26.0.0. [Update WindowsGSM itself](../operations/start-stop.md#update-windowsgsm-itself) |
| **Reopen after a crash** | Starts WindowsGSM again after ten seconds if the program itself crashes. Your game servers keep running in the meantime. |
| **Accent color** | The color of buttons and highlights. |
| **Days to keep history** | How long the history and the logs of the Discord bot are kept, from 1 to 730 days. It is 90 until you change it. Older files are deleted when WindowsGSM starts and once a day. Since 1.27.0.0. [Logs](folders.md#logs) |

For servers that should come back after a reboot, combine **Start with Windows** with **Auto start** on each server. [Automation](../operations/automation.md)

The settings of a single server are described in [All settings in WindowsGSM.cfg](windowsgsm-cfg.md).

## Statistics and crash reports

As of version 1.25.5.0, WindowsGSM Evolved sends no usage statistics and no crash reports. Crash logs stay in your `logs` folder.

Builds up to 1.25.4.16 still contained both functions from the original code. If you run one of those, the [release notes for 1.25.5.0](../../releases/v1.25.5.0.md) explain what was sent and how to switch it off.

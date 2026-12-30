# Built-in servers

WindowsGSM Evolved comes with more than 50 game servers. The ones below we maintain ourselves, and each has its own guide. Pick them under **Install** or **Import**. You don't need a plugin for them. We publish the same servers as standalone plugins for people who use another WindowsGSM build. [Overview with plugin links](../../README.md#supported-servers)

| Game | Guide | Good to know before the first start |
| --- | --- | --- |
| Arma 3 | [Arma 3](arma3.md) | Needs a Steam account. Max Players and Map are set in `server.cfg`. |
| ATM10 | [ATM10](atm10.md) | Needs the `ServerFiles-<version>.zip` from CurseForge and Java 21. |
| DayZ | [DayZ](dayz.md) | Needs a Steam account. |
| Enshrouded | [Enshrouded](enshrouded.md) | Creates separate passwords for four player roles. |
| Farming Simulator 22 and 25 | [Farming Simulator](farming-simulator.md) | The Steam account has to own the game. Settings are made in the GIANTS web panel. |
| Minecraft Java Edition | [Minecraft Vanilla](minecraft-java.md) | Needs the matching Java version. |
| Minecraft NeoForge | [NeoForge](minecraft-neoforge.md) | Starts without mods. Needs the matching Java version. |
| Project Zomboid | [Project Zomboid](project-zomboid.md) | Uses 16 GB RAM unless you set `-Xmx`. Asks for an admin password on the first start. |
| SCP: Secret Laboratory | [SCP: Secret Laboratory](scp-secret-laboratory.md) | You accept Northwood's EULA yourself in LocalAdmin. |
| Valheim | [Valheim](valheim.md) | Replace the `CHANGE_ME` password before the first start. |

The other games, such as Garry's Mod, Rust or Counter-Strike, are listed in the [README](../../README.md#supported-servers). The general pages of these docs apply to them. For Garry's Mod and other Source servers we improved the console. [Source console](../operations/source-console.md)

## Notes on single games

These apply since 1.25.6.0.

| Game | What to know |
| --- | --- |
| 7 Days to Die | **Stop** sends `shutdown` to the game's Telnet console on this PC, with the port and password from `serverconfig.xml`. Leave `TelnetEnabled` on there. Without it WindowsGSM can only wait for the stop time limit and end the process. |
| ARK: Survival Evolved | The server needs the DirectX runtime from June 2010. SteamCMD doesn't install it. [If a DLL is missing](../reference/troubleshooting.md#the-server-doesnt-start) |
| Barotrauma | The players column only fills when the server is public. With `IsPublic="False"` in `serversettings.xml` it stays empty. |
| Blackwake | The game can't shut down in order. **Stop** ends its process, and the log says so. |
| DayZ | **DZSALModServer.exe** is no longer offered. A file that is already in the server folder is still used. |
| Eco | Asks for a login with the maker of the game at its first start. |
| FiveM and PocketMine-MP | Installing and updating work again. Up to 1.25.5.0 both failed. A PocketMine-MP update can bring a newer PHP with its own `php.ini`. If yours differs, it stays next to the new one as `php.ini.before-wgsm`. |
| Minecraft: Bedrock Edition | Current servers, seen with 1.26.71, no longer answer the question for the player count. Their players column stays empty, and **Restart when it hangs** never acts on them. An update keeps your own packs, settings and worlds. |
| Mordhau | In our test the players column stayed empty, because the server opened no query port. We couldn't check this with a server that is listed publicly. |
| Onset | **Console inside WindowsGSM** isn't offered, because the server ends with an error in that mode. |
| Project Zomboid | A new server gets two ports, the game port and the one after it. |
| Risk of Rain 2 | No longer offered for new servers, because Steam sends an empty package for it. A server you already have keeps running and can still be imported. |
| Squad | The players column stays empty. Since version 7 of the game the server no longer answers the Steam query. |

## Servers you set up with a plugin

You don't need to change anything. Servers that were installed with one of our plugins, for example as `Enshrouded Dedicated Server [Enshrouded.cs]`, are picked up by the built-in version automatically. There's no need to import them again or edit their config. The plugin still shows up in plugin management, but **Install** and **Import** only list the game once.

DayZ works the same way: old `DayZ Dedicated Server [DayZ.cs]` entries run with the built-in **DayZ Dedicated Server**, which includes everything from our DayZ plugin. [DayZ setup](dayz.md)

## Steam account, mods and firewall

- **Steam account:** DayZ, Arma 3 and Farming Simulator download with a Steam account. [Steam account and password](../operations/steam-credentials.md)
- **Workshop mods:** DayZ and Arma 3 can keep a list of Workshop mods up to date. [Workshop mods](../operations/workshop.md)
- **Firewall rules:** For most games, WindowsGSM allows the server's program in the Windows firewall. For DayZ, Farming Simulator and SCP:SL it allows both programs involved. For Minecraft, NeoForge and ATM10 it creates a TCP rule for the game port and a UDP rule for the query port instead, so Java isn't allowed in general. Router port forwarding is always up to you.

## Where the built-in servers come from

The code lives in `WindowsGSM/GameServer/Bundled` (namespace `WindowsGSM.GameServer.Bundled`). When we change how one of these servers behaves, we update the standalone plugin too. NeoForge shares the Java helpers with ATM10 but has its own installer and updates.

The table shows the plugin version each server was first imported from. The original license notices are kept in [licenses](../../licenses/). Later changes are in the [changelog](../../CHANGELOG.md).

| Server | Standalone plugin | First imported from |
| --- | --- | --- |
| Arma 3 Dedicated Server | [WindowsGSM.ARMA3](https://github.com/PapaGordon/WindowsGSM.ARMA3) | `76f58baade48a349328459d5b65420a3294ec9df` |
| Minecraft: All the Mods 10 (ATM10) | [WindowsGSM.ATM10](https://github.com/PapaGordon/WindowsGSM.ATM10) | `e372350094ee2b09c56fa8ee2fe2f8213278be91` |
| Enshrouded Dedicated Server | [WindowsGSM.Enshrouded](https://github.com/PapaGordon/WindowsGSM.Enshrouded) | `57e7d5c5a783a4973f767a1c0d2f6c4adeea8c4f` |
| Farming Simulator 22 Dedicated Server | [WindowsGSM.FarmingSimulator22](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator22) | `ee7459d100f46d9491079a5f15cd720e344f6a5d` |
| Farming Simulator 25 Dedicated Server | [WindowsGSM.FarmingSimulator25](https://github.com/PapaGordon/WindowsGSM.FarmingSimulator25) | `3e988c7742180266b7691b699c7d1c294b6d6c67` |
| Project Zomboid Dedicated Server | [WindowsGSM.ProjectZomboid](https://github.com/PapaGordon/WindowsGSM.ProjectZomboid) | `7915c73255dbd8edcb84faa57ba5dc754d24b9fc` |
| SCP: Secret Laboratory Dedicated Server | [WindowsGSM.SCPSL](https://github.com/PapaGordon/WindowsGSM.SCPSL) | `8a207683cc3f363caab101c7db150e16112ac159` |
| Valheim Dedicated Server | [WindowsGSM.Valheim](https://github.com/PapaGordon/WindowsGSM.Valheim) | `3536aa02111167377f8864eb050cee400df0978f` |

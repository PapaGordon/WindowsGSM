# Warn players before a restart

Since 1.25.7.0 WindowsGSM can tell your players in the game's chat that a restart is coming. Each server has its own switch for it, **Warn players**. It is off by default.

## Turn it on

1. Select the server.
2. Turn on **Warn players**.

From then on WindowsGSM writes into the chat 15, 5 and 1 minute before a scheduled restart:

```text
Server restarts in 15 minutes
```

The warnings belong to **Scheduled restart** and **Auto update**. Every other restart happens right away, without a warning: the **Restart** button, a restart through the Discord bot, **Restart after a crash** and **Restart when it hangs**.

## Your own times and text

Both are under **Edit config**:

- **Warning times** takes up to 6 times from 1 to 120 minutes, separated by commas, like `30, 10, 1`.
- **Warning text** takes your own sentence. Write `{minutes}` where the number belongs, for example `Neustart in {minutes} Minuten`.

An empty field uses the default it shows. A quotation mark in your text is sent as `'` and a semicolon as a comma, because several games read those two as part of the command.

## Before an update

**Auto update** warns the same way. When an update arrives while players are online, they get the first warning. WindowsGSM waits that long, sends the later warnings in between and then restarts the server.

- An empty server is updated at once.
- The wait ends early when the last player leaves.
- A server that doesn't tell WindowsGSM how many players are on it gets the full wait.
- Turning **Auto update** off during the wait cancels the update, and the log says so.
- When a scheduled restart is due within twice the longest warning time, the update waits for it and is installed with that restart. With the usual times that is a restart in the next 30 minutes. The log notes "An update is waiting". Your players read one countdown and see one restart.
- Since 1.27.0.0 a waiting update is installed with whatever restart comes first, also one you click yourself or one after a crash.

## Which games it works for

The message goes out with the chat command of the game. WindowsGSM knows that command for the games below, and each of them was tried with a real server.

| Command | Games |
| --- | --- |
| `say` | Minecraft: Java Edition, PocketMine-MP, NeoForge, ATM10, Garry's Mod, Counter-Strike 1.6, Counter-Strike: Condition Zero, Counter-Strike: Source, Counter-Strike: Global Offensive, Day of Defeat, Day of Defeat: Source, Deathmatch Classic, Half-Life: Opposing Force, Half-Life 2: Deathmatch, Left 4 Dead 2, No More Room in Hell, Ricochet, Team Fortress Classic, Team Fortress 2, Zombie Panic! Source |
| `servermsg` | Project Zomboid |
| `/announce` | Vintage Story |

The line below the switch tells you where your server stands:

- **"Set a command in Edit config"**, switch gray: WindowsGSM has no chat command for this game yet. That goes for every game that isn't in the table, and for plugins. Enter the command yourself, see the next section.
- **"This game takes no commands"**, switch gray: the game accepts no commands from WindowsGSM at all, DayZ for example. Its players can't be warned this way.

## Enter the command for another game

1. Look up the command your game uses to write a message to all players.
2. Click **Edit config** and enter it under **Warning command**, with `{message}` where the text belongs. For a game that announces with `say`, the field reads `say {message}`.
3. Save. The switch can now be turned on.

Test it once with a short warning time while you are on the server yourself.

The author of a plugin can build the command in, with a field `WarnCommand`. Then nothing has to be entered.

## Check that a warning went out

Each warning is in the WindowsGSM log as "Players warned:" with the line that was sent. When a warning can't be sent, the log says that too. The restart happens all the same.

Over RCON, Project Zomboid confirms each message with "Message sent.", and the log shows that answer behind the line.

## Good to know

- A server that was already running when you opened WindowsGSM gets the message through its window. Minecraft, NeoForge, ATM10 and Project Zomboid get it over RCON instead, if RCON is set up in the files of the server. RCON works differently in every game, so WindowsGSM only uses it for these four.
- Warnings whose time has already passed are left out. A server that starts 8 minutes before its restart only gets the warnings for 5 and 1 minute.
- The switch is stored as `warnplayers` in the server's `WindowsGSM.cfg`, the three fields as `warnminutes`, `warntext` and `warncommand`. [All settings](../reference/windowsgsm-cfg.md)
- For anything beyond a countdown, such as saving the world before the restart, use [Scheduled tasks with Crontab](crontab.md).

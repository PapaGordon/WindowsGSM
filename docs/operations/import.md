# Import a server you already have

If you already run a game server, by hand or with another tool, you don't have to download it again. **Import** copies an existing server folder into WindowsGSM.

If you're coming from the original WindowsGSM or another fork, you don't need this page. Your servers are already in the right place. See [Coming from WindowsGSM](../getting-started/install.md#coming-from-windowsgsm).

## Before you start

- Stop the old server. A folder that is in use doesn't copy cleanly.
- Check the free space. WindowsGSM copies the folder, so for a moment you need the server's size twice.
- Note the old server's ports and start parameters. They aren't taken over.

## Import it

1. Choose **Servers > Import server**.
2. Under **Game**, pick the game.
3. Enter a **Server name**.
4. Under **Server folder**, click **Browse** and select the folder that contains the server program. For Garry's Mod, for example, that's the folder with `srcds.exe`.
5. Click **Import**.

WindowsGSM checks that the folder really holds a server of that game. If not, a line under the path tells you which file it was looking for, such as `The folder is missing srcds.exe`. Select the right folder and try again.

When the copy is done, the server appears in the list and the log says `Import: Success`.

## After the import

The copy lives in `servers/<ID>/serverfiles`. Your old folder is untouched. Delete it yourself once the imported server runs the way it should.

WindowsGSM gives the imported server the same starting values as a new one: the PC's local address, the game's default port (or the next free one), default map, player slots and start parameters. The game's own config files inside the folder stay as they were. Since 1.25.6.0, Minecraft, NeoForge, ATM10 and DayZ servers keep the port, slots, map and name they had, and the log says what was taken over. A port that another server here already uses is not taken over.

So before the first start:

1. Click **Edit config** and enter your old port, map, player slots and start parameters.
2. If the game saves its worlds outside the server folder, for example in your user profile, they weren't part of the copy and are still where they were. Most games find them again by themselves.
3. Start the server and watch the log.

## If the copy fails

A message shows what went wrong, usually a file that is still open or a full drive. You can also do it the other way around: install a fresh server of the same game in WindowsGSM, stop it, and copy your worlds and config files into its `serverfiles` folder.

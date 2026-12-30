<!-- Made by PapaGordon -->
# WindowsGSM.Template

A small working plugin for [WindowsGSM Evolved](https://github.com/PapaGordon/WindowsGSM-Evolved), as a start for your own.
It runs a Necesse dedicated server. Necesse is just the example. The server is small and you can download it without a Steam account.

## Make your own plugin

1. Click "Use this template" on GitHub. That gives you your own repository. Name it `WindowsGSM.YourGame`.
2. Rename the folder `Necesse.cs` and the file `Necesse.cs` in it to `YourGame.cs`.
3. Rename the class and its constructor in the file too. All of these names have to be the same or it won't load.
4. Go through the file from top to bottom. The comments say what goes where.

## Try it

1. Copy the `YourGame.cs` folder into the `plugins` folder next to `WindowsGSM.exe`.
2. Click Plugins on the left, then Reload plugins.
3. Your game is now under Servers > Install server.

If it doesn't load, look into `logs\plugins\YourGame.cs.log`. The compiler errors are in there, with line numbers.

## Pictures

Optional. Put them in the same folder: `YourGame.png` is the game icon, `author.png` is yours.

## Game isn't on Steam

Then drop `SteamCMDAgent` and write `Install`, `Update`, `IsInstallValid`, `IsImportValid`, `GetLocalBuild` and `GetRemoteBuild` yourself.
I did that in [WindowsGSM.Minecraft_NeoForge](https://github.com/PapaGordon/WindowsGSM.Minecraft_NeoForge).

## Original WindowsGSM

`StopSeconds`, `WarnCommand` and everything in `ServerStop` exist only in WindowsGSM Evolved.
In the original WindowsGSM this file doesn't compile, because of `ServerStop`.

## More

[Plugin reference](https://github.com/PapaGordon/WindowsGSM-Evolved/blob/main/docs/reference/plugins.md)

MIT license. Do what you want with it.

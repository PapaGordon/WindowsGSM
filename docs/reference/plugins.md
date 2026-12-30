# Plugins

A plugin teaches WindowsGSM a game that isn't built in. It's a single C# source file that WindowsGSM reads and compiles when it starts. The plugin format is the same as in the original WindowsGSM, so plugins written for it work here.

## Do you need one?

Look at the list under **Servers > Install server** first. Many games are built in. That includes all the servers we maintain ourselves, which other WindowsGSM builds only get through plugins. [Built-in servers](../servers/built-in-servers.md)

If your game isn't in the list, look for a plugin. The quickest way is to search for the name of your game followed by "WindowsGSM" or "WGSM", on GitHub or in a search engine. A search for [Palworld WindowsGSM](https://github.com/search?q=Palworld+WindowsGSM&type=repositories) on GitHub, for example, finds several plugins. The original project also keeps a short [list of plugins](https://github.com/WindowsGSM/WindowsGSM#plugins), but it covers only a few of them.

## Only install plugins you trust

A plugin is program code. WindowsGSM runs with administrator rights, and so does every plugin it loads. Get plugins from their author's own repository, and have a look at who wrote them before you install one.

## Install a plugin

A plugin comes as a folder whose name ends in `.cs` and that contains a file of the same name, for example `Valheim.cs/Valheim.cs`.

1. Download the plugin from its author.
2. Copy the whole `<Name>.cs` folder into the `plugins` folder next to `WindowsGSM.exe`.
3. Click **Plugins** on the left edge and then **Reload plugins**, or restart WindowsGSM.

The game now shows up in the **Install** and **Import** lists with the file name in brackets, such as `Valheim Dedicated Server [Valheim.cs]`.

**Import plugin** in the same panel takes a ZIP file instead. It finds the plugin's `.cs` folder anywhere inside the ZIP, whatever the ZIP is called. A ZIP without a plugin gives a message. Folders inside the plugin are kept. Up to 1.25.5.0 all files ended up in one folder, and two files with the same name overwrote each other.

## When a plugin doesn't load

The **Plugins** panel shows how many plugins are installed, loaded and failed. For a failed plugin, the log names a file such as `logs\plugins\<Name>.cs.log`. It contains the compiler's error message. Usually the plugin was written for a different WindowsGSM version. Report it to the plugin's author and include that file.

A server that was installed with a plugin only appears in the server list while its plugin loads. If a server is suddenly missing, check the plugin first. Its files are still in `servers/<ID>`.

## Plugins for servers that are built in here

If you used one of our plugins before, you don't have to change anything. WindowsGSM Evolved runs those servers with its built-in version. [Servers you set up with a plugin](../servers/built-in-servers.md#servers-you-set-up-with-a-plugin)

## Write your own

The folder `WindowsGSM-Plugin-Development` in the repository contains a skeleton and many example plugins to start from. The properties and methods a plugin needs are the ones you see in `Examples/Skeleton.cs`.

One field is new in WindowsGSM Evolved and optional: `public int StopSeconds` sets how many seconds your server gets to save and close before WindowsGSM ends its process. Without it the limit is 60 seconds. Let your `Stop` function only ask the server to close and leave the waiting to WindowsGSM. [Stop time limit](../operations/start-stop.md#how-long-a-stop-may-take)

Two methods are optional as well. Some servers finish their shutdown but leave their program open. With `bool HasShutDown(DateTime stopRequestedUtc)` your plugin can tell WindowsGSM that the server is done, for example because its log says so. WindowsGSM then closes what is left and doesn't wait for the time limit. And if the game keeps its saves outside the server folder, name those folders in `string[] GetSaveFolders()`, so the default backup takes them along.

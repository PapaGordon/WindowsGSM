# Failed SteamCMD updates

When SteamCMD can't finish an update, the WindowsGSM log shows `Server: Fail to update` and an `[ERROR]` line with the installed and the available build. With **Update on start**, the server still starts afterwards with the files it has.

## The server is stuck on an old build

SteamCMD shows `Error! App '4020' state is 0x6 after update job` (the number is the game's app ID), and its `content_log.txt` says `Failed downloading 2 manifests (No connection)`. Your internet connection is usually fine.

For an update, Steam compares the file list of the installed build with the new one. For some older builds it doesn't hand out that list anymore (`Access Denied` in `content_log.txt`), so every update fails the same way.

To repair it:

1. Back up the server, especially default game files you edited yourself. Validating replaces them with the originals.
2. Stop the server.
3. Select it and choose **Update Validate**.

WindowsGSM first tries a normal validation. If the installation is stuck, it sets Steam's record of the old build (`serverfiles/steamapps/appmanifest_<app ID>.acf`) aside and has SteamCMD check all files against the current build. Only missing or changed files are downloaded. Files that don't belong to the game, such as addons, stay.

If Steam really can't be reached, WindowsGSM puts the old record back and you can try again later.

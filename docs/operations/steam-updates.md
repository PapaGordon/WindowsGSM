# Failed SteamCMD updates

When SteamCMD can't finish an update, the WindowsGSM log shows `Server: Failed to update` and an `[ERROR]` line with the installed and the available build. With **Update on start**, the server still starts afterwards with the files it has.

## The server is stuck on an old build

SteamCMD shows `Error! App '4020' state is 0x6 after update job` (the number is the game's app ID), and its `content_log.txt` says `Failed downloading 2 manifests (No connection)`. Your internet connection is usually fine.

For an update, Steam compares the file list of the installed build with the new one. For some older builds it doesn't hand out that list anymore (`Access Denied` in `content_log.txt`), so every update fails the same way.

To repair it:

1. Back up the server, especially default game files you edited yourself. Validating replaces them with the originals.
2. Stop the server. If it doesn't react, use **Kill process**.
3. Select it and choose **Actions > Update > Check and repair files** (**Update Validate** up to 1.25.5.0).
4. Wait for the second run. The same error shows up once more first, then WindowsGSM logs `Steam no longer provides the installed build. Checking all files against the current build.` and continues by itself.
5. When SteamCMD says `Success! App '4020' fully installed.` and the log shows `Server: Files checked` with the new build number (`Server: Updated Validate` up to 1.25.5.0), start the server again.

SteamCMD may print a few lines with `depotreconstruct.cpp` during the second run. We saw them on our servers too, and the update still finished.

WindowsGSM first tries a normal validation. If the installation is stuck, it sets Steam's record of the old build (`serverfiles/steamapps/appmanifest_<app ID>.acf`) aside and has SteamCMD check all files against the current build. Only missing or changed files are downloaded. Files that don't belong to the game, such as addons, stay.

If Steam really can't be reached, WindowsGSM puts the old record back and you can try again later.

## When SteamCMD hangs

Since 1.26.0.0 WindowsGSM ends a SteamCMD that has done nothing for 10 minutes. The server then starts with the files it had, and the log tells you that the update failed. Discord does too when the update ran by itself, through **Update on start** or **Auto update**. The log has the reason SteamCMD gave, whichever way the update was started. With **Auto update** on, WindowsGSM tries again after 6 hours, at most 3 times for the same version of the game.

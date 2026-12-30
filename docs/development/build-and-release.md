# Building and releasing

We develop and release from `main` in `PapaGordon/WindowsGSM-Evolved`. We no longer merge Raziel7893's fork as a whole, but we can still pick single fixes from it. Earlier imports are listed in [changes inherited from Raziel7893](upstream-changes.md).

## What you need

- Visual Studio with the .NET desktop workload, so you have the x64 MSBuild. `dotnet build` alone doesn't work, because the project uses a COM reference for the Windows firewall.
- The .NET 10 SDK. The program and all tests are built with it since 1.25.6.0. Up to 1.25.5.0 the program used .NET 8.

## Build

Run these from the repository root in a Visual Studio Developer PowerShell. The first line builds everything, the second creates the single `WindowsGSM.exe` with the .NET runtime included.

```powershell
msbuild WindowsGSM.sln /restore /p:Configuration=Release
msbuild WindowsGSM/WindowsGSM.csproj /restore /t:Publish /p:Configuration=Release /p:RuntimeIdentifier=win-x64 /p:SelfContained=true /p:PublishSingleFile=true /p:PublishReadyToRun=false /p:PublishDir=../publish/MeFriendos/
```

GitHub Actions builds the solution and runs the tests on every push to `main` that touches the code, the docs, a Markdown file in the top folder or `tools/`. It also puts the release ZIP together as a check, and fails if a page in it links to a file that doesn't exist.

## Tests

The tests are small console programs under `tests/`. Most of them need the Release build from above. Build a test with `msbuild tests/<folder>/<project>.csproj /restore /p:Configuration=Release` and run the EXE from its `bin/Release/<framework>/` folder. They report each check as `PASS` and end with an error code when one fails. None of them start a real game server, sign in to Steam or change firewall rules.

| Folder | What it covers |
| --- | --- |
| `Workshop` | DayZ and Arma 3 Workshop updates: mod list, unchanged mods, backups, rollback, start with installed mods |
| `BuiltInServers` | Registration, configs and start parameters of the built-in servers. Pass the standalone `DayZ.cs` path to compile the plugin too. |
| `DayZConsole` | DayZ log output in the embedded console. Needs the standalone `DayZ.cs` path as argument. |
| `SteamCredentials` | Encrypted Steam passwords and the helper script |
| `SteamUpdate` | Detecting failed SteamCMD updates and repairing a stuck installation |
| `SourceConsole` | Embedded console for Source servers |
| `Minecraft` | Vanilla Minecraft versions, downloads and updates. Run with `dotnet run --project tests/Minecraft/MinecraftChecks.csproj` (.NET 10 SDK). |
| `NeoForge` | NeoForge versions, Java selection, import and updates |
| `ATM10` | ATM10 pack updates and the save before a stop. Runs on any OS with `dotnet run --project tests/ATM10/UpdateSafety.csproj`. |
| `ServerStop` | The shared stop: time limit, CTRL+C to real consoles and noticing a killed process. Run with `dotnet run --project tests/ServerStop/ServerStopChecks.csproj`. The console checks only run on Windows. Redirect the output to a file there. |
| `DisplayText` | The words the main window shows for uptime, game names and restart schedules. Run with `dotnet run --project tests/DisplayText/DisplayTextChecks.csproj`. |
| `Core` | What WindowsGSM does with its servers, without the window and with a small stand-in as the game: start, stop, restart, crash, kill, many commands at once, opening WindowsGSM again, history |
| `CrashGuard` | When a crashed server is restarted, backed up first or left off |
| `Backup` | Backup and restore with real files in a temporary folder, including what can go wrong halfway |
| `Helpers` | Settings file, plugin import, game updates, processor selection and player list |
| `ConsoleView` | Whether the console view stays at the bottom or where you scrolled to. Windows only. |
| `DiscordBot` | The Discord bot against a local stand-in for Discord |
| `PluginCompatibility` | Compiles our standalone plugins against the WindowsGSM plugin API |
| `PublishSmokeCheck` | Checks the published `WindowsGSM.exe` itself |

Some folders have their own README with details. Before a release, run at least the tests for every server you changed.

`tests/Behavior` plays the same steps with a released version and with the current code and compares what they do. It runs on GitHub with the workflow `behavior.yml`. More in `tests/Behavior/README.md`.

`tests/RealServers` is different. Its script installs, starts and stops real game servers through the WindowsGSM window and checks that they save. It is meant for a throwaway Windows machine and runs on GitHub with the workflows `real-servers.yml` and `all-games.yml`.

## Release

1. Raise the version in `WindowsGSM/Properties/AssemblyInfo.cs` (`AssemblyVersion` and `AssemblyFileVersion`) and in `WindowsGSM/WindowsGSM.csproj` (`Version`).
2. Add the changes to `CHANGELOG.md` and write the release text in `releases/v<version>.md`. Update the pages in `docs/` that describe what you changed.
3. Build and publish as shown above.
4. Create the ZIP, the checksum file and the release text with the script:

   ```powershell
   .\tools\Build-ReleaseZip.ps1 -Exe publish\MeFriendos\WindowsGSM.exe -Version <version> -Out release
   ```

   It stops if `CHANGELOG.md` has no section for that version. The folder `release` then holds `WindowsGSM.exe`, `WindowsGSM-v<version>-win-x64.zip`, `WindowsGSM-v<version>-SHA256SUMS.txt` and `WindowsGSM-v<version>-release-notes.md`. That last file is `releases/v<version>.md` with the line `<!-- checksums -->` replaced by a table of the SHA-256 values of the EXE and the ZIP. The script stops if the release text has no such line. The ZIP contains the EXE, `README.md`, `CHANGELOG.md`, `docs/`, `Encrypt-SteamPassword.cmd`, `tools/Set-SteamCredentials.ps1`, `LICENSE`, `CREDITS.md` and `licenses/`. Links in these pages to files that aren't in the ZIP are changed to point at the tag on GitHub.
5. Extract the ZIP into an empty folder and check the EXE, the docs and the Steam helper.
6. Commit, tag `v<version>` on `main`, push, and publish a release named `WindowsGSM Evolved v<version>` on [GitHub](https://github.com/PapaGordon/WindowsGSM-Evolved/releases) with the EXE, the ZIP and the checksum file. Use `WindowsGSM-v<version>-release-notes.md` as the text of the release.

The name shown in the app and its links (website, Discord, repository) are set in `WindowsGSM/AppInfo.cs`.

## Docs and wiki

The docs in `docs/` are the only source. They're part of the ZIP, and **Help > Documentation** in the app opens `docs/README.md` in the repository. The wiki is a copy for people who look there first. Build it after the docs changed and copy the result into the wiki repository:

```powershell
node tools/build-wiki.cjs publish/wiki
```

The script turns every page into a wiki page named after its title, rewrites the links between them, creates the sidebar from `docs/README.md` and stops with an error if a link points nowhere. Don't edit pages in the wiki itself, the next build overwrites them.

## Credits and licenses

Keep project and contributor credits in [CREDITS.md](../../CREDITS.md). Leave the original copyright and artwork notices in imported files and in [licenses](../../licenses/) untouched.

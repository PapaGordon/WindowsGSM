# Core

Runs `WindowsGSM/Core` without the window, on a thread of its own, with real processes.

- `CoreChecks.cs`: the checks.
- `Bench.cs`: that thread, two games that don't exist and their servers.
- `StandIn/`: the server. It crashes or ignores the stop when a file in its folder says so, and it notices when it runs twice.

Needs the Release build of WindowsGSM and Windows. The servers live in the folder of the EXE.

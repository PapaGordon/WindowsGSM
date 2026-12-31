# Behavior

Plays the same steps with two versions of WindowsGSM and compares what they do: log, status in the list, calls into the plugin, Discord alerts, saved files. I use it for changes that must not change anything.

- `Behavior.cs` is a plugin with a game that doesn't exist. It also clicks the buttons and writes everything down.
- `StandIn.cs` is the server. It crashes, hangs or refuses to stop when a file in its folder says so.
- `Record.ps1` sets up the servers, opens WindowsGSM, kills it once in between and opens it again. It also shows when the machine, the thread pool or the window stood still for 2 seconds.
- `Compare.ps1` compares with `recordings`. If something differs, it also shows when everything happened.

`AutoUpdate` takes about 40 minutes because WindowsGSM only looks for updates every 30.

If a change is meant to change something, put the new recording from the run into `recordings` in the same commit.

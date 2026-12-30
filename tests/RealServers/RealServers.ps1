# Starts real game servers through the WindowsGSM window and checks that they save when they are stopped.
# Meant for a throwaway Windows machine, see .github/workflows/real-servers.yml
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Game, # One of the blocks at the end, or the name of a game in the install list
    [string]$Work = 'C:\wgsm-test',
    [string]$Out = "$PWD\result"
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
$UIA = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
New-Item -ItemType Directory -Force $Work, $Out, "$Work\configs\Crontab", "$Work\plugins" | Out-Null
$script:Failed = 0
$script:Wgsm = $null
$Password = [guid]::NewGuid().ToString('N')

function Report([bool]$Ok, [string]$Text) {
    if (-not $Ok) { $script:Failed++ }
    $line = '{0:HH:mm:ss} {1} {2}' -f (Get-Date), $(if ($Ok) { 'PASS' } else { 'FAIL' }), $Text
    Write-Host $line
    Add-Content "$Out\result.txt" $line
}

# Swaps the EXE for a released one
function Use-Released([string]$Version = '1.25.9.0', [string]$Hash = 'e95992df37daa7ee6b861b0ee5ecaaa5ec930e4783ef69415b1c86f39954dc69') {
    Invoke-WebRequest "https://github.com/PapaGordon/WindowsGSM-Evolved/releases/download/v$Version/WindowsGSM.exe" -OutFile "$Work\older.exe" -UseBasicParsing
    if ((Get-FileHash "$Work\older.exe").Hash -ne $Hash) { throw 'That is not the released EXE.' }
    Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null
    Move-Item "$Work\older.exe" "$Work\WindowsGSM.exe" -Force
    Start-Wgsm
}

function Wait-Until([scriptblock]$Check, [int]$Seconds) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) {
        try { $value = & $Check; if ($value) { return $value } } catch { }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

# Global, so the closures of the Minecraft servers can use it
function global:Read-Shared([string]$File) {
    if (-not (Test-Path $File)) { return '' }
    $stream = [IO.File]::Open($File, 'Open', 'Read', 'ReadWrite, Delete')
    try { return (New-Object IO.StreamReader($stream)).ReadToEnd() } finally { $stream.Dispose() }
}

function Shot([string]$Name) {
    $area = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    $graphics = [System.Drawing.Graphics]::FromImage($image)
    try { $graphics.CopyFromScreen(0, 0, 0, 0, $image.Size); $image.Save("$Out\$Name.png") }
    catch { Write-Host "No screenshot: $_" }
    finally { $graphics.Dispose(); $image.Dispose() }
}

# ---- WindowsGSM window ----

function New-Server([int]$Id, [string]$GameName, [string]$Name, [int]$Port, [int]$QueryPort, [string]$Map, [string]$Param = '') {
    New-Item -ItemType Directory -Force "$Work\servers\$Id\configs", "$Work\servers\$Id\serverfiles" | Out-Null
    $settings = [ordered]@{
        servergame = $GameName; servername = $Name; serverip = '127.0.0.1'; serverport = $Port; serverqueryport = $QueryPort
        servermap = $Map; servermaxplayer = 10; servergslt = ''; serverparam = $Param
        autorestart = 0; autostart = 0; autoupdate = 0; updateonstart = 0; backuponstart = 0; autofirewall = 0
        discordalert = 0; discordmessage = ''; discordwebhook = ''; restartcrontab = 0; crontabformat = '0 6 * * *'
        embedconsole = 1; showconsole = 0; cpupriority = 2; cpuaffinity = ''; autoscroll = 1; consoledebug = 0; stoptimeout = ''; warnplayers = 0; warncommand = ''; warnminutes = ''; warntext = ''
    }
    [IO.File]::WriteAllLines("$Work\servers\$Id\configs\WindowsGSM.cfg", ($settings.GetEnumerator() | ForEach-Object { '{0}="{1}"' -f $_.Key, $_.Value }))
}

function Set-Setting([int]$Id, [string]$Key, [string]$Value) {
    $file = "$Work\servers\$Id\configs\WindowsGSM.cfg"
    [IO.File]::WriteAllLines($file, ((Get-Content $file) -replace "^$Key=.*", "$Key=""$Value"""))
}

function Get-Setting([int]$Id, [string]$Key) {
    return [string]((Get-Content "$Work\servers\$Id\configs\WindowsGSM.cfg") -match "^$Key=") -replace "^$Key=""(.*)""$", '$1'
}

function Start-Wgsm {
    $script:Wgsm = Start-Process "$Work\WindowsGSM.exe" '/ForceStart' -WorkingDirectory $Work -PassThru
    $script:Window = Wait-Until {
        $all = $UIA::RootElement.FindAll($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition $UIA::ProcessIdProperty, $script:Wgsm.Id))
        foreach ($w in $all) { if ($w.Current.Name -like 'WindowsGSM Evolved*') { return $w } }
    } 90
    if (-not $script:Window) { Shot 'no-window'; throw 'The WindowsGSM window did not open.' }
    # Without any server the buttons are hidden and a hint stands in their place
    if (-not (Wait-Until { (Find 'button_Start') -or (Find 'label_select') } 30)) { Shot 'no-main-view'; throw 'The main view did not load.' }
    Start-Sleep 3
}

# Like an EXE update: only WindowsGSM ends, the servers keep running
function Restart-WgsmOnly {
    Stop-Process -Id $script:Wgsm.Id -Force
    $script:Wgsm.WaitForExit(10000) | Out-Null
    Start-Wgsm
}

function Find([string]$Id) {
    return $script:Window.FindFirst($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition $UIA::AutomationIdProperty, $Id))
}

function Click([string]$Id) {
    $button = Wait-Until { $b = Find $Id; if ($b -and $b.Current.IsEnabled) { $b } } 20
    if (-not $button) { Shot "not-clickable-$Id"; throw "$Id can't be clicked." }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

Add-Type 'using System; using System.Runtime.InteropServices; public static class Windows { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l); }'

# Questions are part of the WindowsGSM window
function Answer([bool]$Yes) {
    $title = Wait-Until { (Find 'PART_AffirmativeButton') } 15
    if (-not $title) { Shot 'no-question'; throw 'WindowsGSM did not ask.' }
    Start-Sleep -Milliseconds 500
    $button = Find $(if ($Yes) { 'PART_AffirmativeButton' } else { 'PART_NegativeButton' })
    Write-Host "Clicked '$($button.Current.Name)'"
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Wait-Until { -not (Find 'PART_AffirmativeButton') } 10 | Out-Null
}

function Click-Menu([string]$Menu, [string]$Item, [string]$SubItem) {
    function By-Name($In, [string]$Name) {
        $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::MenuItem)
        foreach ($m in $In.FindAll($Scope::Descendants, $type)) { if ($m.Current.Name -eq $Name) { return $m } }
    }
    $entry = Wait-Until { By-Name $script:Window $Menu } 10
    if (-not $entry) { throw "The menu $Menu is missing." }
    foreach ($name in $Item, $SubItem) {
        if (-not $name) { continue }
        $parent = $entry
        $parent.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        $entry = Wait-Until { By-Name $parent $name } 10
        if (-not $entry) { Shot "menu-$Menu"; throw "$name is missing in $Menu." }
    }
    $entry.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-Server([string]$Name) {
    $row = Wait-Until {
        $grid = Find 'ServerGrid'
        $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::DataItem)
        foreach ($r in $grid.FindAll($Scope::Children, $type)) { if ($r.Current.Name -eq $Name) { return $r } }
    } 20
    if (-not $row) { throw "$Name is not in the list." }
    $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 600
}

# The words in the row of a server: "Started", "Crashed", "2 / 10" ...
function Row-Has([string]$Name, [string]$Text) {
    $grid = Find 'ServerGrid'
    $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::DataItem)
    foreach ($r in $grid.FindAll($Scope::Children, $type)) {
        if ($r.Current.Name -ne $Name) { continue }
        foreach ($t in $r.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) { if ($t.Current.Name -eq $Text) { return $true } }
    }
    return $false
}

# There's a new file every day, and a test can run past midnight
function Wgsm-Log { return -join @(Get-ChildItem "$Work\logs" -Filter 'L*.log' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^L\d{8}\.log$' } | Sort-Object Name | ForEach-Object { Read-Shared $_.FullName }) }

function Wait-Log([int]$Id, [string]$Text, [int]$From, [int]$Seconds) {
    return Wait-Until { (Wgsm-Log).Substring($From) -match "\[#$Id\] $Text" } $Seconds
}

function Server-Process([int]$Id) {
    return Get-CimInstance Win32_Process | Where-Object {
        ($_.ExecutablePath -like "$Work\servers\$Id\*" -and $_.Name -notlike 'UnityCrash*')
    } | Select-Object -First 1
}

# ---- Steps ----

function Start-Server([hashtable]$S) {
    $from = (Wgsm-Log).Length
    Select-Server $S.Name
    Click 'button_Start'
    if (-not (Wait-Log $S.Id 'Server: Started' $from 120)) { Shot "start-$($S.Id)"; Write-Host (Wgsm-Log).Substring($from); throw "$($S.Name) did not start." }
    Wait-Ready $S
}

# The log of the last run still says "ready", so it only counts once the new process has written to it
function Wait-Ready([hashtable]$S) {
    $ready = Wait-Until {
        $process = Server-Process $S.Id
        if (-not $process -or -not (& $S.Ready)) { return $false }
        return -not $S.Log -or (Get-Item $S.Log).LastWriteTime -gt $process.CreationDate
    } 600
    if (-not $ready) {
        Shot "ready-$($S.Id)"; & $S.Tail
        Write-Host "Row: $(Row-Has $S.Name 'Started')"; Write-Host ((Wgsm-Log) -split "`n" | Select-Object -Last 6 | Out-String); Find-Query $S.Id; Game-Logs $S.Id (Get-Date)
        Write-Host ((Wgsm-Log) -split "`n" | Select-Object -Last 12 | Out-String)
        throw "$($S.Name) did not get ready."
    }
    Start-Sleep 5
}

function Check-Stopped([hashtable]$S, [string]$What, $Process, [int]$From, [datetime]$Since, [switch]$Restarted) {
    $line = $(if ($Restarted) { 'Server: Restarted' } else { 'Server: Stopped' })
    $done = Wait-Log $S.Id $line $From 40
    if (-not $done) {
        # A stop that takes this long: show what is left of the server and what its console says
        Write-Host "Still stopping after 40 seconds:"
        Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\servers\$($S.Id)\*" } | ForEach-Object { Write-Host "  process $($_.ProcessId): $($_.Name), parent $($_.ParentProcessId)" }
        Console-Screens $S.Id
        $done = Wait-Log $S.Id $line $From 360
    }
    $seconds = [int]((Get-Date) - $Since).TotalSeconds
    $text = (Wgsm-Log).Substring($From)
    $forced = $text -match "\[#$($S.Id)\].*(did not close within|ended by force)"
    # Windows needs a moment to clear a process with a lot of memory after it has ended
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $alive = -not (Wait-Until { -not (Get-Process -Id $Process.ProcessId -ErrorAction SilentlyContinue) } 15)
    $gone = [math]::Round($watch.Elapsed.TotalSeconds, 1)
    $saved = & $S.Saved $Since
    # no proper shutdown, and the log says so: the game offers nothing else
    $onlyEnded = $text -match "\[#$($S.Id)\].*has no way to shut down in order"
    Report ($done -and -not $forced -and -not $alive -and $saved) "$($S.Name), ${What}: finished=$([bool]$done) forced=$forced stillRunning=$alive (gone after ${gone}s) saved=$([bool]$saved) after ${seconds}s$(if ($onlyEnded) { ', ended without a shutdown, the game offers none' })"
    if (-not ($done -and -not $forced -and $saved)) { Write-Host $text; & $S.Tail; Game-Logs $S.Id $Since; Shot "fail-$($S.Id)-$($What -replace '\W+', '-')" }
}

# What the server itself wrote around a stop that went wrong
function Game-Logs([int]$Id, [datetime]$Since) {
    Windows-Errors
    $files = Get-ChildItem "$Work\servers\$Id\serverfiles" -Recurse -File -Include *.log, *.txt -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -gt $Since.AddMinutes(-12) -and $_.FullName -notmatch 'steamapps|steamcmd|\\Engine\\' } | Sort-Object LastWriteTime -Descending | Select-Object -First 3
    foreach ($file in $files) {
        Write-Host "--- $($file.FullName.Substring("$Work\servers\$Id\".Length)) ($($file.LastWriteTime.ToString('HH:mm:ss')))"
        Get-Content $file.FullName -Tail 14 -ErrorAction SilentlyContinue | Where-Object { $_ -notmatch 'password|token|secret|key' } | ForEach-Object { Write-Host "  $($_.Substring(0, [math]::Min(190, $_.Length)))" }
        # The reason for an early end often stands further up
        $problems = @(Get-Content $file.FullName -ErrorAction SilentlyContinue | Where-Object { $_ -match '\b(ERR|ERROR|Error|Exception|Fatal|FATAL|Shutdown|shutting down|Quit|Steam\w*|LogOnline\w*|listening|QueryPort|PlayFab\w*)\b' -and $_ -notmatch 'password|token|secret|key' } | Select-Object -First 30)
        if ($problems) { Write-Host "  lines that name a problem or an exit:"; $problems | ForEach-Object { Write-Host "    $($_.Substring(0, [math]::Min(190, $_.Length)))" } }
        $saves = @(Get-Content $file.FullName -ErrorAction SilentlyContinue | Where-Object { $_ -match '\bsav(e|ed|ing)\b' -and $_ -notmatch 'password|token|secret|key' } | Select-Object -Last 4)
        if ($saves) { Write-Host "  last lines about saving:"; $saves | ForEach-Object { Write-Host "    $($_.Substring(0, [math]::Min(190, $_.Length)))" } }
    }
    # How the login of the server at Steam went
    Get-ChildItem "$Work\servers\$Id\serverfiles" -Recurse -File -Filter 'connection_log*.txt' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt $Since.AddMinutes(-12) } | Select-Object -First 2 | ForEach-Object {
        $lines = @(Get-Content $_.FullName -ErrorAction SilentlyContinue | Where-Object { $_ -match 'LogOnResponse\(\) : |ConnectionDisconnected|Log session ended' } | Select-Object -Last 3)
        if ($lines) { Write-Host "--- Steam login, $($_.Name):"; $lines | ForEach-Object { Write-Host "  $($_.Substring(0, [math]::Min(190, $_.Length)))" } }
    }
}

# What Windows noted about a server that ended with an error or could not load a file
$script:ErrorsShownUntil = Get-Date
function Windows-Errors {
    $from = $script:ErrorsShownUntil; $script:ErrorsShownUntil = Get-Date
    $events = @()
    $events += Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error', 'SideBySide'; StartTime = $from } -ErrorAction SilentlyContinue
    $events += Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Application Popup'; StartTime = $from } -ErrorAction SilentlyContinue
    foreach ($entry in ($events | Sort-Object TimeCreated | Select-Object -First 6)) {
        $text = (($entry.Message -split "`r?`n" | Where-Object { $_ -match 'application name|module name|Exception code|application path|module path|popup|not found|was not|manifest|Dependent' }) -join ' | ')
        if (-not $text) { $text = ($entry.Message -replace '\s+', ' ') }
        Write-Host "  Windows, $($entry.TimeCreated.ToString('HH:mm:ss')), $($entry.ProviderName): $($text.Substring(0, [math]::Min(600, $text.Length)))"
    }
    # a program the virus scanner ends leaves no error, only an entry of the scanner
    foreach ($entry in (Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-Windows Defender/Operational'; Id = 1116, 1117, 1121, 1123; StartTime = $from } -ErrorAction SilentlyContinue | Select-Object -First 4)) {
        $text = (($entry.Message -split "`r?`n" | Where-Object { $_ -match '^\s*(Name|Path|Action|Process Name|Detection Origin):' }) -join ' | ') -replace '\s+', ' '
        Write-Host "  Virus scanner, $($entry.TimeCreated.ToString('HH:mm:ss')), event $($entry.Id): $($text.Substring(0, [math]::Min(500, $text.Length)))"
    }
}

# True when a program of this server listens on a port
function Listens([int]$Id) {
    $ids = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\servers\$Id\*" }).ProcessId
    if (-not $ids) { return $false }
    return [bool](@(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess }).Count + @(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess }).Count)
}

function Stop-Server([hashtable]$S, [string]$What, [string]$Button = 'button_Stop') {
    Select-Server $S.Name
    $process = Server-Process $S.Id
    $from = (Wgsm-Log).Length
    $since = Get-Date
    Click $Button
    Check-Stopped $S $What $process $from $since -Restarted:($Button -eq 'button_Restart')
}

# Ends WindowsGSM and every server of this test. Only Minecraft servers use Java from outside the work folder.
function Stop-All {
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\*" -or ($Game -match 'Minecraft|Showcase|Tray|AutoUpdate' -and $_.Name -eq 'java.exe') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

# WindowsGSM writes a report when it ends with an error. Always a failure, also when the check itself went well.
$script:CrashText = ''
function Look-For-Crash([string]$When) {
    $text = (Get-ChildItem "$Work\logs\CRASH_*.log" -ErrorAction SilentlyContinue | ForEach-Object { Read-Shared $_.FullName }) -join "`n"
    if ($text.Length -le $script:CrashText.Length) { return }
    Shot "crash-$($When -replace '\W+', '-')"
    Report $false "${When}: WindowsGSM crashed"
    Write-Host $text.Substring($script:CrashText.Length)
    [IO.File]::WriteAllText("$Out\crash.txt", $text)
    $script:CrashText = $text
}

# The pictures and the window that is minimized or hidden use the same two servers, each group with its own steps
$TraySteps = 'Both servers run', 'Minimized and hidden in the tray', 'Errors while nobody looks'

function Step([string]$Name, [scriptblock]$Action) {
    if ($Game -in 'Tray', 'Showcase' -and ($Name -in $TraySteps[1..2]) -ne ($Game -eq 'Tray') -and $Name -ne $TraySteps[0]) { return }
    Write-Host "`n=== $Name"
    try { & $Action; Look-For-Crash $Name }
    catch {
        Report $false "${Name}: $_"
        Look-For-Crash $Name
        # Clean start for the next step
        Stop-All
        Start-Sleep 2
        Start-Wgsm
    }
}

# The players column, like "0 / 10". Empty as long as the server does not answer.
function Players {
    $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Text)
    foreach ($t in (Find 'ServerGrid').FindAll($Scope::Descendants, $type)) { if ($t.Current.Name -match '^\d+ / \d+$') { return $t.Current.Name } }
}

# WindowsGSM is opened again while the server runs: status, process ID and players have to come back without a restart
function Check-PickedUp([hashtable]$S, [string]$Before) {
    $process = Server-Process $S.Id
    Report ((Row-Has $S.Name 'Started') -and (Row-Has $S.Name "$($process.ProcessId)")) "$($S.Name): status and PID are back after opening WindowsGSM again"
    if ($Before) {
        $after = Wait-Until { Players } 30
        Report ($after -eq $Before) "$($S.Name): players before '$Before', after '$after'"
    }
}

# A scheduled restart a few minutes ahead: players get the warning, then the server restarts.
# Without own times it's the last of the usual three, 1 minute before.
function Test-Warning([hashtable]$S, [string]$What, [string]$InGameLog = '', [switch]$PickedUp, [string]$Minutes = '', [string]$Text = '', [string]$Expect = 'Server restarts in 1 minute', [int]$Ahead = 3) {
    function Set-Schedule([string]$On) {
        Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null
        Set-Setting $S.Id 'restartcrontab' $On; Set-Setting $S.Id 'warnplayers' $On
        Set-Setting $S.Id 'warnminutes' $(if ($On -eq '1') { $Minutes } else { '' }); Set-Setting $S.Id 'warntext' $(if ($On -eq '1') { $Text } else { '' })
        if ($On -eq '1') { Set-Setting $S.Id 'crontabformat' ((Get-Date).AddMinutes($Ahead).ToString('m HH', [cultureinfo]::InvariantCulture) + ' * * *') }
        Start-Wgsm
    }
    if ($PickedUp) { Start-Server $S }
    $from = (Wgsm-Log).Length
    Set-Schedule '1'
    if (-not $PickedUp) { Start-Server $S }
    $warned = Wait-Log $S.Id "Players warned: .*$Expect" $from ($Ahead * 60 + 60)
    # What the server itself wrote about it: its log, or its console inside WindowsGSM
    $said = if ($S.Said) { $S.Said } else { { Read-Shared $S.Log } }
    $inGame = -not $InGameLog -or (Wait-Until { (& $said) -match $InGameLog } 15)
    if ($S.Said -or $S.Log) { (& $said) -split "`n" | Where-Object { $_ -match 'restarts in|Neustart in|Message sent' -and $_ -notmatch 'password|token' } | Select-Object -Last 6 | ForEach-Object { Write-Host "  server: $($_.Trim())" } }
    $restarted = Wait-Log $S.Id 'Server: Restarted \| Scheduled restart' $from 400
    $text = (Wgsm-Log).Substring($from); Write-Host $text
    # Each warning once, and none the settings don't name. Of the usual three only those shorter than the time ahead fit.
    $lines = @([regex]::Matches($text, 'Players warned: [^\r\n|]*') | ForEach-Object { $_.Value.Trim() })
    $count = $lines.Count; $twice = $count - @($lines | Select-Object -Unique).Count
    $most = if ($Minutes) { 1 } else { @(15, 5, 1 | Where-Object { $_ -lt $Ahead }).Count }
    $once = $count -ge 1 -and $count -le $most -and $twice -eq 0
    Report ($warned -and $inGame -and $restarted -and $once) "$($S.Name), ${What}: warned=$([bool]$warned) inGame=$([bool]$inGame) restarted=$([bool]$restarted) warnings=$count (at most $most, twice: $twice)"
    if (-not ($warned -and $inGame)) { & $S.Tail }
    Wait-Ready $S
    Set-Schedule '0'
    Stop-Server $S "stop after a warning, $What"
}

# Steps that every game goes through
function Test-Common([hashtable]$S) {
    Step 'Stop with console' { Start-Server $S; Shot "running-$($S.Id)"; Stop-Server $S 'stop' }
    Step 'Restart' { Start-Server $S; Stop-Server $S 'restart' 'button_Restart'; Wait-Ready $S; Stop-Server $S 'stop after restart' }
    Step 'Picked up after a WindowsGSM restart' { Start-Server $S; $players = Wait-Until { Players } 30; Restart-WgsmOnly; Check-PickedUp $S $players; Shot "picked-up-$($S.Id)"; Stop-Server $S 'stop when picked up' }
}

# Asks every UDP port of the server the way Steam does. Shows which games could get a players column.
# What a stop can reach: the windows of the server, and whether its program has a console at all
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class ServerWindows {
    delegate bool Callback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Callback callback, IntPtr parameter);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder text, int count);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int count);
    static string Class(IntPtr window) { var text = new StringBuilder(128); GetClassName(window, text, text.Capacity); return text.ToString(); }
    static string Text(IntPtr window) { var text = new StringBuilder(300); GetWindowText(window, text, text.Capacity); return text.ToString(); }
    public static string[] List(int[] ids) {
        var lines = new List<string>();
        EnumWindows(delegate(IntPtr window, IntPtr parameter) {
            uint id; GetWindowThreadProcessId(window, out id);
            if (Array.IndexOf(ids, (int)id) < 0) return true;
            string name = Class(window);
            if (name == "IME" || name == "MSCTFIME UI") return true;
            string line = "  window of " + id + ": " + name + " \"" + Text(window) + "\" " + (IsWindowVisible(window) ? "visible" : "hidden") + (GetWindow(window, 4) != IntPtr.Zero ? ", owned" : "");
            if (name == "#32770") EnumChildWindows(window, delegate(IntPtr child, IntPtr unused) { string text = Text(child); if (text.Length > 0) line += " | " + text; return true; }, IntPtr.Zero);
            lines.Add(line);
            return true;
        }, IntPtr.Zero);
        return lines.ToArray();
    }
    // Message boxes of Windows itself, for example about a missing DLL, belong to no server process
    public static string[] Dialogs() {
        var lines = new List<string>();
        EnumWindows(delegate(IntPtr window, IntPtr parameter) {
            if (Class(window) != "#32770" || !IsWindowVisible(window)) return true;
            uint id; GetWindowThreadProcessId(window, out id);
            string line = "  dialog of process " + id + ": \"" + Text(window) + "\"";
            EnumChildWindows(window, delegate(IntPtr child, IntPtr unused) { string text = Text(child); if (text.Length > 0) line += " | " + text; return true; }, IntPtr.Zero);
            lines.Add(line.Length > 400 ? line.Substring(0, 400) : line);
            return true;
        }, IntPtr.Zero);
        return lines.ToArray();
    }
    // 2 = program with windows, 3 = console program
    public static int Kind(string file) {
        try {
            using (var stream = new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
            using (var reader = new System.IO.BinaryReader(stream)) {
                stream.Position = 0x3C; int header = reader.ReadInt32();
                stream.Position = header + 0x5C; return reader.ReadUInt16();
            }
        } catch (Exception) { return 0; }
    }
}
'@

# What the hidden consoles of a server show right now
function Console-Screens([int]$Id) {
    $programs = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\servers\$Id\*" })
    foreach ($program in $programs) {
        if ([ServerWindows]::Kind($program.ExecutablePath) -ne 3) { continue }
        Write-Host "  console of $($program.ProcessId) ($($program.Name)):"
        try { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\ConsoleScreen.ps1" -ProcessId $program.ProcessId -Lines 25 2>&1 | ForEach-Object { Write-Host "    $_" } }
        catch { Write-Host "    (not readable: $_)" }
    }
}

function Find-Query([int]$Id) {
    $programs = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\servers\$Id\*" })
    foreach ($program in $programs) {
        $kind = @{ 2 = 'program with windows'; 3 = 'console program' }[[ServerWindows]::Kind($program.ExecutablePath)]
        Write-Host "Process $($program.ProcessId): $($program.Name), $kind, parent $($program.ParentProcessId)"
    }
    [ServerWindows]::List([int[]]@($programs.ProcessId)) | ForEach-Object { Write-Host $_ }
    [ServerWindows]::Dialogs() | ForEach-Object { Write-Host $_ }
    Console-Screens $Id
    if ($Game -match 'BlackWake') {
        # What the game says about Steam and its network at each start:
        $root = "$Work\servers\$Id\serverfiles"
        Write-Host "  steam_appid.txt: $(if (Test-Path "$root\steam_appid.txt") { (Get-Content "$root\steam_appid.txt" -Raw).Trim() } else { 'missing' }); files next to the program: $((Get-ChildItem $root -File | ForEach-Object Name) -join ', ')"
        Get-Content "$Work\servers\$Id\serverfiles\BlackwakeServer_Data\output_log.txt" -ErrorAction SilentlyContinue |
            Where-Object { $_ -match 'steam|server|port|network|listen|master|photon|lobby|connect|initiali' -and $_ -notmatch 'password|token|secret|key|shader|Unloading|Platform assembly|Loading C:|Fallback handler|^\s*$|\(Filename:' } | Select-Object -First 45 |
            ForEach-Object { Write-Host "  log: $($_.Substring(0, [math]::Min(190, $_.Length)))" }
    }
    $ids = @($programs).ProcessId
    $ports = Get-NetUDPEndpoint -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess } | ForEach-Object LocalPort | Sort-Object -Unique
    Write-Host "UDP ports: $($ports -join ', ') | TCP ports: $((Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess } | ForEach-Object LocalPort | Sort-Object -Unique) -join ', ')"
    foreach ($port in (Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess } | ForEach-Object LocalPort | Sort-Object -Unique)) {
        foreach ($page in 'info', '') {
            try { $text = (Invoke-WebRequest "http://127.0.0.1:$port/$page" -UseBasicParsing -TimeoutSec 5).Content; Write-Host "http ${port}/${page}: $($text.Substring(0, [math]::Min(700, $text.Length)))"; break } catch { Write-Host "http ${port}/${page}: $($_.Exception.Message)" }
        }
    }
    $question = [byte[]](@(0xFF, 0xFF, 0xFF, 0xFF, 0x54) + [Text.Encoding]::ASCII.GetBytes('Source Engine Query') + 0)
    foreach ($port in $ports) {
        $client = New-Object Net.Sockets.UdpClient; $client.Client.ReceiveTimeout = 1500
        try {
            $client.Connect('127.0.0.1', $port); $from = New-Object Net.IPEndPoint ([Net.IPAddress]::Any), 0
            $client.Send($question, $question.Length) | Out-Null
            $answer = $client.Receive([ref]$from)
            if ($answer.Length -ge 9 -and $answer[4] -eq 0x41) { $again = [byte[]]($question + $answer[5..8]); $client.Send($again, $again.Length) | Out-Null; $answer = $client.Receive([ref]$from) }
            Write-Host "Port $port answers: $(-join ($answer | ForEach-Object { if ($_ -ge 32 -and $_ -lt 127) { [char]$_ } else { '.' } }))"
        } catch { } finally { $client.Dispose() }
    }
}

function Install-Steam([int]$Id, [int]$App) {
    if (-not (Test-Path "$Work\steam\steamcmd.exe")) {
        New-Item -ItemType Directory -Force "$Work\steam" | Out-Null
        Invoke-WebRequest 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile "$Work\steam\steamcmd.zip" -UseBasicParsing
        Expand-Archive "$Work\steam\steamcmd.zip" "$Work\steam" -Force
    }
    foreach ($try in 1..3) {
        & "$Work\steam\steamcmd.exe" +force_install_dir "$Work\servers\$Id\serverfiles" +login anonymous +app_update $App +quit | Select-Object -Last 3 | Write-Host
        if (Test-Path "$Work\servers\$Id\serverfiles\steamapps\appmanifest_$App.acf") { return }
    }
    throw "Steam app $App could not be installed."
}

# Installs a game like a user does. Returns the ID of the new server.
# A new server shows its console in its own window. Tests that read the console switch it into WindowsGSM, like an admin would.
function Embed-Console([int]$Id, [string]$Name) {
    Select-Server $Name
    $switch = Find 'switch_embedconsole'
    if (-not $switch -or -not $switch.Current.IsEnabled) { Write-Host 'This game has no embedded console.'; return }
    $toggle = $switch.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if ($toggle.Current.ToggleState -ne 'On') { $toggle.Toggle(); Start-Sleep 1 }
    Report ((Get-Setting $Id 'embedconsole') -eq '1') 'The console is switched into WindowsGSM'
}

# Picks a game in the list of the install or the import view
function Pick-Game([string]$List, [string]$GameName) {
    $combo = Find $List
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep 1
    $row = $combo.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern).FindItemByProperty($null, $UIA::NameProperty, $GameName)
    if (-not $row) { Shot 'game-list'; throw "$GameName is not in the list." }
    try { $row.GetCurrentPattern([System.Windows.Automation.VirtualizedItemPattern]::Pattern).Realize() } catch { }
    $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse(); Start-Sleep 1
}

# True when the list of the install or the import view offers this game
function Game-Offered([string]$List, [string]$GameName) {
    $combo = Find $List
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep 1
    $row = $combo.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern).FindItemByProperty($null, $UIA::NameProperty, $GameName)
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse(); Start-Sleep 1
    return [bool]$row
}

function Install-Game([string]$GameName, [string]$Name, [switch]$Agree, [switch]$Embed, [int]$Minutes = 45) {
    $from = (Wgsm-Log).Length
    Click-Menu 'Servers' 'Install server'; Start-Sleep 1
    Pick-Game 'comboBox_InstallGameServer' $GameName
    (Find 'textbox_InstallServerName').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Name)
    Click 'button_Install'
    if ($Agree) { Answer $true }
    $end = Wait-Until {
        if ((Wgsm-Log).Substring($from) -match '\[#(\d+)\] Install: Success') { return $Matches[1] }
        $text = (Find 'textblock_InstallProgress').Current.Name
        if ($text -like 'Install failed*') { return $text }
    } ($Minutes * 60)
    if ($end -notmatch '^\d+$') {
        Shot 'install-failed'
        Write-Host (Find 'textbox_InstallLog').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
        # What Steam did put on the disk
        $folder = Get-ChildItem "$Work\servers" -Directory -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
        if ($folder) {
            Write-Host "Files in servers\$($folder.Name)\serverfiles:"
            Get-ChildItem "$($folder.FullName)\serverfiles" -ErrorAction SilentlyContinue | Select-Object -First 40 | ForEach-Object { Write-Host "  $($_.Name)$(if ($_.PSIsContainer) { '\' })" }
            Get-ChildItem "$($folder.FullName)\serverfiles\steamapps" -Filter *.acf -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName | Where-Object { $_ -match 'appid|name|StateFlags|buildid|SizeOnDisk|installdir' } | ForEach-Object { Write-Host "  $($_.Trim())" } }
        }
        throw "${GameName}: $(if ($end) { $end } else { 'the installation did not finish.' })"
    }
    Start-Sleep 3 # The first config file is written after the installation
    Report $true "$GameName is installed"
    if ($Embed) { Embed-Console ([int]$end) $Name }
    return [int]$end
}

# "Update" on an up-to-date server must neither fail nor break it
function Update-Server([hashtable]$S, [string]$Button = 'Update') {
    $from = (Wgsm-Log).Length
    Select-Server $S.Name
    Click-Menu 'Actions' 'Update' $Button; Answer $true
    $done = Wait-Log $S.Id 'Server: (Updated|Files checked|Failed)' $from 1500
    $text = (Wgsm-Log).Substring($from); Write-Host $text
    Report ($done -and $text -match 'Server: (Updated|Files checked)') "$($S.Name): $Button"
}

function Console-Text { return (Find 'console').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }

function Send-Command([string]$Text) {
    (Find 'textbox_servercommand').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    Click 'button_servercommand'
}

# Installs an addon and checks that its files are there
function Install-Addon([string]$Entry, [string[]]$Files) {
    Click-Menu 'Tools' 'Install addons' $Entry; Answer $true
    $done = Wait-Until { $b = Find 'PART_AffirmativeButton'; if ($b) { $b } } 300
    Shot "addon-$($Entry -replace '\W+', '-')"
    $missing = @($Files | Where-Object { -not (Test-Path $_) })
    Report ($done -and $missing.Count -eq 0) "Addon $Entry$(if ($missing) { ", missing: $($missing -join ', ')" })"
    if ($done) { Answer $true }
}

function Newest([string]$Folder, [string]$Filter = '*') {
    return Get-ChildItem $Folder -Recurse -File -Filter $Filter -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
}

Copy-Item $Exe "$Work\WindowsGSM.exe" -Force
New-Item 'HKCU:\SOFTWARE\WindowsGSM' -Force | Out-Null
foreach ($value in @{ HardWareAcceleration = 'True'; UIAnimation = 'False'; DarkTheme = 'True'; StartOnBoot = 'False'; MinimizedOnStart = 'False'; RestartOnCrash = 'False'; ThemeColor = 'Cobalt'; Height = '1000'; Width = '1800'; DiscordBotAutoStart = 'False' }.GetEnumerator()) {
    Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' $value.Key $value.Value
}

switch ($Game) {
    { $_ -in 'Minecraft', 'Showcase', 'Tray' } {
        $env:JAVA_HOME = $env:JAVA_HOME_21_X64
        function New-Minecraft([int]$Id, [string]$GameName, [string]$Name, [int]$Port) {
            New-Server $Id $GameName $Name $Port $Port 'world'
            $files = "$Work\servers\$Id\serverfiles"
            Set-Content "$files\eula.txt" 'eula=true'
            Set-Content "$files\server.properties" @("server-port=$Port", 'level-type=minecraft\:flat', 'view-distance=4', 'simulation-distance=4', 'online-mode=false', 'enable-rcon=true', "rcon.port=$($Port + 100)", "rcon.password=$Password")
            $log = "$files\logs\latest.log"
            return @{
                Id = $Id; Name = $Name; Files = $files; Log = $log
                Ready = { (Read-Shared $log) -match 'Done \(' }.GetNewClosure()
                Tail = { Write-Host ((Read-Shared $log) -split "`n" | Select-Object -Last 15 | Out-String) }.GetNewClosure()
                # The level is written, then the server closes. After a restart the old log is packed, so the file time counts.
                Saved = { param($since) (Get-Item "$files\world\level.dat").LastWriteTime -ge $since }.GetNewClosure()
            }
        }
        function Set-Rcon([hashtable]$S, [bool]$On) {
            $file = "$($S.Files)\server.properties"
            (Get-Content $file) -replace '^enable-rcon=.*', "enable-rcon=$("$On".ToLower())" | Set-Content $file
        }

        $names = $(if ($Game -in 'Showcase', 'Tray') { 'Survival world', 'Modded world' } else { 'Vanilla test', 'NeoForge test' })
        $java = New-Minecraft 1 'Minecraft: Java Edition Server' $names[0] 25570
        $neo = New-Minecraft 2 'Minecraft: NeoForge' $names[1] 25571

        $version = '1.21.8'
        $list = Invoke-RestMethod 'https://piston-meta.mojang.com/mc/game/version_manifest_v2.json'
        $meta = Invoke-RestMethod ($list.versions | Where-Object id -eq $version).url
        Invoke-WebRequest $meta.downloads.server.url -OutFile "$($java.Files)\server.jar" -UseBasicParsing

        $maven = 'https://maven.neoforged.net/releases/net/neoforged/neoforge'
        $build = ([xml](Invoke-WebRequest "$maven/maven-metadata.xml" -UseBasicParsing).Content).metadata.versioning.versions.version | Where-Object { $_ -match '^21\.8\.\d+$' } | Sort-Object { [version]$_ } | Select-Object -Last 1
        Invoke-WebRequest "$maven/$build/neoforge-$build-installer.jar" -OutFile "$Work\neoforge.jar" -UseBasicParsing
        Push-Location $neo.Files
        cmd /c """$env:JAVA_HOME\bin\java.exe"" -jar $Work\neoforge.jar --installServer > $Work\neoforge-install.txt 2>&1"
        Pop-Location
        Set-Content "$($neo.Files)\user_jvm_args.txt" '-Xmx2G'

        # Both use the same java.exe outside the server folder, so the port tells them apart
        function Server-Process([int]$Id) {
            $port = @{ 1 = 25570; 2 = 25571; 3 = 25580 }[$Id]
            $owner = (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -First 1).OwningProcess
            if ($owner) { return Get-CimInstance Win32_Process -Filter "ProcessId=$owner" }
        }

        if ($Game -in 'Showcase', 'Tray') {
            # A function file that is no command. The server reports it as an error with a stack trace when it loads the world,
            # so the console has a real error to show.
            $pack = "$($java.Files)\world\datapacks\broken"
            New-Item -ItemType Directory -Force "$pack\data\demo\function" | Out-Null
            Set-Content "$pack\pack.mcmeta" '{"pack":{"pack_format":81,"description":"A function that is no command"}}'
            Set-Content "$pack\data\demo\function\hello.mcfunction" 'this is not a command'
            # The second server gets the same one, so it has an error of its own at every start
            Copy-Item "$($java.Files)\world" "$($neo.Files)\world" -Recurse -Force
        }

        Start-Wgsm
        Shot 'main-dark'

        if ($Game -in 'Showcase', 'Tray') {
            # Pictures of what is new in the window, with two example servers. Each check says what its picture shows.
            Add-Type 'using System; using System.Runtime.InteropServices; public static class Halt { [DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr p); [DllImport("ntdll.dll")] public static extern int NtResumeProcess(IntPtr p); }'
            function Hang-Server([int]$Id) { $p = Get-Process -Id (Server-Process $Id).ProcessId; [Halt]::NtSuspendProcess($p.Handle) | Out-Null; return $p }
            function Close-WgsmOnly { Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null }
            # After a step that failed nothing runs any more
            function Need([hashtable]$S) { if (-not (Server-Process $S.Id)) { Start-Server $S; Wait-Until { Row-Has $S.Name '0 / 10' } 90 | Out-Null } }
            $unknown = [string][char]0x2013 + ' / 10'

            # Starts a server and goes straight back to another one. What the server writes while it starts is then news in the list.
            function Start-Behind([hashtable]$S, [hashtable]$Shown) {
                $from = (Wgsm-Log).Length
                Select-Server $S.Name; Click 'button_Start'
                # The click is taken up a moment later, and it starts the server that is selected then
                Wait-Log $S.Id 'Action: Start' $from 20 | Out-Null
                Select-Server $Shown.Name
                if (-not (Wait-Log $S.Id 'Server: Started' $from 120)) { Shot "start-$($S.Id)"; Write-Host (Wgsm-Log).Substring($from); throw "$($S.Name) did not start." }
                Wait-Ready $S
            }

            Step 'Both servers run' {
                Start-Server $java; Start-Behind $neo $java
                Wait-Until { (Row-Has $java.Name '0 / 10') -and (Row-Has $neo.Name '0 / 10') } 90 | Out-Null
                Select-Server $java.Name; Start-Sleep 2
                $ok = (Row-Has $java.Name 'Started') -and (Row-Has $neo.Name 'Started') -and (Row-Has $java.Name '0 / 10') -and (Row-Has $neo.Name '0 / 10')
                Shot 'show-01-running'
                Report $ok 'Picture 1: both servers run and show their players'
            }
            # The number of errors next to the name of a server in the list, empty without errors
            function Row-Errors([string]$Name) {
                $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::DataItem)
                foreach ($r in (Find 'ServerGrid').FindAll($Scope::Children, $type)) {
                    if ($r.Current.Name -ne $Name) { continue }
                    $count = $r.FindFirst($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition $UIA::AutomationIdProperty, 'errorCount'))
                    if ($count) { return $count.Current.Name }
                }
                return ''
            }
            function Choose([string]$Id) { (Find $Id).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 900 }
            function Search-Console([string]$Text) { (Find 'textbox_ConsoleSearch').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text); Start-Sleep -Milliseconds 900 }
            function Shown { return @((Console-Text) -split "`r?`n" | Where-Object { $_.Trim() }) }

            Step 'The console in colors' {
                Need $java
                Select-Server $java.Name
                Send-Command 'say Restart tonight at 22:00'
                $said = Wait-Until { (Console-Text) -match '\[Server\] Restart tonight at 22:00' } 20
                Start-Sleep 2
                $all = @(Shown)
                Shot 'show-11-console'
                Report ([bool]$said -and @($all -match '/ERROR\]').Count -ge 1 -and @($all -match '/WARN\]').Count -ge 1) "Picture 11: the console with errors, warnings, network and player lines ($($all.Count) lines)"

                $errors = (Find 'textBlock_ConsoleErrors').Current.Name; $warnings = (Find 'textBlock_ConsoleWarnings').Current.Name
                Choose 'filter_ConsoleErrors'; $shown = @(Shown); Shot 'show-12-console-errors'
                $wrong = @($shown | Where-Object { $_ -notmatch '/ERROR\]|Exception|Error\b|^\s+at |^Caused by|^\s+\.\.\. \d+ more' })
                Report ($shown.Count -ge 1 -and $wrong.Count -eq 0 -and $errors -match '^\d+$') "Picture 12: Errors shows only the errors ($($shown.Count) lines, counted as '$errors'$(if ($wrong) { ', wrong: ' + $wrong[0] }))"
                $behind = Row-Errors $neo.Name
                Report ($behind -match '^\d+$' -and -not (Row-Errors $java.Name) -and $errors) "The list shows the new errors of the server in the back ('$behind'), and no number for the one that is looked at ('$(Row-Errors $java.Name)')"

                Choose 'filter_ConsoleWarnings'; $shown = @(Shown)
                $wrong = @($shown | Where-Object { $_ -notmatch '/WARN\]|^\s' })
                Report ($shown.Count -ge 1 -and $wrong.Count -eq 0 -and $warnings -match '^\d+$') "Warnings shows only the warnings ($($shown.Count) lines, counted as '$warnings'$(if ($wrong) { ', wrong: ' + $wrong[0] }))"
                Choose 'filter_ConsolePlayers'; $shown = @(Shown)
                Report (@($shown -match '\[Server\] Restart tonight at 22:00').Count -eq 1 -and @($shown -match '/(ERROR|WARN)\]').Count -eq 0) "Players shows what was said ($($shown.Count) lines)"
                Choose 'filter_ConsoleNetwork'; $shown = @(Shown)
                Report (@($shown -match 'RCON').Count -ge 1 -and @($shown -match '/(ERROR|WARN)\]').Count -eq 0) "Network shows RCON and the port ($($shown.Count) lines)"

                Choose 'filter_ConsoleAll'; Search-Console 'rcon'; $shown = @(Shown); Shot 'show-13-console-search'
                $wrong = @($shown | Where-Object { $_ -notmatch 'rcon' })
                Report ($shown.Count -ge 1 -and $shown.Count -lt $all.Count -and $wrong.Count -eq 0) "Picture 13: the search shows only the lines with the text ($($shown.Count) of $($all.Count) lines)"
                # The cross next to the search: a small drawn cross, not a text, and a click on it empties the search
                $clear = Find 'button_ConsoleSearchClear'
                $width = $(if ($clear) { [int]$clear.Current.BoundingRectangle.Width } else { -1 })
                $named = @(if ($clear) { $clear.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -match '^System\.' } })
                Report ($width -ge 12 -and $width -le 40 -and $named.Count -eq 0) "While something is searched there is a small cross next to it (width $width$(if ($named) { ', shown as text: ' + $named[0] }))"
                if ($clear) { $clear.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 900 } else { Search-Console '' }
                $text = (Find 'textbox_ConsoleSearch').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
                Report ($text -eq '' -and -not (Find 'button_ConsoleSearchClear') -and @(Shown).Count -ge $all.Count) "A click on the cross empties the search, the cross goes away and all lines are back (search '$text')"

                # Looking at the other server takes its number out of the list. Above the console its errors are still counted.
                Select-Server $neo.Name
                $gone = Wait-Until { -not (Row-Errors $neo.Name) } 5
                $total = (Find 'textBlock_ConsoleErrors').Current.Name
                Report ([bool]$gone -and $total -match '^\d+$' -and $behind -match '^\d+$' -and [int]$total -ge [int]$behind) "A look at that server takes its number away (left: '$(Row-Errors $neo.Name)'), above the console its errors are still counted ('$total')"
                Select-Server $java.Name
            }
            # The same console with a real mouse and a real keyboard. The lines come in over RCON, so nothing else is touched meanwhile.
            Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Hand {
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, int data, UIntPtr extra);
    public static void To(double x, double y) { SetCursorPos((int)x, (int)y); mouse_event(1, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(200); }
    public static void Left(bool down) { mouse_event(down ? 2u : 4u, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(120); }
    public static void Click() { Left(true); Left(false); System.Threading.Thread.Sleep(300); }
    public static void RightClick() { mouse_event(8, 0, 0, 0, UIntPtr.Zero); mouse_event(16, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(700); }
    public static void Wheel(int turns) { for (int i = 0; i < Math.Abs(turns); i++) { mouse_event(0x800, 0, 0, turns > 0 ? 120 : -120, UIntPtr.Zero); System.Threading.Thread.Sleep(60); } System.Threading.Thread.Sleep(400); }
}
'@
            Add-Type 'using System; using System.Runtime.InteropServices; public static class HandWindow { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int how); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window); }'
            # Minimize and Hide both send the window to the notification area. A click on the icon there brings it back.
            function On-Screen { return [HandWindow]::IsWindowVisible($script:Handle) -and -not [HandWindow]::IsIconic($script:Handle) }
            Add-Type @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class TrayIcon {
    [StructLayout(LayoutKind.Sequential)] struct Id { public int Size; public IntPtr Window; public uint Number; public Guid Item; }
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    delegate bool Each(IntPtr window, IntPtr more);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr more);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Id id, out Box box);
    [DllImport("user32.dll")] static extern IntPtr FindWindow(string type, string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
    // what Windows said, for the report
    public static string Said = "";
    // Where the icons behind the arrow are, null while they are closed
    public static int[] Behind() {
        var window = FindWindow("NotifyIconOverflowWindow", null); Box box;
        return window != IntPtr.Zero && IsWindowVisible(window) && GetWindowRect(window, out box) ? new[] { box.Left, box.Top, box.Right, box.Bottom } : null;
    }
    // Middle of the icon, or of the arrow while the icon is behind it (Windows answers 1 then, not 0). Null without an icon.
    public static int[] Find(int process) {
        Said = "";
        int[] found = null;
        EnumWindows((window, more) => {
            uint owner; GetWindowThreadProcessId(window, out owner);
            for (uint n = 0; owner == process && found == null && n < 10; n++) {
                var id = new Id { Size = Marshal.SizeOf(typeof(Id)), Window = window, Number = n }; Box box;
                int answer = Shell_NotifyIconGetRect(ref id, out box);
                if (answer >= 0) { Said += string.Format(" {0}:{1},{2},{3},{4}", answer, box.Left, box.Top, box.Right, box.Bottom); }
                if (answer >= 0 && box.Right > box.Left) { found = new[] { (box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2 }; }
            }
            return found == null;
        }, IntPtr.Zero);
        return found;
    }
}
'@
            function Click-Tray {
                # Windows keeps new icons behind the arrow. Then the first click only opens that.
                $said = @()
                foreach ($try in 1..3) {
                    $at = Wait-Until { ,[TrayIcon]::Find($script:Wgsm.Id) } 3
                    $said += "$([TrayIcon]::Said) / $([TrayIcon]::Behind() -join ',')"
                    if (-not $at) { break }
                    [Hand]::To($at[0], $at[1]); [Hand]::Click()
                    if (Wait-Until { On-Screen } 2) { return }
                    Shot "tray-click-$try"
                }
                throw "A click on the icon next to the clock did not bring the window back. Windows said: $($said -join ' | ')"
            }
            function Send-Rcon([int]$Port, [string[]]$Commands) {
                $client = New-Object Net.Sockets.TcpClient '127.0.0.1', $Port
                try {
                    $stream = $client.GetStream(); $stream.ReadTimeout = 15000
                    $kind = 3
                    foreach ($text in @($Password) + $Commands) {
                        $body = [Text.Encoding]::UTF8.GetBytes($text)
                        $packet = [BitConverter]::GetBytes([int]($body.Length + 10)) + [BitConverter]::GetBytes(7) + [BitConverter]::GetBytes([int]$kind) + $body + [byte[]](0, 0)
                        $stream.Write([byte[]]$packet, 0, $packet.Length)
                        $answer = New-Object byte[] 8192; $stream.Read($answer, 0, $answer.Length) | Out-Null
                        $kind = 2
                    }
                } finally { $client.Close() }
            }
            function Say-Lines { Send-Rcon 25670 (1..6 | ForEach-Object { "say Line $_ while reading" }); Start-Sleep -Milliseconds 900 }
            # Where the console stands, from its scroll bar
            function Bar {
                $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::ScrollBar)
                return (Find 'console').FindAll($Scope::Descendants, $type) | Where-Object { $_.Current.BoundingRectangle.Height -gt $_.Current.BoundingRectangle.Width } | Select-Object -First 1
            }
            function Place { $v = (Bar).GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current; return [pscustomobject]@{ At = $v.Value; End = $v.Maximum; Bottom = ($v.Maximum - $v.Value) -lt 3 } }
            # The scroll bar length is an estimate until every line was in view, so the lines themselves say whether new ones came
            function Stays([string]$What) { $before = Place; $had = @(Shown).Count; Say-Lines; $after = Place; $new = @(Shown).Count - $had; Report (-not $before.Bottom -and [math]::Abs($after.At - $before.At) -lt 1 -and $new -ge 6) "$What stops the console where it is, also when new lines come in (at $([int]$before.At) of $([int]$before.End), then $([int]$after.At) of $([int]$after.End) with $new new lines)" }
            function Moves([string]$What) { $before = Place; $had = @(Shown).Count; Say-Lines; $after = Place; $new = @(Shown).Count - $had; Report ($before.Bottom -and $after.Bottom -and $new -ge 6) "$What brings it back to the end, and it moves along again (at $([int]$after.At) of $([int]$after.End) with $new new lines)" }
            function Menu-Item([string]$Name) {
                $both = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.Condition[]]@(
                    (New-Object System.Windows.Automation.PropertyCondition $UIA::NameProperty, $Name),
                    (New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::MenuItem)),
                    (New-Object System.Windows.Automation.PropertyCondition $UIA::ProcessIdProperty, $script:Wgsm.Id)))
                return Wait-Until { $UIA::RootElement.FindFirst($Scope::Descendants, $both) } 5
            }

            Step 'The console by mouse and keyboard' {
                Need $java
                Select-Server $java.Name; Choose 'filter_ConsoleAll'
                $r = (Find 'console').Current.BoundingRectangle; $x = $r.X + $r.Width / 2; $y = $r.Y + $r.Height / 2
                [Hand]::To($x, $y); [Hand]::Click(); Say-Lines
                [Hand]::Wheel(4); Stays 'The mouse wheel'
                [Hand]::Wheel(-40); Moves 'Turning the wheel back down'
                [System.Windows.Forms.SendKeys]::SendWait('{PGUP}'); [System.Windows.Forms.SendKeys]::SendWait('{PGUP}'); Start-Sleep -Milliseconds 500; Stays 'Page up'
                [System.Windows.Forms.SendKeys]::SendWait('^{END}'); Start-Sleep -Milliseconds 500; Moves 'CTRL+End'
                $b = (Bar).Current.BoundingRectangle; $end = $b.Y + $b.Height - 30
                [Hand]::To($b.X + $b.Width / 2, $end); [Hand]::Left($true)
                foreach ($i in 1..10) { [Hand]::To($b.X + $b.Width / 2, $end - 12 * $i) }
                [Hand]::Left($false); Start-Sleep -Milliseconds 400; Stays 'The scroll bar'
                [Hand]::To($b.X + $b.Width / 2, $end - 120); [Hand]::Left($true)
                foreach ($i in 1..12) { [Hand]::To($b.X + $b.Width / 2, $end - 120 + 14 * $i) }
                [Hand]::Left($false); Start-Sleep -Milliseconds 400; Moves 'The scroll bar'

                [Hand]::To($x, $y); [Hand]::Click()
                $lines = @(Shown).Count
                [System.Windows.Forms.Clipboard]::SetText('empty')
                [System.Windows.Forms.SendKeys]::SendWait('^a'); [System.Windows.Forms.SendKeys]::SendWait('^c'); Start-Sleep -Milliseconds 500
                $copied = @([System.Windows.Forms.Clipboard]::GetText() -split "`r?`n" | Where-Object { $_.Trim() }).Count
                Report ($lines -gt 20 -and $copied -eq $lines) "CTRL+A and CTRL+C put the console on the clipboard ($copied of $lines lines)"
                [Hand]::Click(); [System.Windows.Forms.Clipboard]::SetText('empty')
                foreach ($entry in 'Select all', 'Copy') {
                    [Hand]::RightClick()
                    $item = Menu-Item $entry
                    if ($item) { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700 } else { Shot "no-menu-$($entry -replace ' ', '-')" }
                }
                $copied = @([System.Windows.Forms.Clipboard]::GetText() -split "`r?`n" | Where-Object { $_.Trim() }).Count
                Report ($copied -eq $lines) "A right click with Select all and Copy does the same ($copied of $lines lines)"
                [Hand]::Click()

                Search-Console 'rcon'
                $box = (Find 'textbox_ConsoleSearch').Current.BoundingRectangle
                [Hand]::To($box.X + $box.Width / 2, $box.Y + $box.Height / 2); [Hand]::Click()
                $during = @(Shown).Count
                [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 900
                $text = (Find 'textbox_ConsoleSearch').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
                Report ($text -eq '' -and @(Shown).Count -ge $lines -and $during -lt $lines) "Escape clears the search ($during lines, then $(@(Shown).Count))"
            }
            # "reload" makes the server read the broken function again, which is a new error
            Step 'Minimized and hidden in the tray' {
                $script:Handle = [IntPtr]$script:Window.Current.NativeWindowHandle
                foreach ($way in 'Minimize', 'button_Hide') {
                    $before = $script:Window.Current.BoundingRectangle
                    Click $way
                    $away = Wait-Until { -not (On-Screen) } 5
                    Start-Sleep 1; Shot "tray-$way"
                    Click-Tray
                    $back = Wait-Until { On-Screen } 5
                    Start-Sleep 1
                    $after = $script:Window.Current.BoundingRectangle
                    Report ([bool]$away -and [bool]$back -and "$after" -eq "$before" -and [bool](Find 'ServerGrid')) "$($way -replace 'button_') sends the window away, a click on the icon next to the clock brings it back to the same place ($before, then $after)"
                }
            }
            Step 'Errors while nobody looks' {
                Need $java
                Select-Server $java.Name
                Wait-Until { -not (Row-Errors $java.Name) } 5 | Out-Null
                $before = [int](Find 'textBlock_ConsoleErrors').Current.Name
                Send-Rcon 25670 'reload'
                $counted = Wait-Until { [int](Find 'textBlock_ConsoleErrors').Current.Name -gt $before } 15
                Start-Sleep 2
                Report ([bool]$counted -and -not (Row-Errors $java.Name)) "An error in the console that is on screen is counted above it ($before, then $((Find 'textBlock_ConsoleErrors').Current.Name)), but is no news in the list ('$(Row-Errors $java.Name)')"
                # Once the window is back its console is looked at again, so the number is only there for up to a second.
                # Easy to miss from out here, hence a few tries. An error that came on screen never gets a number, see above.
                $script:Handle = [IntPtr]$script:Window.Current.NativeWindowHandle
                foreach ($way in 'Minimize', 'button_Hide') {
                    $new = ''; $gone = $null; $tries = 0
                    while (-not $new -and $tries -lt 6) {
                        $tries++
                        Click $way; Wait-Until { -not (On-Screen) } 5 | Out-Null
                        Send-Rcon 25670 'reload'; Start-Sleep 3
                        Click-Tray
                        $until = (Get-Date).AddSeconds(2)
                        while (-not $new -and (Get-Date) -lt $until) { try { $new = Row-Errors $java.Name } catch { } }
                        $gone = Wait-Until { (On-Screen) -and -not (Row-Errors $java.Name) } 5
                    }
                    Report ($new -match '^\d+$' -and [bool]$gone) "An error that comes while the window is away ($($way -replace 'button_')) is news ('$new', try $tries), and none any more once it is looked at"
                }
                # The server in the back keeps its number until somebody looks at it
                Need $neo
                Select-Server $neo.Name; Wait-Until { -not (Row-Errors $neo.Name) } 5 | Out-Null; Select-Server $java.Name
                Click 'Minimize'; Wait-Until { -not (On-Screen) } 5 | Out-Null
                Send-Rcon 25671 'reload'; Start-Sleep 3
                Click-Tray; Wait-Until { On-Screen } 5 | Out-Null; Start-Sleep 3
                $kept = Row-Errors $neo.Name; Shot 'tray-back'
                Select-Server $neo.Name
                $gone = Wait-Until { -not (Row-Errors $neo.Name) } 5
                Report ($kept -match '^\d+$' -and [bool]$gone) "Back from the tray the other server shows its new errors ('$kept') until it is looked at"
            }
            Step 'WindowsGSM is opened again' {
                Need $java; Need $neo
                Restart-WgsmOnly
                $ok = (Row-Has $java.Name 'Started') -and (Row-Has $neo.Name 'Started') -and (Row-Has $java.Name '0 / 10') -and (Row-Has $neo.Name '0 / 10')
                Shot 'show-02-opened-again'
                Report $ok 'Picture 2: status and players are back right after WindowsGSM is opened again'
            }
            Step 'A server hangs' {
                Need $java; Need $neo
                Select-Server $java.Name
                $from = (Wgsm-Log).Length
                $process = Hang-Server 1
                $noticed = Wait-Log 1 '\[NOTICE\] The server has not answered queries for 5 minutes, but its process is still running' $from 400
                Start-Sleep 3
                $ok = $noticed -and (Row-Has $java.Name 'Not responding') -and (Row-Has $java.Name $unknown)
                Shot 'show-03-not-responding'
                Report $ok 'Picture 3: a server that hangs shows Not responding, and the log says why'
                [Halt]::NtResumeProcess($process.Handle) | Out-Null
                $back = Wait-Log 1 '\[NOTICE\] The server answers queries again' $from 120
                Start-Sleep 3
                $ok = $back -and (Row-Has $java.Name 'Started') -and (Row-Has $java.Name '0 / 10')
                Shot 'show-04-answers-again'
                Report $ok 'Picture 4: when the server answers again, the status goes back to Started'
            }
            Step 'Restart when it hangs' {
                Close-WgsmOnly
                Set-Setting 1 'stoptimeout' '20'; Add-Content "$Work\servers\1\configs\WindowsGSM.cfg" 'restartonhang="1"'
                Start-Wgsm
                Need $neo
                if (Server-Process 1) { Stop-Server $java 'stop before the hang' }
                Start-Server $java
                if (-not (Wait-Until { Row-Has $java.Name '0 / 10' } 90)) { throw 'The server does not answer queries.' }
                Start-Sleep 10
                $from = (Wgsm-Log).Length; $old = (Server-Process 1).ProcessId
                Hang-Server 1 | Out-Null
                $noticed = Wait-Log 1 '\[NOTICE\] The server has not answered queries for 5 minutes\. WindowsGSM is restarting it' $from 400
                Start-Sleep 1; Shot 'show-05-restart-when-it-hangs'
                $new = Wait-Until { $p = Server-Process 1; if ($p -and $p.ProcessId -ne $old) { $p } } 120
                Wait-Ready $java
                Wait-Until { Row-Has $java.Name '0 / 10' } 90 | Out-Null
                $ok = $noticed -and $new -and (Row-Has $java.Name 'Started')
                Shot 'show-06-after-the-restart'
                Report $ok 'Pictures 5 and 6: with the switch on, the server that hangs is restarted'
            }
            Step 'A server that keeps crashing' {
                Close-WgsmOnly
                Set-Setting 1 'autorestart' '1'; Set-Setting 1 'stoptimeout' ''
                Start-Wgsm
                Need $neo
                if (Server-Process 1) { Stop-Server $java 'stop before the crashes' }
                Start-Server $java
                $from = (Wgsm-Log).Length; $old = 0
                foreach ($crash in 1..3) {
                    $process = Wait-Until { $p = Server-Process 1; if ($p -and $p.ProcessId -ne $old) { $p } } 120
                    if (-not $process) { throw "No process before crash $crash." }
                    $old = $process.ProcessId
                    if (-not (Wait-Until { Row-Has $java.Name 'Started' } 60)) { throw "Not started before crash $crash." }
                    Start-Sleep 2
                    Stop-Process -Id $old -Force
                }
                $done = Wait-Log 1 '\[NOTICE\] The server crashed 3 times in a row' $from 60
                Start-Sleep 5; Select-Server $java.Name
                $ok = $done -and -not (Server-Process 1) -and (Row-Has $java.Name 'Crashed')
                Shot 'show-07-crash-loop'
                Write-Host (Wgsm-Log).Substring($from)
                Report $ok 'Picture 7: after 3 crashes in a row the server stays off, and the log says why'
            }
            Step 'Questions inside the window' {
                Need $neo
                Select-Server $neo.Name
                [Windows]::PostMessage([IntPtr]$script:Window.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
                $asked = Wait-Until { Find 'PART_AffirmativeButton' } 15
                Start-Sleep 1; Shot 'show-08-close-question'
                Report ([bool]$asked) 'Picture 8: closing WindowsGSM while a server runs asks first'
                Answer $false
                Select-Server $java.Name
                Click-Menu 'Servers' 'Delete server'
                $asked = Wait-Until { Find 'PART_AffirmativeButton' } 15
                Start-Sleep 1; Shot 'show-09-delete-question'
                Report ([bool]$asked) 'Picture 9: deleting a server asks first'
                Answer $false
            }
            Step 'Light theme, opened again after the crashes' {
                Need $neo
                Close-WgsmOnly
                Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'False'
                Start-Wgsm; Select-Server $java.Name; Start-Sleep 2
                $ok = (Row-Has $java.Name 'Crashed') -and (Row-Has $neo.Name 'Started')
                Shot 'show-10-light'
                Report $ok 'Picture 10: Crashed stays in the list after WindowsGSM is opened again'
                # The same console in the light theme, with the new errors of the other server in the list.
                # That one was only picked up and has no console here, so it starts again, in the back.
                Stop-Server $neo 'stop of the picked up server, before the light picture'
                Start-Server $java; Start-Behind $neo $java
                Send-Command 'say Back in a minute'
                $said = Wait-Until { (Console-Text) -match '\[Server\] Back in a minute' } 20
                Wait-Until { Row-Errors $neo.Name } 15 | Out-Null
                Start-Sleep 2; Shot 'show-14-console-light'
                Report ([bool]$said -and (Row-Errors $neo.Name) -match '^\d+$' -and -not (Row-Errors $java.Name)) "Picture 14: light theme, the console keeps its colors and the list shows the new errors of the server in the back ('$(Row-Errors $neo.Name)')"
                Stop-Server $java 'stop at the end, after the console pictures'
                Stop-Server $neo 'stop at the end'
            }
            break
        }
        foreach ($s in $java, $neo) {
            Test-Common $s
            Step 'Picked up, RCON off' { Set-Rcon $s $false; Start-Server $s; Restart-WgsmOnly; Stop-Server $s 'stop when picked up without RCON' }
        }
        Step 'Two picked up servers at once' {
            Start-Server $java; Start-Server $neo; Restart-WgsmOnly
            $p1 = Server-Process 1; $p2 = Server-Process 2; $from = (Wgsm-Log).Length; $since = Get-Date
            Select-Server $java.Name; Click 'button_Stop'; Select-Server $neo.Name; Click 'button_Stop'
            Check-Stopped $java 'two at once' $p1 $from $since
            Check-Stopped $neo 'two at once' $p2 $from $since
        }
        Step 'A crash is shown' {
            Start-Server $java
            Stop-Process -Id (Server-Process 1).ProcessId -Force
            Report ([bool](Wait-Until { Row-Has $java.Name 'Crashed' } 20)) 'A crashed server shows Crashed in the list'
            $line = Wait-Until { Find 'button_CrashAlert' } 5
            Report ([bool]$line) 'The line next to the buttons names the crashed server'
            Shot 'crashed'
            Restart-WgsmOnly
            Report (Row-Has $java.Name 'Crashed') 'Crashed is still there after WindowsGSM was closed and opened'
            Start-Server $java; $process = Server-Process 1; $from = (Wgsm-Log).Length
            Stop-Process -Id $script:Wgsm.Id -Force; Stop-Process -Id $process.ProcessId -Force; Start-Wgsm
            Report ((Row-Has $java.Name 'Stopped') -and (Wgsm-Log).Substring($from) -match 'has ended since then') 'A server that ended while WindowsGSM was closed is shown as stopped, and the log says so'
            Start-Server $java
            Report (-not (Row-Has $java.Name 'Crashed')) 'Crashed is gone after the next start'
            Stop-Server $java 'stop after a crash'
        }
        Step 'A crash of a picked up server' {
            # Long enough that a clean exit would count as one
            Start-Server $java; Start-Sleep 60; Restart-WgsmOnly
            $from = (Wgsm-Log).Length
            Stop-Process -Id (Server-Process 1).ProcessId -Force
            $done = Wait-Log 1 'Server: Crashed' $from 60
            Start-Sleep 2
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ([bool]$done -and (Row-Has $java.Name 'Crashed') -and $text -notmatch 'Closed on its own') 'A picked up server that crashes is called crashed, not closed on its own'
            Start-Server $java; Stop-Server $java 'stop after a crash when picked up'
        }
        Step 'A shutdown from inside the game is no crash' {
            Start-Server $java; Start-Sleep 60
            $from = (Wgsm-Log).Length
            Select-Server $java.Name; Send-Command 'stop'
            $done = Wait-Log 1 'Server: Closed on its own' $from 60
            Start-Sleep 3
            Report ($done -and (Row-Has $java.Name 'Stopped') -and (Wgsm-Log).Substring($from) -notmatch 'Server: Crashed') 'A server that was shut down from its console is shown as stopped'
        }
        Step 'Restart after a crash' {
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'autorestart' '1'; Start-Wgsm
            Start-Server $java
            $old = (Server-Process 1).ProcessId; $from = (Wgsm-Log).Length
            Stop-Process -Id $old -Force
            Report ([bool](Wait-Log 1 'Server: Started \| Restart after a crash' $from 60)) 'A crashed server is started again'
            if (-not (Wait-Until { $p = Server-Process 1; $p -and $p.ProcessId -ne $old } 120)) { throw 'No new process.' }
            Wait-Ready $java
            Report (Row-Has $java.Name 'Started') 'The list shows Started after the automatic restart'
            Stop-Server $java 'stop after the automatic restart'
        }
        Step 'Restart after a shutdown from inside the game' {
            Start-Server $java; Start-Sleep 60
            $old = (Server-Process 1).ProcessId; $from = (Wgsm-Log).Length
            Select-Server $java.Name; Send-Command 'stop'
            $done = Wait-Log 1 'Server: Started \| Closed on its own' $from 120
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and $text -match 'Server: Closed on its own' -and $text -notmatch 'Server: Crashed|Restart after a crash') 'A server that shut itself down is started again, and the log names no crash'
            if (-not (Wait-Until { $p = Server-Process 1; $p -and $p.ProcessId -ne $old } 120)) { throw 'No new process.' }
            Wait-Ready $java
            Stop-Server $java 'stop after its own shutdown'
        }
        Step 'Kill during a stop' {
            Start-Server $neo
            $process = Server-Process 2; $from = (Wgsm-Log).Length
            Click 'button_Stop'; Start-Sleep -Milliseconds 300; Click 'button_Kill'
            $done = Wait-Log 2 'Server: Stopped' $from 30
            Report ($done -and -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue)) 'Kill process works while a server stops'
            Start-Server $neo; Stop-Server $neo 'stop after a kill'
        }
        Step 'Edit config: time limit' {
            Select-Server $neo.Name; Click 'button_EditConfig'; Start-Sleep 2; Shot 'edit-config'
            Report ([bool](Find 'numericUpDown_EC_StopTimeout')) 'Edit config has the field for the time limit'
            Click 'button_EC_SaveConfig'; Start-Sleep 1
            Report ((Get-Setting 2 'stoptimeout') -eq '') 'An empty time limit stays empty'
        }
        Step 'Edit config: warning times and text' {
            function Fill([string]$Id, [string]$Text) { (Find $Id).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text) }
            Select-Server $neo.Name; Click 'button_EditConfig'; Start-Sleep 2
            Report ((Find 'textbox_EC_WarnMinutes') -and (Find 'textbox_EC_WarnText') -and (Find 'textbox_EC_WarnCommand') -and -not (Find 'text_EC_WarnMinutesError')) 'Edit config has the fields for the warning'
            Fill 'textbox_EC_WarnMinutes' '0, 500'; Fill 'textbox_EC_WarnText' 'Restart in {minutes} min'
            Click 'button_EC_SaveConfig'; Start-Sleep 1; Shot 'edit-config-times-refused'
            Report ([bool](Find 'text_EC_WarnMinutesError') -and (Get-Setting 2 'warnminutes') -eq '' -and (Get-Setting 2 'warntext') -eq '') 'Times outside 1 to 120 are refused, and nothing is saved'
            Fill 'textbox_EC_WarnMinutes' '1,30 10'
            Click 'button_EC_SaveConfig'; Start-Sleep 1
            $minutes = Get-Setting 2 'warnminutes'; $text = Get-Setting 2 'warntext'
            Report ($minutes -eq '30, 10, 1' -and $text -eq 'Restart in {minutes} min') "Own times and text are saved: '$minutes', '$text'"
            Select-Server $neo.Name; Start-Sleep 1; Shot 'warn-players-own-times'
            Click 'button_EditConfig'; Start-Sleep 2
            Fill 'textbox_EC_WarnMinutes' ''; Fill 'textbox_EC_WarnText' ''
            Click 'button_EC_SaveConfig'; Start-Sleep 1
            Report ((Get-Setting 2 'warnminutes') -eq '' -and (Get-Setting 2 'warntext') -eq '') 'Emptied fields go back to the default'
            # In the smallest window the fields scroll, and the box for the start parameters stays usable
            $shape = $script:Window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern); $before = $script:Window.Current.BoundingRectangle
            $shape.Resize(1000, 690); Start-Sleep 1
            Select-Server $neo.Name; Click 'button_EditConfig'; Start-Sleep 2; Shot 'edit-config-smallest-window'
            $box = (Find 'textbox_EC_ServerParam').Current.BoundingRectangle; $save = (Find 'button_EC_SaveConfig').Current.BoundingRectangle; $all = $script:Window.Current.BoundingRectangle
            Report ($box.Height -ge 60 -and $save.Y + $save.Height -le $all.Y + $all.Height) "In the smallest window the start parameters keep $([int]$box.Height) pixels and Save stays in sight"
            Click 'button_EC_SaveConfig'; Start-Sleep 1
            $shape.Resize($before.Width, $before.Height); Start-Sleep 1
        }
        Step 'An imported server keeps its port and slots' {
            # A copy of the first server with a port and slots of its own, as someone would bring it along from elsewhere
            $source = "$Work\import-source"
            Copy-Item $java.Files $source -Recurse
            $file = "$source\server.properties"
            (Get-Content $file) -replace '^server-port=.*', 'server-port=25580' -replace '^query\.port=.*', 'query.port=25580' -replace '^max-players=.*', 'max-players=33' -replace '^rcon\.port=.*', 'rcon.port=25680' | Set-Content $file
            $from = (Wgsm-Log).Length
            # Steam no longer delivers the Risk of Rain 2 server. Not offered for a new server, an existing folder can be imported.
            Click-Menu 'Servers' 'Install server'; Start-Sleep 1
            Report (-not (Game-Offered 'comboBox_InstallGameServer' 'Risk of Rain 2 Dedicated Server') -and (Game-Offered 'comboBox_InstallGameServer' 'Rust Dedicated Server')) 'Risk of Rain 2 is not offered for a new server'
            Click-Menu 'Servers' 'Import server'; Start-Sleep 1
            Report (Game-Offered 'comboBox_ImportGameServer' 'Risk of Rain 2 Dedicated Server') 'Risk of Rain 2 can still be imported'
            Pick-Game 'comboBox_ImportGameServer' 'Minecraft: Java Edition Server'
            (Find 'textbox_ServerDir').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($source)
            Click 'button_Import'
            $id = Wait-Until { if ((Wgsm-Log).Substring($from) -match '\[#(\d+)\] Import: Success') { $Matches[1] } } 300
            if (-not $id) { Shot 'import'; throw 'The import did not finish.' }
            Start-Sleep 3
            Write-Host (Wgsm-Log).Substring($from)
            $port = Get-Setting $id 'serverport'; $slots = Get-Setting $id 'servermaxplayer'
            Report ($id -eq '3' -and $port -eq '25580' -and $slots -eq '33' -and (Wgsm-Log).Substring($from) -match 'Taken from the files of this server: port 25580, 33 slots') "The import takes port and slots from the files of the server: port '$port', slots '$slots'"
            $files = "$Work\servers\$id\serverfiles"; $log = "$files\logs\latest.log"
            $imported = @{
                Id = [int]$id; Name = (Get-Setting $id 'servername'); Files = $files; Log = $log
                Ready = { (Read-Shared $log) -match 'Done \(' }.GetNewClosure()
                Tail = { Write-Host ((Read-Shared $log) -split "`n" | Select-Object -Last 15 | Out-String) }.GetNewClosure()
                Saved = { param($since) (Get-Item "$files\world\level.dat").LastWriteTime -ge $since }.GetNewClosure()
            }
            Start-Server $imported
            $now = Get-Content "$files\server.properties"
            Report ([bool]($now -match '^server-port=25580$') -and [bool]($now -match '^max-players=33$')) 'The first start leaves port and slots in server.properties as they were'
            Stop-Server $imported 'stop of the imported server'
        }
        Step 'Time limit' {
            # A paused process can't save or close, so only the limit can end the stop
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'autorestart' '0'; Set-Setting 1 'stoptimeout' '20'; Start-Wgsm
            Start-Server $java
            Add-Type 'using System; using System.Runtime.InteropServices; public static class Nt { [DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr p); }'
            $process = Get-Process -Id (Server-Process 1).ProcessId
            [Nt]::NtSuspendProcess($process.Handle) | Out-Null
            $from = (Wgsm-Log).Length
            $watch = [Diagnostics.Stopwatch]::StartNew()
            Click 'button_Stop'
            $done = Wait-Log 1 'Server: Stopped' $from 120
            $seconds = [int]$watch.Elapsed.TotalSeconds
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and $text -match 'did not close within 20 seconds' -and $process.HasExited -and $seconds -ge 20 -and $seconds -le 30) "A server that hangs is ended after the limit, and the log says so (after ${seconds}s)"
        }
        Step 'Warn players' { Test-Warning $java 'warning with console' '\[Server\] Server restarts in 1 minute' }
        Step 'Warn players, picked up' { Set-Rcon $java $true; Test-Warning $java 'warning over RCON' '\[Rcon\] Server restarts in 1 minute' -PickedUp }
        Step 'Warn players, NeoForge picked up' { Set-Rcon $neo $true; Test-Warning $neo 'warning over RCON' '\[Rcon\] Server restarts in 1 minute' -PickedUp }
        Step 'Warn players, own time and text' { Test-Warning $java 'own time and text' '\[Server\] Neustart in 2 Minuten' -Minutes '2' -Text 'Neustart in {minutes} Minuten' -Expect 'say Neustart in 2 Minuten' -Ahead 5 }
        Step 'Crash loop' {
            # Every restart gets killed again, after the third crash the server has to stay off
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'autorestart' '1'; Set-Setting 1 'stoptimeout' ''; Start-Wgsm
            Start-Server $java
            $from = (Wgsm-Log).Length; $old = 0
            foreach ($crash in 1..3) {
                $process = Wait-Until { $p = Server-Process 1; if ($p -and $p.ProcessId -ne $old) { $p } } 120
                if (-not $process) { throw "No process before crash $crash." }
                $old = $process.ProcessId
                if (-not (Wait-Until { Row-Has $java.Name 'Started' } 60)) { throw "Not started before crash $crash." }
                Start-Sleep 2
                Stop-Process -Id $old -Force
            }
            $done = Wait-Log 1 '\[NOTICE\] The server crashed 3 times in a row' $from 60
            Start-Sleep 10
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and -not (Server-Process 1) -and (Row-Has $java.Name 'Crashed') -and [regex]::Matches($text, 'Server: Started \| Restart after a crash').Count -eq 2) 'After 3 crashes in a row the server stays off'
            Start-Server $java; Stop-Server $java 'stop after a crash loop'
        }
        Step 'Hanging server' {
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'stoptimeout' '20'; Add-Content "$Work\servers\1\configs\WindowsGSM.cfg" 'restartonhang="1"'; Start-Wgsm
            Start-Server $java
            if (-not (Wait-Until { -not (Row-Has $java.Name ([string][char]0x2013 + ' / 10')) } 60)) { throw 'The server does not answer queries.' }
            Start-Sleep 10
            $process = Get-Process -Id (Server-Process 1).ProcessId; $old = $process.Id; $from = (Wgsm-Log).Length; $watch = [Diagnostics.Stopwatch]::StartNew()
            [Nt]::NtSuspendProcess($process.Handle) | Out-Null
            $done = Wait-Log 1 '\[NOTICE\] The server has not answered queries for 5 minutes' $from 400
            $minutes = [math]::Round($watch.Elapsed.TotalMinutes, 1); Shot 'not-responding'
            $new = Wait-Until { $p = Server-Process 1; if ($p -and $p.ProcessId -ne $old) { $p } } 120
            Write-Host (Wgsm-Log).Substring($from)
            Report ($done -and $new -and $minutes -ge 4.9 -and $minutes -le 6) "A server that stops answering is restarted (noticed after $minutes minutes)"
            Wait-Ready $java
            Stop-Server $java 'stop after a hang'
            Set-Setting 1 'autorestart' '0'
        }
        Step 'Backup and restore' {
            $marker = "$($java.Files)\world\marker.txt"; $extra = "$($java.Files)\world\extra.txt"
            Set-Content $marker 'before'; $level = (Get-FileHash "$($java.Files)\world\level.dat").Hash
            Select-Server $java.Name; $from = (Wgsm-Log).Length
            Click 'button_Backup'; Answer $true
            $done = Wait-Log 1 'Server: (Backed up|Fail)' $from 300
            $file = Get-ChildItem "$Work\backups\1" -Filter '*.zip'
            Report ($done -and (Wgsm-Log).Substring($from) -match 'Server: Backed up' -and @($file).Count -eq 1) "Backup is written: $($file.Name), $([int]($file.Length / 1MB)) MB"

            # One changed, one new and one damaged file
            Set-Content $marker 'after'; Set-Content $extra 'new'; Set-Content "$($java.Files)\world\level.dat" 'broken'
            $from = (Wgsm-Log).Length
            Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Shot 'restore'; Click 'button_RestoreBackup'; Answer $true
            $done = Wait-Log 1 'Server: (Restored|Fail)' $from 300
            Report ($done -and (Get-Content $marker) -eq 'before' -and -not (Test-Path $extra) -and (Get-FileHash "$($java.Files)\world\level.dat").Hash -eq $level) 'Restore brings the world back as it was'
            Write-Host (Wgsm-Log).Substring($from)
            Report (-not (Get-ChildItem "$Work\servers\1" -Recurse -Filter '*before-restore*')) 'Restore leaves nothing behind'
            Start-Sleep 1; Start-Server $java; Stop-Server $java 'stop after a restore'
        }
        Step 'A server that WindowsGSM lost' {
            # The same Java and the same folder, but started by somebody else. Two servers in one world would break it.
            $lost = Start-Process "$env:JAVA_HOME\bin\java.exe" '-Xmx1G -jar server.jar nogui' -WorkingDirectory $java.Files -PassThru -WindowStyle Minimized
            Report ([bool](Wait-Until { (Server-Process $java.Id).ProcessId -eq $lost.Id } 180)) 'A server runs outside of WindowsGSM'
            $from = (Wgsm-Log).Length
            Select-Server $java.Name
            Click 'button_Start'
            Report ([bool](Wait-Log $java.Id "\[ERROR\] java \(process $($lost.Id)\) still has the world" $from 60)) 'The start stops and names the process'
            Start-Sleep 2
            Click 'button_Backup'; Answer $true
            Report ([bool](Wait-Log $java.Id 'Server: Failed to back up' $from 60)) 'No backup of a world that is in use'
            Write-Host (Wgsm-Log).Substring($from)
            Report (-not $lost.HasExited) 'It was left alone'
            Stop-Process -Id $lost.Id -Force
            $lost.WaitForExit(15000) | Out-Null
            Start-Server $java
            Stop-Server $java 'stop after the lost server is gone'
        }
        Step 'Closing WindowsGSM' {
            Start-Server $neo
            $process = Server-Process 2; $since = Get-Date
            [Windows]::PostMessage([IntPtr]$script:Window.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
            Shot 'close-question'; Answer $true
            $closed = $script:Wgsm.WaitForExit(200000)
            Report ($closed -and -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue) -and (& $neo.Saved $since)) 'Closing WindowsGSM saves and stops the server first'
        }
        Step 'Light theme' { Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'False'; Start-Wgsm; Select-Server $java.Name; Shot 'main-light' }
        Step 'Delete a server' {
            $from = (Wgsm-Log).Length
            Click-Menu 'Servers' 'Delete server'; Shot 'delete-question'; Answer $false; Start-Sleep 2
            Report (Test-Path "$Work\servers\1\configs\WindowsGSM.cfg") 'No in the question keeps the server'
            Click-Menu 'Servers' 'Delete server'; Answer $true
            $done = Wait-Log 1 'Server: (Deleted|Fail)' $from 120
            Report ($done -and -not (Test-Path "$Work\servers\1") -and (Test-Path "$($neo.Files)\world\level.dat") -and @(Get-ChildItem "$Work\backups\1" -Filter '*.zip').Count -eq 1) 'Deleting removes only this server, its backups stay'
            Report (-not (Row-Has $java.Name 'Stopped')) 'The deleted server is gone from the list'
        }
    }

    'Zomboid' {
        New-Server 1 'Project Zomboid Dedicated Server' 'Zomboid test' 16261 16261 'Muldraugh, KY' "-Xms3g -Xmx3g -servername wgsmtest -adminpassword $Password"
        Install-Steam 1 380870
        $home1 = "$Work\servers\1\Zomboid"; $log = "$home1\server-console.txt"
        # A second server of the same game that keeps its saves in the folder of the first. It is never started.
        New-Server 2 'Project Zomboid Dedicated Server' 'Zomboid second' 16271 16271 'Muldraugh, KY' "-servername wgsmtest -cachedir $home1"
        Set-Content "$Work\servers\2\serverfiles\readme.txt" 'second server'
        $s = @{
            Id = 1; Name = 'Zomboid test'; Log = $log
            Ready = { (Read-Shared $log) -match 'SERVER STARTED' }
            Tail = { Write-Host ((Read-Shared $log) -split "`n" | Where-Object { $_ -notmatch 'password' } | Select-Object -Last 25 | Out-String) }
            Saved = { param($since) $f = Newest "$home1\Saves\Multiplayer\wgsmtest"; Write-Host "Newest save file: $($f.Name) $($f.LastWriteTime), stop at $since"; $f -and $f.LastWriteTime -ge $since }
        }
        function Set-Rcon([string]$Value) {
            $ini = "$home1\Server\wgsmtest.ini"
            [IO.File]::WriteAllLines($ini, ((Get-Content $ini) -replace '^RCONPassword=.*', "RCONPassword=$Value"))
        }
        Start-Wgsm
        Step 'First start' { Start-Server $s; Shot 'running'; Stop-Server $s 'stop'; & $s.Tail }
        Step 'Restart' { Start-Server $s; Stop-Server $s 'restart' 'button_Restart'; Wait-Ready $s; Stop-Server $s 'stop after restart' }
        # The server answers "Message sent." when it has put the text into the chat. With its console inside WindowsGSM
        # the answer is in the console, over RCON it comes back to WindowsGSM, which only then counts the warning as sent.
        Step 'Warn players' {
            Test-Warning $s 'warning with console' 'Message sent'
            Get-ChildItem "$home1\Logs" -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $file = $_; (Read-Shared $file.FullName) -split "`n" | Where-Object { $_ -match 'restarts in' -and $_ -notmatch 'password' } | Select-Object -Last 3 | ForEach-Object { Write-Host "  $($file.Name): $($_.Trim())" } }
        }
        Step 'Warn players, picked up' {
            Set-Rcon $Password
            $began = Get-Date
            $rcon = $s.Clone(); $rcon.Said = { Wgsm-Log }
            Test-Warning $rcon 'warning over RCON' 'Players warned: servermsg "Server restarts in 1 minute" \| Server answered: Message sent' -PickedUp
            $wrong = (Wgsm-Log) -split "`n" | Where-Object { $_ -match 'could not be warned' }
            Report (-not $wrong) "No warning was refused by the server$(if ($wrong) { ': ' + ($wrong -join ' / ') })"
            # What the server itself wrote down in this step: the message went into the chat
            $inChat = @(Get-ChildItem "$home1\Logs" -Recurse -File -Filter '*chat.txt' -ErrorAction SilentlyContinue | ForEach-Object { (Read-Shared $_.FullName) -split "`n" } |
                Where-Object { $_ -match '\[(\d\d-\d\d-\d\d \d\d:\d\d:\d\d)\.\d+\] Server alert message: ''Server restarts in 1 minute'' sent' -and [datetime]::ParseExact($Matches[1], 'dd-MM-yy HH:mm:ss', $null) -ge $began })
            $inChat | ForEach-Object { Write-Host "  chat log: $($_.Trim())" }
            Report ($inChat.Count -eq 1) "The chat log of the server has the message that came over RCON: $($inChat.Count) time(s)"
        }
        Step 'Picked up with RCON' { Set-Rcon $Password; Start-Server $s; Restart-WgsmOnly; Stop-Server $s 'stop when picked up with RCON'; & $s.Tail }
        Step 'Picked up, RCON off' { Set-Rcon ''; Start-Server $s; Restart-WgsmOnly; Stop-Server $s 'stop when picked up without RCON'; & $s.Tail }
        # The password in the files no longer fits the running server. The server refuses the login,
        # and WindowsGSM has to see that and stop the server the other way, with a save.
        Step 'Picked up, RCON password changed' {
            Set-Rcon $Password; Start-Server $s
            Set-Rcon "$Password-changed"; Restart-WgsmOnly
            $changed = [bool](@(Get-Content "$home1\Server\wgsmtest.ini") -match ('^RCONPassword=' + [regex]::Escape("$Password-changed") + '$'))
            Report $changed 'The files have another RCON password than the running server when it is stopped'
            Stop-Server $s 'stop when picked up with a changed RCON password'
            (Read-Shared $log) -split "`n" | Where-Object { $_ -match 'RCON' -and $_ -notmatch [regex]::Escape($Password) } | Select-Object -Last 4 | ForEach-Object { Write-Host "  server: $($_.Trim())" }
            Set-Rcon ''
        }
        Step 'Restore with a shared save folder' {
            $marker = "$home1\marker.txt"; Set-Content $marker 'before'
            Select-Server 'Zomboid second'; $from = (Wgsm-Log).Length
            Click 'button_Backup'; Answer $true
            $done = Wait-Log 2 'Server: (Backed up|Failed)' $from 300
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and $text -match 'Server: Backed up' -and $text -match [regex]::Escape("replaces it: $home1")) 'The backup of a second server takes the shared save folder along'
            Set-Content $marker 'after'

            # The first server runs: nothing may be replaced under it
            Start-Server $s
            $process = Server-Process 1
            Select-Server 'Zomboid second'; $from = (Wgsm-Log).Length
            Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Shot 'restore-shared'; Click 'button_RestoreBackup'; Answer $true
            $done = Wait-Log 2 'Server: (Restored|Failed)' $from 120
            Start-Sleep 2; $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and $text -match 'Failed to restore backup' -and $text -match 'server #1 \(Zomboid test\) is using right now' -and $text -match 'Nothing was changed') 'Restore is refused while another server uses the same save folder'
            $alive = Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue
            Report ($alive -and (Row-Has $s.Name 'Started') -and (Get-Content $marker) -eq 'after' -and -not (Get-ChildItem "$Work\servers\1", "$Work\servers\2" -Filter '*before-restore*')) 'The running server and its saves are untouched'
            Stop-Server $s 'stop after the refused restore'

            # The first server is stopped: the restore goes through and names it
            Select-Server 'Zomboid second'; $from = (Wgsm-Log).Length
            Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Click 'button_RestoreBackup'; Answer $true
            $done = Wait-Log 2 'Server: (Restored|Failed)' $from 300
            Start-Sleep 2; $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($done -and $text -match 'Server: Restored' -and $text -match 'Server #1 \(Zomboid test\) keeps its saves in the same folder' -and (Get-Content $marker) -eq 'before' -and -not (Get-ChildItem "$Work\servers\1", "$Work\servers\2" -Filter '*before-restore*')) 'With that server stopped the restore goes through and says whose saves it replaced'
        }
    }

    'Valheim' {
        New-Server 1 'Valheim Dedicated Server' 'Valheim test' 2456 2457 'wgsmtest' "-password $($Password.Substring(0, 12)) -savedir .\save-data -public 0"
        Install-Steam 1 896660
        $save = "$Work\servers\1\serverfiles\save-data"
        $s = @{
            Id = 1; Name = 'Valheim test'
            Ready = { ((Find 'console').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -match 'Game server connected|Opened Steam server') -and (Newest $save '*.fwl*') }
            Tail = { Get-ChildItem $save -Recurse -File -ErrorAction SilentlyContinue | Select-Object Name, Length, LastWriteTime | Out-String | Write-Host }
            Saved = { param($since) $f = Newest $save '*.db*'; $f -and $f.LastWriteTime -ge $since }
        }
        # Listens on all addresses, also after WindowsGSM was opened again
        Set-Setting 1 'serverip' '0.0.0.0'
        Start-Wgsm
        Test-Common $s
    }

    # Updates and starts that go wrong while nobody looks. The server has to run again afterwards, or the log has to say why not.
    'Trouble' {
        New-Server 1 'Valheim Dedicated Server' 'Trouble test' 2456 2457 'wgsmtest' "-password $($Password.Substring(0, 12)) -savedir .\save-data -public 0"
        Install-Steam 1 896660
        $files = "$Work\servers\1\serverfiles"
        $s = @{
            Id = 1; Name = 'Trouble test'
            Ready = { (Console-Text) -match 'Game server connected|Opened Steam server' }
            Tail = { Write-Host ((Console-Text) -split "`n" | Select-Object -Last 15 | Out-String) }
            Saved = { $true }
        }
        Set-Setting 1 'serverip' '0.0.0.0'; Set-Setting 1 'updateonstart' '1'; Set-Setting 1 'autorestart' '1'
        $steam = "$Work\bin\steamcmd"; New-Item -ItemType Directory -Force $steam | Out-Null
        # Takes the place of SteamCMD: fails, or does nothing at all
        Add-Type -OutputType ConsoleApplication -OutputAssembly "$steam\steamcmd.exe" -TypeDefinition @'
public static class SteamStandIn {
    public static int Main() {
        System.Console.WriteLine("Connecting anonymously to Steam Public...OK");
        if (System.IO.File.Exists(System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "hang"))) { System.Threading.Thread.Sleep(-1); }
        System.Console.WriteLine("Error! App '896660' state is 0x602 after update job.");
        return 8;
    }
}
'@
        Start-Wgsm
        function Since([int]$From) { return (Wgsm-Log).Substring($From) }

        Step 'The update on start fails' {
            $from = (Wgsm-Log).Length
            Start-Server $s
            Write-Host (Since $from)
            Report ((Since $from) -match '\[#1\].*state is 0x602' -and (Row-Has $s.Name 'Started')) 'The server starts with the old files, and the log says why'
        }
        Step 'SteamCMD hangs' {
            # The real one, logged in and with nothing to do. It must not look like a download.
            $idle = Start-Process "$Work\steam\steamcmd.exe" '+login anonymous' -PassThru -WindowStyle Minimized
            function Bytes { ($all = Get-CimInstance Win32_Process -Filter "Name='steamcmd.exe'" | Where-Object { $_.ExecutablePath -like "$Work\steam\*" }) | Out-Null; return ($all | ForEach-Object { $_.ReadTransferCount + $_.WriteTransferCount + $_.OtherTransferCount } | Measure-Object -Sum).Sum }
            Set-Content "$steam\hang" ''
            $from = (Wgsm-Log).Length; $since = Get-Date
            Select-Server $s.Name
            Click 'button_Restart'
            Report ([bool](Wait-Until { Row-Has $s.Name 'Updating' } 120)) 'The restart waits for SteamCMD'
            Start-Sleep 60
            $before = Bytes; $watch = [Diagnostics.Stopwatch]::StartNew()
            $done = Wait-Log 1 'Server: Restarted' $from 900
            $used = (Bytes) - $before
            Report ($before -gt 0 -and $used -lt 256KB) "The real SteamCMD moved $([math]::Round($used / 1KB)) KB in $([int]$watch.Elapsed.TotalSeconds) s without anything to do"
            Stop-Process -Id $idle.Id -Force
            Write-Host (Since $from)
            Report ($done -and (Since $from) -match '\[#1\].*did nothing for 10 minutes') "SteamCMD is ended and the server runs again after $([int]((Get-Date) - $since).TotalSeconds) s"
            Report (-not (Get-CimInstance Win32_Process -Filter "Name='steamcmd.exe'" | Where-Object { $_.ExecutablePath -like "$steam\*" })) 'No SteamCMD is left'
            Wait-Ready $s
            Remove-Item "$steam\*" -Recurse -Force
        }
        Step 'A crash with "Update on start"' {
            # With the real SteamCMD, WindowsGSM loads it anew
            $from = (Wgsm-Log).Length; $old = Server-Process 1
            Stop-Process -Id $old.ProcessId -Force
            $done = Wait-Log 1 'Server: Started \| Restart after a crash' $from 600
            Write-Host (Since $from)
            Report ($done -and (Since $from) -match 'Server: Updated') 'The server is updated and started again'
            Set-Setting 1 'updateonstart' '0'
            Restart-WgsmOnly
        }
        Step 'Kill between two tries' {
            Rename-Item "$files\valheim_server.exe" 'valheim_server.real'
            $from = (Wgsm-Log).Length
            Select-Server $s.Name
            Click 'button_Restart'
            $waits = Wait-Log 1 '\[NOTICE\] The server didn''t start' $from 120
            Click 'button_Kill'
            $off = Wait-Until { Row-Has $s.Name 'Stopped' } 5
            Start-Sleep 20
            Write-Host (Since $from)
            Report ($waits -and $off -and (Since $from) -match '\[#1\] Server: Killed' -and ([regex]::Matches((Since $from), 'Trying again in')).Count -eq 1) 'Kill ends it, there is no second try'
            Rename-Item "$files\valheim_server.real" 'valheim_server.exe'
            Start-Server $s
        }
        Step 'The server does not start again' {
            # A running EXE can be renamed. The restart then finds none. (Three crashes in a row are in Showcase.)
            Rename-Item "$files\valheim_server.exe" 'valheim_server.real'
            $from = (Wgsm-Log).Length
            Select-Server $s.Name
            Click 'button_Restart'
            $done = Wait-Log 1 '\[NOTICE\] The server failed to start 3 times in a row' $from 180
            Start-Sleep 20
            Write-Host (Since $from)
            Report ($done -and ([regex]::Matches((Since $from), 'Trying again in')).Count -eq 2) 'WindowsGSM tries 3 times and then says that it stops'
            Report ((Row-Has $s.Name 'Crashed') -and -not $script:Wgsm.HasExited) 'The list says so'
            Shot 'trouble-not-started'
            Rename-Item "$files\valheim_server.real" 'valheim_server.exe'
            Start-Server $s
            Stop-Server $s 'stop after all of that'
        }
    }

    # WindowsGSM is ended in the middle of something and opened again. What it does then depends on servers\<ID>\cache\run.json.
    # The server is a small program under the name of Valheim's: it says that it's ready and saves on CTRL+C, slowly if wanted.
    'Reopen' {
        New-Server 1 'Valheim Dedicated Server' 'Night shift' 2456 2457 'wgsmtest' "-password $($Password.Substring(0, 12)) -savedir .\save-data -public 0"
        New-Server 2 'Valheim Dedicated Server' 'Side server' 2466 2467 'wgsmtest' "-password $($Password.Substring(0, 12)) -savedir .\save-data -public 0"
        Set-Setting 1 'autostart' '1'; Set-Setting 2 'autorestart' '1'
        Add-Type -OutputType ConsoleApplication -OutputAssembly "$Work\stand-in.exe" -TypeDefinition @'
using System; using System.IO; using System.Threading;
public static class StandIn {
    static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    static readonly ManualResetEvent Stop = new ManualResetEvent(false);
    public static int Main() {
        Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; Stop.Set(); };
        File.WriteAllText(Path.Combine(Folder, "server.log"), "Game server connected\r\n");
        Console.WriteLine("Game server connected");
        Stop.WaitOne();
        if (File.Exists(Path.Combine(Folder, "slow"))) { Thread.Sleep(45000); }
        File.WriteAllText(Path.Combine(Folder, "saved.txt"), "World saved");
        return 0;
    }
}
'@
        function New-StandIn([int]$Id, [string]$Name) {
            $files = "$Work\servers\$Id\serverfiles"
            Copy-Item "$Work\stand-in.exe" "$files\valheim_server.exe"
            return @{
                Id = $Id; Name = $Name; Files = $files; Log = "$files\server.log"
                Ready = { (Read-Shared "$files\server.log") -match 'connected' }.GetNewClosure()
                Tail = { }
                Saved = { param($since) (Get-Item "$files\saved.txt" -ErrorAction SilentlyContinue).LastWriteTime -ge $since }.GetNewClosure()
            }
        }
        $night = New-StandIn 1 'Night shift'; $side = New-StandIn 2 'Side server'

        # Takes the place of SteamCMD: has nothing to do, or hangs
        $steam = "$Work\bin\steamcmd"; New-Item -ItemType Directory -Force $steam | Out-Null
        Add-Type -OutputType ConsoleApplication -OutputAssembly "$steam\steamcmd.exe" -TypeDefinition @'
public static class SteamStandIn {
    public static int Main() {
        System.Console.WriteLine("Connecting anonymously to Steam Public...OK");
        if (System.IO.File.Exists(System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "hang"))) { System.Threading.Thread.Sleep(-1); }
        System.Console.WriteLine("Success! App '896660' fully installed.");
        return 0;
    }
}
'@
        function Since([int]$From) { return (Wgsm-Log).Substring($From) }
        function Run-Of([int]$Id) { return Read-Shared "$Work\servers\$Id\cache\run.json" | ConvertFrom-Json }
        function End-Wgsm { Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null }
        # What a WindowsGSM that hangs is waiting for
        function Stacks {
            try {
                if (-not (Test-Path "$Work\tools\dotnet-stack.exe")) { dotnet tool install dotnet-stack --tool-path "$Work\tools" | Out-Host }
                $p = Start-Process "$Work\tools\dotnet-stack.exe" "report -p $($script:Wgsm.Id)" -PassThru -NoNewWindow -RedirectStandardOutput "$Out\stacks.txt"
                if (-not $p.WaitForExit(60000)) { Stop-Process -Id $p.Id -Force }
                Get-Content "$Out\stacks.txt" | Select-Object -First 150 | Out-Host
            } catch { Write-Host "No stacks: $_" }
        }
        function End-Server([int]$Id) { $p = Server-Process $Id; Stop-Process -Id $p.ProcessId -Force; Wait-Until { -not (Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue) } 15 | Out-Null }
        function End-Steam { Remove-Item "$steam\hang" -ErrorAction SilentlyContinue; Get-CimInstance Win32_Process -Filter "Name='steamcmd.exe'" | Where-Object { $_.ExecutablePath -like "$steam\*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force } }
        # Opens it again and gives it the time it takes to start what it wants to
        function Reopen { $script:From = (Wgsm-Log).Length; Start-Wgsm; Start-Sleep 12; $script:Text = Since $script:From; Write-Host $script:Text }
        function Off([hashtable]$S) { return -not (Server-Process $S.Id) -and (Row-Has $S.Name 'Stopped') }
        function On([hashtable]$S) { return (Server-Process $S.Id) -and (Row-Has $S.Name 'Started') }
        function Stop-Both { foreach ($s in $night, $side) { if (Server-Process $s.Id) { Stop-Server $s 'stop' } } }

        Start-Wgsm
        Step 'The servers end while WindowsGSM is away' {
            if (-not (Server-Process 1)) { Start-Server $night }
            Start-Server $side
            $run = Run-Of 2
            Report ($run.wanted -and $run.pid -eq (Server-Process 2).ProcessId -and $run.state -eq 'started') "run.json says that it should run: $($run | ConvertTo-Json -Compress)"
            Report ([bool]$run.session) "WindowsGSM knows when somebody signed in to Windows: $($run.session)"
            End-Wgsm; End-Server 1; End-Server 2
            Reopen
            Report ($script:Text -match '\[#1\] Action: Start \| Auto start' -and (On $night)) 'The one with Auto start is started again'
            Report ($script:Text -match '\[#2\] Action: Start \| Ended while WindowsGSM was closed' -and (On $side)) 'The one with "Restart after a crash" as well'
            Report ((Run-Of 2).session -eq $run.session) 'It is still the same sign-in'
        }
        Step 'Stopped servers stay off' {
            Stop-Both
            End-Wgsm; Reopen
            Report ($script:Text -notmatch 'Action: Start' -and (Off $night) -and (Off $side)) 'Both stay off'
            Report ($script:Text -match '\[#1\] \[NOTICE\] Auto start leaves the server off') 'The log says why'
            Shot 'reopen-stays-off'
        }
        Step 'Somebody signed in to Windows again' {
            End-Wgsm
            foreach ($id in 1, 2) { $file = "$Work\servers\$id\cache\run.json"; [IO.File]::WriteAllText($file, ([IO.File]::ReadAllText($file) -replace '("session": )("[^"]*"|null)', '$1"2026-01-01T00:00:00Z"')) }
            Reopen
            Report ((On $night) -and (Off $side)) 'Then Auto start starts its server as always'
        }
        Step 'WindowsGSM is closed with its X' {
            # More than once: two servers that end at the same time made it hang, but not always
            foreach ($round in 1..4) {
                foreach ($s in $night, $side) { if (-not (Server-Process $s.Id)) { Start-Server $s } }
                [Windows]::PostMessage([IntPtr]$script:Window.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
                Answer $true
                $closed = $script:Wgsm.WaitForExit(90000)
                if (-not $closed) { Stacks; End-Wgsm }
                Report ($closed -and -not (Server-Process 1) -and -not (Server-Process 2)) "It stops both servers first, round $round"
                Reopen
                Report ((On $night) -and (Off $side)) 'The one with Auto start comes back, the other one stays off'
            }
        }
        Step 'Ended in the middle of a start' {
            Stop-Both; Set-Setting 1 'updateonstart' '1'; Set-Content "$steam\hang" ''
            Select-Server $night.Name; Click 'button_Start'
            $busy = Wait-Until { (Row-Has $night.Name 'Updating') -and (Run-Of 1).operation -eq 'update' } 60
            End-Wgsm; End-Steam; Reopen
            Report ($busy -and $script:Text -match '\[#1\] Action: Start \| Auto start' -and $script:Text -match '\[#1\] Server: Updated' -and (On $night)) 'The start begins again, with its update'
            Set-Setting 1 'updateonstart' '0'
        }
        Step 'Ended in the middle of an update' {
            Stop-Both; Set-Content "$steam\hang" ''
            Select-Server $side.Name; Click-Menu 'Actions' 'Update' 'Update'; Answer $true
            $busy = Wait-Until { (Run-Of 2).operation -eq 'update' } 60
            End-Wgsm; End-Steam; Reopen
            Report ($busy -and (Off $side) -and (Run-Of 2).updateAgain) 'The server was off and stays off, the update is remembered'
            $from = (Wgsm-Log).Length
            Start-Server $side
            Write-Host (Since $from)
            Report ((Since $from) -match '\[#2\] Action: Update \| The last one was interrupted' -and -not (Run-Of 2).updateAgain) 'The next start does the update first'
            Stop-Server $side 'stop for an update'; $from = (Wgsm-Log).Length
            Select-Server $side.Name; Click-Menu 'Actions' 'Update' 'Update'; Answer $true
            Report ([bool](Wait-Log 2 'Server: Updated' $from 60)) 'An update that nobody cuts off goes through'
            Start-Server $side
        }
        Step 'Ended in the middle of a stop' {
            # Both switches would bring the server back
            Set-Setting 2 'autostart' '1'; Restart-WgsmOnly
            Set-Content "$($side.Files)\slow" ''
            Select-Server $side.Name; $process = Server-Process 2; Click 'button_Stop'
            $busy = Wait-Until { Row-Has $side.Name 'Stopping' } 20
            Start-Sleep 2; End-Wgsm; Reopen
            Report ($busy -and $script:Text -match '\[#2\] \[NOTICE\] The server was being stopped when WindowsGSM ended') 'It is taken over, and the log says that it was being stopped'
            $gone = Wait-Until { -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue) } 60
            Start-Sleep 15; Write-Host (Since $script:From)
            Report ($gone -and (Off $side) -and (Since $script:From) -notmatch '\[#2\] Action: Start') 'Once it has saved it stays off'
            Remove-Item "$($side.Files)\slow"; Set-Setting 2 'autostart' '0'
        }
        # Without Restart after a crash, so only the cut off restart can bring it back.
        # Whoever closes WindowsGSM wants the servers off, then only Auto start does.
        foreach ($case in @{ What = 'a restart'; Status = 'Restarting'; Auto = '0'; Back = $true }, @{ What = 'its own closing'; Status = 'Stopping'; Auto = '0'; Back = $false },
            @{ What = 'its own closing, with Auto start'; Status = 'Stopping'; Auto = '1'; Back = $true }) {
            Step "Ended in the middle of $($case.What)" {
                Set-Setting 2 'autorestart' '0'; Set-Setting 2 'autostart' $case.Auto; Restart-WgsmOnly
                foreach ($ended in $false, $true) {
                    if (-not (Server-Process 2)) { Start-Server $side }
                    Set-Content "$($side.Files)\slow" ''
                    Select-Server $side.Name; $process = Server-Process 2
                    if ($case.Status -eq 'Restarting') { Click 'button_Restart' }
                    else { [Windows]::PostMessage([IntPtr]$script:Window.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null; Answer $true }
                    $busy = Wait-Until { (Row-Has $side.Name $case.Status) -and (Run-Of 2).comesBack } 20
                    Start-Sleep 2; End-Wgsm
                    if ($ended) { Wait-Until { -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue) } 60 | Out-Null }
                    Remove-Item "$($side.Files)\slow"
                    Reopen
                    $says = if ($case.Back) { 'The server was going down for a restart' } else { 'The server was being stopped when WindowsGSM ended' }
                    if (-not $ended) { Report ($busy -and $script:Text -match "\[#2\] \[NOTICE\] $says") 'It is taken over, and the log says what comes next' }
                    if (-not $case.Back) {
                        $gone = Wait-Until { -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue) } 60
                        Start-Sleep 15; Write-Host (Since $script:From)
                        Report ($busy -and $gone -and (Off $side) -and -not (Run-Of 2).wanted -and (Since $script:From) -notmatch '\[#2\] Action: Start|\[#2\] Server: Crashed') "It stays off$(if ($ended) { ', also if it was down before WindowsGSM was back' })"
                        continue
                    }
                    $back = Wait-Until { (Server-Process 2) -and (Server-Process 2).ProcessId -ne $process.ProcessId -and (Row-Has $side.Name 'Started') } 90
                    Write-Host (Since $script:From)
                    Report ($busy -and $back -and -not (Run-Of 2).comesBack -and (Since $script:From) -notmatch 'Crashed') "It comes up again$(if ($ended) { ', also if it was down before WindowsGSM was back' })"
                }
                Set-Setting 2 'autorestart' '1'; Set-Setting 2 'autostart' '0'; Restart-WgsmOnly
            }
        }
        Step 'Ended in the middle of a backup' {
            Stop-Both
            $data = New-Object byte[] 104857600; (New-Object Random 1).NextBytes($data)
            foreach ($i in 1..12) { [IO.File]::WriteAllBytes("$($night.Files)\big$i.bin", $data) }
            Set-Content "$($night.Files)\marker.txt" 'before'
            Select-Server $night.Name; Click 'button_Backup'; Answer $true
            $busy = Wait-Until { Get-ChildItem "$Work\backups\1" -Filter '*.part' -ErrorAction SilentlyContinue } 30
            End-Wgsm; Reopen
            Report ($busy -and -not (Get-ChildItem "$Work\backups\1" -Filter '*.zip') -and (Off $night)) 'Half a backup does not count as one'
            $from = (Wgsm-Log).Length
            Select-Server $night.Name; Click 'button_Backup'; Answer $true
            $done = Wait-Log 1 'Server: Backed up' $from 300
            Report ($done -and @(Get-ChildItem "$Work\backups\1" -Filter '*.zip').Count -eq 1 -and -not (Get-ChildItem "$Work\backups\1" -Filter '*.part')) 'The next one works and clears the half one away'
        }
        Step 'Ended in the middle of a restore' {
            Set-Content "$($night.Files)\marker.txt" 'after'
            $note = "$Work\configs\restore-1.txt"
            Select-Server $night.Name; Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Click 'button_RestoreBackup'; Answer $true
            # Only takes a second or two
            $end = (Get-Date).AddSeconds(30)
            while (-not [IO.File]::Exists($note) -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 5 }
            $busy = [IO.File]::Exists($note)
            Start-Sleep -Milliseconds 150; End-Wgsm
            Write-Host "Left: $(Get-Content $note -ErrorAction SilentlyContinue) | $((Get-ChildItem "$Work\servers\1" | ForEach-Object Name) -join ', ')"
            # As if it had been running before, so only the restore speaks against it
            $file = "$Work\servers\1\cache\run.json"
            if (Test-Path $file) { [IO.File]::WriteAllText($file, ([IO.File]::ReadAllText($file) -replace '"wanted": false', '"wanted": true')) }
            Reopen
            Report ($busy -and (Test-Path $note) -and $script:Text -match '\[#1\] \[(NOTICE|ERROR)\] The restore of .* was interrupted' -and -not (Server-Process 1)) 'Auto start leaves it off, and the log says why'
            $from = (Wgsm-Log).Length
            Select-Server $night.Name; Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Click 'button_RestoreBackup'; Answer $true
            $done = Wait-Log 1 'Server: (Restored|Fail)' $from 300
            Write-Host (Since $from); Write-Host "After it: $((Get-ChildItem "$Work\servers\1" | ForEach-Object Name) -join ', ')"
            Report ($done -and (Get-Content "$($night.Files)\marker.txt") -eq 'before' -and -not (Test-Path $note)) 'Another restore puts everything right'
            Remove-Item "$($night.Files)\big*.bin"
            Start-Server $night
        }
        Step 'run.json is broken' {
            End-Wgsm; End-Server 1
            foreach ($id in 1, 2) { Set-Content "$Work\servers\$id\cache\run.json" '{ "version": 1, "wan' }
            Reopen
            Report ((On $night) -and (Off $side) -and (Run-Of 1).wanted) 'Then it goes by Auto start like before, and writes a new one'
        }
        Step 'The drive is full' {
            # A small drive of its own. FAT has no room for a file inside its list, NTFS would have.
            $disk = "$Work\small.vhd"
            Set-Content "$Work\disk.txt" "create vdisk file=`"$disk`" maximum=20 type=fixed", "select vdisk file=`"$disk`"", 'attach vdisk', 'create partition primary', 'format fs=fat quick', 'assign letter=V'
            diskpart /s "$Work\disk.txt" | Select-Object -Last 3 | Write-Host
            Start-Sleep 3; New-Item -ItemType Directory 'V:\cache' | Out-Null
            End-Wgsm
            Copy-Item "$Work\servers\2\cache\*" 'V:\cache' -Recurse; Rename-Item "$Work\servers\2\cache" 'cache-before'
            cmd /c mklink /J "$Work\servers\2\cache" 'V:\cache' | Out-Null
            Reopen
            $fill = [IO.File]::Create('V:\fill.bin'); $block = New-Object byte[] 4096
            foreach ($size in 4096, 1) { try { while ($true) { $fill.Write($block, 0, $size); $fill.Flush() } } catch { } }
            try { $fill.Dispose() } catch { }
            Write-Host "Free: $((Get-PSDrive V).Free)"
            $from = (Wgsm-Log).Length
            Start-Server $side
            Start-Sleep 5; Write-Host (Since $from)
            Report ((On $side) -and ([regex]::Matches((Since $from), 'couldn''t write down what this server is doing')).Count -eq 1) 'The server starts anyway, and the log says it once'
            Remove-Item 'V:\fill.bin' -Force
            Stop-Server $side 'stop with room again'
            Report (-not (Run-Of 2).wanted -and (Run-Of 2).state -eq 'stopped') 'With room again run.json is right again'
            End-Wgsm
            cmd /c rmdir "$Work\servers\2\cache"; Rename-Item "$Work\servers\2\cache-before" 'cache'
            Set-Content "$Work\disk.txt" "select vdisk file=`"$disk`"", 'detach vdisk'; diskpart /s "$Work\disk.txt" | Out-Null
            Start-Wgsm
        }
        Step 'Version 1.26.0.1 and back' {
            foreach ($s in $night, $side) { if (-not (Server-Process $s.Id)) { Start-Server $s } }
            $one = (Server-Process 1).ProcessId; $two = (Server-Process 2).ProcessId
            Copy-Item "$Work\WindowsGSM.exe" "$Work\mine.exe"
            Use-Released '1.26.0.1' 'b051bd1044ac3cf77e9d9c1a5ce57d4edadea03bd68fe8b7804ee662e49efa01'
            Report ($script:Window.Current.Name -match '1\.26\.0\.1' -and (Row-Has $night.Name "$one") -and (Row-Has $side.Name "$two")) "1.26.0.1 takes over both servers: $($script:Window.Current.Name)"
            Stop-Server $night 'stop with 1.26.0.1'; Start-Server $night; Stop-Server $night 'stop with 1.26.0.1 again'
            End-Wgsm; Move-Item "$Work\mine.exe" "$Work\WindowsGSM.exe" -Force
            Reopen
            Report ((Server-Process 2).ProcessId -eq $two -and (Row-Has $side.Name "$two") -and $script:Text -notmatch '\[#2\]') 'Back again: the server that ran through all of it is still the same'
            Report ($script:Text -match '\[#1\] Action: Start \| Auto start' -and (On $night)) 'What 1.26.0.1 did in between is not in run.json, so Auto start decides like before'
            Stop-Both
            End-Wgsm; Reopen
            Report ($script:Text -notmatch 'Action: Start') 'After that stopped servers stay off again'
        }
        Step 'The history' {
            $file = "$Work\logs\history\$(Get-Date -Format 'yyyy-MM-dd').jsonl"
            $lines = @((-join @(Get-ChildItem "$Work\logs\history" -Filter '*.jsonl' | Sort-Object Name | ForEach-Object { Read-Shared $_.FullName })) -split "`n" | Where-Object { $_ } | ForEach-Object { $_ | ConvertFrom-Json })
            Write-Host "$($lines.Count) lines"; $lines | Select-Object -Last 6 | ForEach-Object { Write-Host "  $($_ | ConvertTo-Json -Compress)" }
            foreach ($what in 'start', 'stop', 'update', 'backup', 'restore') { Report (@($lines | Where-Object { $_.what -eq $what -and $_.by -eq 'window' -and $_.result -eq 'done' }).Count -gt 0) "It has a line for: $what" }
            Report (@($lines | Where-Object { $_.what -eq 'start' -and $_.by -eq 'auto start' }).Count -gt 0) 'And for what Auto start did'
            # A user without any rights here
            $word = "Wg1!$([guid]::NewGuid().ToString('N').Substring(0, 20))"
            New-LocalUser 'wgsm-guest' -Password (ConvertTo-SecureString $word -AsPlainText -Force) | Out-Null
            Add-LocalGroupMember -Group 'Users' -Member 'wgsm-guest'
            $who = New-Object Management.Automation.PSCredential '.\wgsm-guest', (ConvertTo-SecureString $word -AsPlainText -Force)
            function Can-Read([string]$Path) {
                $p = Start-Process 'cmd.exe' "/c type ""$Path"" >nul 2>nul" -Credential $who -WorkingDirectory 'C:\Windows' -PassThru -Wait -WindowStyle Hidden
                return $p.ExitCode -eq 0
            }
            Report (Can-Read 'C:\Windows\win.ini') 'Another Windows user can open a normal file'
            Report (-not (Can-Read $file)) 'But not the history'
            Remove-LocalUser 'wgsm-guest'
        }
    }

    # What only Steam and Oracle can answer. The Steam account is made up.
    'Downloads' {
        $steam = "$Work\bin\steamcmd"
        New-Server 1 'DayZ Dedicated Server' 'DayZ login' 2302 27016 'dayzOffline.chernarusplus'
        New-Item -ItemType Directory -Force $steam | Out-Null
        $word = "Wrong-$([guid]::NewGuid().ToString('N'))"; $account = "wgsm$([guid]::NewGuid().ToString('N').Substring(0, 16))"
        Set-Content "$steam\userData.txt" "steamUser=""$account""", "steamPass=""$word"""
        Start-Wgsm
        Step 'The password is not on the command line' {
            $seen = [hashtable]::Synchronized(@{ Lines = @(); Files = @(); Stop = $false })
            $shell = [powershell]::Create()
            $shell.AddScript({
                param($seen, $steam)
                while (-not $seen.Stop) {
                    foreach ($p in Get-CimInstance Win32_Process -Filter "Name='steamcmd.exe'") { if ($p.CommandLine -and $seen.Lines -notcontains $p.CommandLine) { $seen.Lines += $p.CommandLine } }
                    foreach ($f in Get-ChildItem "$steam\login" -Filter '*.txt' -ErrorAction SilentlyContinue) { if ($seen.Files -notcontains $f.Name) { $seen.Files += $f.Name } }
                    Start-Sleep -Milliseconds 100
                }
            }).AddArgument($seen).AddArgument($steam) | Out-Null
            $job = $shell.BeginInvoke()
            $from = (Wgsm-Log).Length
            Select-Server 'DayZ login'; Click-Menu 'Actions' 'Update' 'Update'; Answer $true
            $done = Wait-Log 1 'Server: (Updated|Failed)' $from 600
            Start-Sleep 2; $seen.Stop = $true; $shell.EndInvoke($job); $shell.Dispose()
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            $lines = @($seen.Lines | ForEach-Object { $_ -replace [regex]::Escape($word), 'PASSWORD' -replace $account, 'NAME' }); $lines | ForEach-Object { Write-Host "  $_" }
            Report (@($lines -match '\+runscript').Count -gt 0 -and @($lines -cmatch 'PASSWORD').Count -eq 0) "SteamCMD gets a file and no password ($($lines.Count) command lines, $($seen.Files.Count) files seen)"
            Report ($done -and $text -match "SteamCMD couldn't log in \((Invalid Password|Rate Limit Exceeded|Account Not Found)\)") 'Steam got the name and the password and says no'
            Report (-not (Get-ChildItem "$steam\login" -ErrorAction SilentlyContinue)) 'The file is gone'
            Report ($text -notmatch [regex]::Escape($word)) 'The log does not have it either'
        }
        Step 'A login from a file goes on like one on the command line' {
            # Anonymous, so it can go through. With an umlaut and a space in the path, and once relative to SteamCMD.
            $folder = "$Work\Spiele f$([char]0xFC)r alle"; New-Item -ItemType Directory -Force $folder, "$steam\login" | Out-Null
            foreach ($file in "$folder\login.txt", "$steam\login\test.txt") { [IO.File]::WriteAllText($file, "login anonymous`r`n") }
            foreach ($case in @{ Name = 'full path'; File = "$steam\login\test.txt" }, @{ Name = 'umlaut and space'; File = "$folder\login.txt" }, @{ Name = 'relative'; File = 'login\test.txt' }) {
                $target = "$Work\redist-$($case.Name -replace '\W+', '-')"
                $said = "$Out\steam-$($case.Name -replace '\W+', '-').txt"
                $p = Start-Process "$steam\steamcmd.exe" "+force_install_dir ""$target"" +runscript ""$($case.File)"" +app_update 1007 validate +quit -overrideminos" -WorkingDirectory $steam -PassThru -WindowStyle Hidden -RedirectStandardOutput $said
                if (-not $p.WaitForExit(240000)) { Stop-Process -Id $p.Id -Force }
                $text = Read-Shared $said
                ($text -split "`n" | Where-Object { $_ -match 'login|runscript|anonym|Success|ERROR|Script|FAILED|No subscription' }) | Select-Object -Last 8 | ForEach-Object { Write-Host "  $($_.Trim())" }
                Report ($text -match "Success! App '1007'") "SteamCMD logs in from a file and installs what comes after it ($($case.Name))"
            }
            Remove-Item "$steam\login\test.txt"
        }
        Step 'A fresh SteamCMD still finds the login after updating itself' {
            $fresh = "$Work\fresh"; New-Item -ItemType Directory -Force $fresh | Out-Null
            Invoke-WebRequest 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile "$fresh\steamcmd.zip" -UseBasicParsing
            Expand-Archive "$fresh\steamcmd.zip" $fresh -Force
            [IO.File]::WriteAllText("$fresh\login.txt", "login anonymous`r`n")
            $info = New-Object Diagnostics.ProcessStartInfo "$fresh\steamcmd.exe", "+runscript ""$fresh\login.txt"" +quit -overrideminos"
            $info.WorkingDirectory = $fresh; $info.UseShellExecute = $false; $info.CreateNoWindow = $true; $info.RedirectStandardOutput = $true
            $p = [Diagnostics.Process]::Start($info)
            $all = @(); $ended = $null; $login = $null; $until = (Get-Date).AddMinutes(5); $next = $p.StandardOutput.ReadLineAsync()
            while ((Get-Date) -lt $until) {
                if (-not $ended -and $p.HasExited) { $ended = $p.ExitTime }
                if (-not $next.Wait(100)) { continue }
                if ($null -eq $next.Result) { break }
                $all += $next.Result
                if (-not $login -and $next.Result -match 'anonymous') { $login = Get-Date }
                $next = $p.StandardOutput.ReadLineAsync()
            }
            $all | Where-Object { $_ -match 'Update complete|Verifying|anonym|user info|runscript|ERROR|FAILED' } | ForEach-Object { Write-Host "  $($_.Trim())" }
            # WindowsGSM keeps the file for one more minute after the first process
            $gap = if ($ended -and $login -and $login -gt $ended) { ($login - $ended).TotalSeconds } else { 0 }
            Write-Host "  First process ended: $(if ($ended) { $ended.ToString('HH:mm:ss.f') } else { 'no' }), login: $(if ($login) { $login.ToString('HH:mm:ss.f') } else { 'no' })"
            Report (@($all -match 'Update complete').Count -gt 0) 'It updated itself first'
            Report (($all -join "`n") -match 'user info\s*\.+\s*OK' -and $gap -lt 50) "Then it logged in from the file ($([int]$gap) s after the end of the first process)"
            Get-CimInstance Win32_Process -Filter "Name='steamcmd.exe'" | Where-Object { $_.ExecutablePath -like "$fresh\*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
        }
        Step 'The Java installer is signed by Oracle' {
            $source = Get-Content "$PSScriptRoot\..\..\WindowsGSM\Functions\JavaHelper.cs" -Raw
            $url = [regex]::Match($source, 'JreDownloadLink = "([^"]+)"').Groups[1].Value
            Invoke-WebRequest $url -OutFile "$Work\java.exe" -UseBasicParsing
            $signed = Get-AuthenticodeSignature "$Work\java.exe"
            Write-Host "$url | $([int]((Get-Item "$Work\java.exe").Length / 1MB)) MB | $($signed.Status) | $($signed.SignerCertificate.Subject)"
            Push-Location "$PSScriptRoot\..\Helpers"
            dotnet run -c Release -- signature "$Work\java.exe" 'Oracle America, Inc.' | Out-Host
            $code = $LASTEXITCODE; Pop-Location
            Report ($code -eq 0) 'WindowsGSM accepts it'
        }
        Step 'The config templates are there' {
            $source = Get-Content "$PSScriptRoot\..\..\WindowsGSM\Functions\Github.cs" -Raw
            $fixed = [regex]::Match($source, 'TemplateSource = "([^"]+)"').Groups[1].Value
            $file = "Garry's Mod Dedicated Server/server.cfg"
            $text = foreach ($from in $fixed, ($fixed -replace '/raw/.+$', '/raw/master')) { try { (Invoke-WebRequest "$from/$file" -UseBasicParsing).Content } catch { Write-Host "  $from | $_"; '' } }
            Write-Host "  $fixed | $($text[0].Length) characters | same as the newest: $($text[0] -eq $text[1])"
            Report ($text[0].Length -gt 0) 'The fixed state has them'
        }
    }

    # DayZ itself needs a Steam account, which these machines don't have. A stand-in takes its place: it writes a log
    # the way DayZ does and ends with exit code -1, with or without the last line of a finished shutdown.
    'DayZ' {
        New-Server 1 'DayZ Dedicated Server' 'DayZ stand-in' 2302 27016 'dayzOffline.chernarusplus' '-config=serverDZ.cfg -profiles=config'
        $files = "$Work\servers\1\serverfiles"
        New-Item -ItemType Directory -Force "$files\mpmissions\dayzOffline.chernarusplus" | Out-Null
        Add-Type -OutputType ConsoleApplication -OutputAssembly "$files\DayZServer_x64.exe" -TypeDefinition @'
using System; using System.IO; using System.Threading;
public static class StandIn {
    public static int Main(string[] args) {
        string profiles = null;
        foreach (string a in args) { if (a.StartsWith("-profiles=")) { profiles = a.Substring(10).Trim('"'); } }
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        profiles = Path.Combine(folder, profiles ?? "profile");
        Directory.CreateDirectory(profiles);
        // The stop button. With the file "stop-hard" it goes down without finishing its shutdown, same exit code.
        Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) {
            e.Cancel = true;
            File.WriteAllText(Path.Combine(folder, File.Exists(Path.Combine(folder, "stop-hard")) ? "end-crash" : "end-clean"), "");
        };
        // With this file in the folder the run writes no log at all, like a server that hangs before its first line
        string silent = Path.Combine(folder, "no-log");
        string log = File.Exists(silent) ? Path.Combine(folder, "unused.txt") : Path.Combine(profiles, "DayZServer_x64_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".RPT");
        if (File.Exists(silent)) { File.Delete(silent); }
        File.AppendAllText(log, " 0:00:01.000  ENGINE       : Stand-in for a DayZ server\r\n 0:00:02.000  SCRIPT       : Mission read.\r\n");
        while (true) {
            if (File.Exists(Path.Combine(folder, "end-hang"))) { Thread.Sleep(200); continue; }
            string clean = Path.Combine(folder, "end-clean"), crash = Path.Combine(folder, "end-crash"), say = Path.Combine(folder, "say");
            if (File.Exists(say)) { File.AppendAllText(log, File.ReadAllText(say)); File.Delete(say); }
            if (File.Exists(clean)) {
                File.Delete(clean);
                File.AppendAllText(log, " 0:00:09.550  SCRIPT       : ~DayZGame()\r\n 0:00:16.417  ENGINE       : Game destroyed.\r\n 0:00:18.495  --- Termination successfully completed ---\r\n");
                return -1;
            }
            if (File.Exists(crash)) {
                File.Delete(crash);
                File.AppendAllText(log, "Fault address:  00000000 00:00000000 Unknown module\r\n=======================================================\r\nnote: Minidump has been generated into the file stand-in.mdmp\r\n");
                return -1;
            }
            Thread.Sleep(200);
        }
    }
}
'@
        $s = @{ Id = 1; Name = 'DayZ stand-in'; Ready = { [bool](Get-ChildItem "$files\config" -Filter 'DayZServer_x64_*.RPT' -ErrorAction SilentlyContinue) }.GetNewClosure() }
        # Moved there when it's written, the stand-in deletes it right away
        function End-Server([string]$How) { Set-Content "$files\end.new" ''; Move-Item "$files\end.new" "$files\end-$How" }
        function Since([int]$From) { return (Wgsm-Log).Substring($From) }

        function Say-Lines([string[]]$Lines) {
            [IO.File]::WriteAllText("$files\say.new", ($Lines -join "`r`n") + "`r`n")
            Move-Item "$files\say.new" "$files\say"
            Wait-Until { -not (Test-Path "$files\say") } 10 | Out-Null
            Start-Sleep 2
        }
        function Choose([string]$Id) { (Find $Id).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 900 }
        function Chosen([string]$Id) { return (Find $Id).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected }
        function Shown { return @((Console-Text) -split "`r?`n" | Where-Object { $_.Trim() }) }
        function Count-Of([string]$Id) { return (Find $Id).Current.Name }

        Start-Wgsm
        # The lines have the shape of a real log, the names are made up
        Step 'Debug lines and the numbers' {
            Start-Server $s; Select-Server $s.Name
            Say-Lines (1..40 | ForEach-Object { " 0:00:03.1$($_ % 10)  PHYSICS      : Initializing ragdoll NONE" })
            $talk = @(
                ' 0:00:04.001  NETWORK      : Server: Player dpid=1 id=2 name=Alex added at playerIndex=0',
                ' 0:00:04.002 Player "Alex" (steamID=1) is connected',
                " 0:00:04.003 Warning Message: No entry 'bin\config.bin/CfgVehicles/Example.EnfAnimSys'.",
                ' 0:00:04.003 Warning Message: Trying to access error value.',
                ' 0:00:04.004 Warning: No components in dz\example\door.p3d:geometry',
                ' 0:00:04.005 !!! Wrong inventory shape="example.p3d", proxyType="Example", curr_slot=1, props_size=1',
                ' 0:00:04.006 [CE] :: WARNING :: Preset (cargo) with name ''example'' was not found.',
                ' 0:00:04.007  SCRIPT    (E): NULL pointer to instance in the example mod',
                ' 0:00:04.008 [CE][Hive] :: Init sequence finished.')
            foreach ($i in 1..6) { $talk += ' 0:00:05.001  NETWORK      : Simulate networked players', ' 0:00:05.002  PLAYER       : Player Simulation entity SurvivorM_Example:1', ' 0:00:05.003 [CE][Links] found 10 total links between groups, of 56' }
            $talk += ' 0:00:06.001 Cannot open object dz\example\missing.p3d', ' 0:00:06.002 Saved 1 players ...'
            Say-Lines $talk
            $quiet = @(Shown); Shot 'show-21-debug-hidden'
            $noise = 'Stand-in|ragdoll|Simulat|Links|No entry|error value|No components|inventory shape'
            Report ($quiet.Count -ge 7 -and @($quiet -match $noise).Count -eq 0) "Picture 21: debug lines are hidden from the start ($($quiet.Count) lines left)"
            $errors = Count-Of 'textBlock_ConsoleErrors'; $warnings = Count-Of 'textBlock_ConsoleWarnings'
            Report ($errors -eq '2' -and $warnings -eq '1') "Only the real ones are counted: $errors errors, $warnings warning"

            Click 'button_ConsoleDebug'; Start-Sleep 1
            $all = @(Shown); Shot 'show-22-debug-shown'
            Report (@($all -match $noise).Count -ge 60 -and @($all -match 'Alex').Count -eq 2 -and (Get-Setting 1 'consoledebug') -eq '1') "Picture 22: one click shows them among the others ($($all.Count) lines)"
            Click 'button_ConsoleDebug'; Start-Sleep 1
            Report (@(Shown).Count -eq $quiet.Count -and (Get-Setting 1 'consoledebug') -eq '0') 'Another click hides them again'
            Choose 'filter_ConsoleDebug'; $shown = @(Shown); Shot 'show-23-debug-only'
            Report ($shown.Count -ge 60 -and @($shown -notmatch $noise).Count -eq 0) "Picture 23: the filter Debug shows only them ($($shown.Count) lines)"

            Choose 'filter_ConsoleAll'
            Click 'button_ResetErrors'; Start-Sleep -Milliseconds 500
            Report ((Count-Of 'textBlock_ConsoleErrors') -eq '' -and (Count-Of 'textBlock_ConsoleWarnings') -eq '1' -and -not (Find 'button_ResetErrors') -and (Chosen 'filter_ConsoleAll') -and @(Shown).Count -eq $quiet.Count) 'The cross sets the number of errors back, the lines, the warnings and the filter stay as they are'
            Shot 'show-24-count-reset'
            (Find 'button_ResetWarnings').SetFocus(); [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Milliseconds 700
            $focus = [System.Windows.Automation.AutomationElement]::FocusedElement.Current.AutomationId
            Report ((Count-Of 'textBlock_ConsoleWarnings') -eq '' -and $focus -eq 'filter_ConsoleWarnings' -and (Chosen 'filter_ConsoleAll')) "The same from the keyboard, which goes on at the filter (now at '$focus')"
            Choose 'filter_ConsoleErrors'
            Report (@(Shown).Count -eq 2) 'The errors themselves are still there'
            Choose 'filter_ConsoleAll'
            Say-Lines ' 0:00:07.001  SCRIPT    (E): one more in the example mod'
            Report ((Count-Of 'textBlock_ConsoleErrors') -eq '1') 'The next error counts from 1'

            # The setting and the kinds after WindowsGSM is opened again, in the light theme
            Click 'button_ConsoleDebug'; Start-Sleep 1
            Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'False'
            Restart-WgsmOnly; Select-Server $s.Name
            $back = Wait-Until { (Console-Text) -match 'Simulate networked' } 20
            Start-Sleep 2; Shot 'show-25-debug-light'
            Report ([bool]$back -and (Find 'button_ConsoleDebug').Current.Name -eq 'Debug: on') 'Picture 25: after WindowsGSM is opened again debug is still on, light theme'
            Click 'button_ConsoleDebug'
            Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'True'
            End-Server 'crash'; Wait-Until { Row-Has $s.Name 'Crashed' } 30 | Out-Null
            Restart-WgsmOnly
        }
        # The crosses lie inside their tab and inside the search box, with every length of number, in both themes and in a narrow window
        Step 'The crosses are part of the tabs' {
            Add-Type 'using System; using System.Runtime.InteropServices; public static class TabMouse { [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, int data, UIntPtr extra); [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool paint); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int how); public static void To(double x, double y) { SetCursorPos((int)x, (int)y); mouse_event(1, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(400); } }'
            function Inside([string]$Cross, [string]$Around) {
                $c = Find $Cross; if (-not $c) { return $false }
                $in = $c.Current.BoundingRectangle; $out = (Find $Around).Current.BoundingRectangle
                return $in.Left -gt $out.Left -and $in.Right -lt $out.Right -and $in.Top -ge $out.Top -and $in.Bottom -le $out.Bottom
            }
            function Apart { # The number ends before its cross, and no tab lies on the next one
                $ok = $true
                foreach ($kind in 'Errors', 'Warnings') { $ok = $ok -and (Find "textBlock_Console$kind").Current.BoundingRectangle.Right -le (Find "button_Reset$kind").Current.BoundingRectangle.Left + 1 }
                $tabs = @('All', 'Errors', 'Warnings', 'Network', 'Players', 'Debug' | ForEach-Object { (Find "filter_Console$_").Current.BoundingRectangle })
                for ($i = 1; $i -lt $tabs.Count; $i++) { $ok = $ok -and ($tabs[$i].Left -ge $tabs[$i - 1].Right -or $tabs[$i].Top -ge $tabs[$i - 1].Bottom) }
                return $ok
            }
            function Strip([string]$Name) { # Only the row of tabs, three times as big
                $first = (Find 'filter_ConsoleAll').Current.BoundingRectangle; $last = (Find 'textbox_ConsoleSearch').Current.BoundingRectangle
                $width = [int]([Math]::Max($last.Right, (Find 'filter_ConsoleDebug').Current.BoundingRectangle.Right) - $first.Left + 60); $height = [int]($last.Bottom - $first.Top + 50)
                $small = New-Object System.Drawing.Bitmap $width, $height; $g = [System.Drawing.Graphics]::FromImage($small)
                $g.CopyFromScreen([int]$first.Left - 10, [int]$first.Top - 30, 0, 0, $small.Size); $g.Dispose()
                $big = New-Object System.Drawing.Bitmap ($width * 3), ($height * 3); $g = [System.Drawing.Graphics]::FromImage($big)
                $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'; $g.DrawImage($small, 0, 0, $width * 3, $height * 3); $g.Dispose(); $big.Save("$Out\$Name.png"); $big.Dispose(); $small.Dispose()
            }

            foreach ($dark in 'True', 'False') {
                $theme = if ($dark -eq 'True') { 'dark' } else { 'light' }
                Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme $dark
                Restart-WgsmOnly; Start-Server $s; Select-Server $s.Name
                $have = 0
                foreach ($count in 1, 12, 123) {
                    $new = @(); while ($have -lt $count) { $have++; $new += " 0:00:08.001  SCRIPT    (E): broken line $have", " 0:00:08.002  SCRIPT    (W): odd line $have" }
                    Say-Lines $new
                    Choose 'filter_ConsoleAll'; [TabMouse]::To(5, 5)
                    Report ((Count-Of 'textBlock_ConsoleErrors') -eq "$count" -and (Count-Of 'textBlock_ConsoleWarnings') -eq "$count" -and (Inside 'button_ResetErrors' 'filter_ConsoleErrors') -and (Inside 'button_ResetWarnings' 'filter_ConsoleWarnings') -and (Apart)) "${theme}: with the number $(Count-Of 'textBlock_ConsoleErrors') both crosses lie inside their tab"
                    Strip "tabs-$theme-$count"
                }

                Choose 'filter_ConsoleWarnings'; (Find 'filter_ConsoleWarnings').SetFocus(); Start-Sleep -Milliseconds 400; Strip "tabs-$theme-chosen"
                $cross = (Find 'button_ResetErrors').Current.BoundingRectangle
                [TabMouse]::To(($cross.Left + $cross.Right) / 2, ($cross.Top + $cross.Bottom) / 2); Strip "tabs-$theme-mouse-on-cross"
                (Find 'textbox_ConsoleSearch').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('a long word that does not fit into the box'); Start-Sleep 1
                Report (Inside 'button_ConsoleSearchClear' 'textbox_ConsoleSearch') "${theme}: the cross of the search lies inside the box"
                Strip "tabs-$theme-search"

                $handle = [IntPtr]$script:Window.Current.NativeWindowHandle
                [TabMouse]::ShowWindow($handle, 1) | Out-Null; [TabMouse]::MoveWindow($handle, 0, 0, 760, 900, $true) | Out-Null; Start-Sleep 2; [TabMouse]::To(1500, 950)
                Report ((Inside 'button_ResetErrors' 'filter_ConsoleErrors') -and (Inside 'button_ResetWarnings' 'filter_ConsoleWarnings') -and (Inside 'button_ConsoleSearchClear' 'textbox_ConsoleSearch') -and (Apart)) "${theme}: the same in a narrow window"
                Shot "tabs-$theme-narrow"
                Click 'button_ConsoleSearchClear'; Start-Sleep 1

                Click 'button_ResetErrors'; Start-Sleep 1
                Report (-not (Find 'button_ResetErrors') -and (Chosen 'filter_ConsoleWarnings')) "${theme}: a click on the cross resets the number and leaves the chosen tab alone"
                End-Server 'crash'; Wait-Until { Row-Has $s.Name 'Crashed' } 30 | Out-Null
            }
            Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'True'
            Restart-WgsmOnly
        }
        Step 'A finished shutdown is no crash' {
            Start-Server $s; Start-Sleep 65
            $from = (Wgsm-Log).Length
            End-Server 'clean'
            $done = Wait-Log 1 'Server: Closed on its own' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch 'Server: Crashed') 'A DayZ server that ends with exit code -1 after a finished shutdown is not called crashed'
            Report ($text -match '\[NOTICE\] The server shut itself down \(exit code -1\): its log ends with "Termination successfully completed"') 'The log says why: the exit code and the last line of the server log'
            Report (Row-Has $s.Name 'Stopped') 'The list shows Stopped'
        }
        # A server that is stopped by hand leaves with exit code -1 as well, the code of a killed process
        Step 'The stop button' {
            $forced = 'did not shut down normally|did not close within'
            Start-Server $s; Start-Sleep 5
            $from = (Wgsm-Log).Length; Select-Server $s.Name; Click 'button_Stop'
            $done = Wait-Log 1 'Server: Stopped' $from 40; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch $forced -and -not (Server-Process 1)) 'A finished shutdown is not called forced'
            Start-Server $s; Start-Sleep 5; Click 'button_Restart'
            $done = Wait-Log 1 'Server: Restarted' $from 60; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch $forced -and (Server-Process 1)) 'The same for a restart'
            # The log of the run before still ends with a finished shutdown
            Start-Sleep 5; Set-Content "$files\stop-hard" ''; $from = (Wgsm-Log).Length; Click 'button_Stop'
            $done = Wait-Log 1 'Server: Stopped' $from 40; $text = Since $from; Write-Host $text
            Remove-Item "$files\stop-hard"
            Report ([bool]$done -and $text -match 'did not shut down normally') 'Without a finished shutdown the log still says so'
            Start-Server $s; Start-Sleep 5; $process = Server-Process 1
            Set-Content "$files\end-hang" ''; $from = (Wgsm-Log).Length; Click 'button_Stop'; Start-Sleep 3
            Stop-Process -Id $process.ProcessId -Force
            $done = Wait-Log 1 'Server: Stopped' $from 40; $text = Since $from; Write-Host $text
            Remove-Item "$files\end-hang", "$files\end-clean" -ErrorAction SilentlyContinue
            Report ([bool]$done -and $text -match 'did not shut down normally') 'A server that somebody else ends during the stop is called forced'
        }
        Step 'A crash stays a crash' {
            Start-Server $s; Start-Sleep 65
            $from = (Wgsm-Log).Length
            End-Server 'crash'
            $done = Wait-Log 1 'Server: Crashed \| Exit code -1' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch 'Closed on its own') 'A DayZ server whose log ends with a crash report is called crashed, with the same exit code -1'
            Report (Row-Has $s.Name 'Crashed') 'The list shows Crashed'
        }
        Step 'A shutdown right after the start' {
            Start-Server $s
            $from = (Wgsm-Log).Length
            End-Server 'clean'
            $done = Wait-Log 1 'Server: Crashed \| Exit code -1' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch 'Closed on its own') 'In the first minute a finished shutdown still counts as a failed start'
        }
        Step 'A run without a log of its own' {
            # The run before ended with a finished shutdown, and its log is still the newest in the folder
            Set-Content "$files\no-log" ''
            Start-Server $s; Start-Sleep 65
            $from = (Wgsm-Log).Length
            End-Server 'clean'
            $done = Wait-Log 1 'Server: Crashed \| Exit code -1' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch 'Closed on its own') 'A run that wrote no log is not judged by the finished shutdown of the run before'
        }
        Step 'The log of another server in the same folder' {
            Start-Server $s; Start-Sleep 65
            [IO.File]::WriteAllText("$files\config\DayZServer_x64_other.RPT", " 0:00:18.495  --- Termination successfully completed ---`r`n")
            $from = (Wgsm-Log).Length
            End-Server 'crash'
            $done = Wait-Log 1 'Server: Crashed \| Exit code -1' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -notmatch 'Closed on its own') 'A newer log with a finished shutdown, written by something else, does not turn a crash into a shutdown'
        }
        Step 'Picked up by WindowsGSM' {
            Start-Server $s; Start-Sleep 5
            Restart-WgsmOnly
            $back = Wait-Until { Row-Has $s.Name 'Started' } 30
            Start-Sleep 65
            $from = (Wgsm-Log).Length
            End-Server 'clean'
            $done = Wait-Log 1 'Server: Closed on its own' $from 30
            Start-Sleep 3; $text = Since $from; Write-Host $text
            Report ([bool]$back -and [bool]$done -and $text -notmatch 'Server: Crashed') 'A DayZ server that WindowsGSM picked up while it ran is not called crashed after a finished shutdown'
        }
        Step 'Started again after a finished shutdown, and after a crash' {
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'autorestart' '1'; Start-Wgsm
            Start-Server $s; Start-Sleep 65
            $old = (Server-Process 1).ProcessId; $from = (Wgsm-Log).Length
            End-Server 'clean'
            $done = Wait-Log 1 'Server: Started \| Closed on its own' $from 120
            $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -match 'Server: Closed on its own' -and $text -notmatch 'Crashed|Restart after a crash') 'After a finished shutdown the server is started again, and the log names the shutdown and no crash'
            $new = Wait-Until { $p = Server-Process 1; if ($p -and $p.ProcessId -ne $old) { $p } } 60
            Report ([bool]$new -and (Row-Has $s.Name 'Started')) 'A new process runs and the list shows Started'
            Start-Sleep 65
            $from = (Wgsm-Log).Length
            End-Server 'crash'
            $done = Wait-Log 1 'Server: Started \| Restart after a crash' $from 120
            $text = Since $from; Write-Host $text
            Report ([bool]$done -and $text -match 'Server: Crashed \| Exit code -1' -and $text -notmatch 'Closed on its own') 'After a crash it is started again as before, and the log names the crash'
        }
    }

    # WindowsGSM updates itself while a real server runs. The workflow builds two versions for this, the second one is 99.0.0.0,
    # and both look for releases on this machine. In UpdateOld the first one is 1.26.0.1, from before run.json.
    { $_ -in 'Update', 'UpdateOld' } {
        $site = 'C:\wgsm-site'; New-Item -ItemType Directory -Force $site | Out-Null
        $web = Start-Job -ArgumentList $site {
            param($site)
            $server = New-Object Net.HttpListener; $server.Prefixes.Add('http://localhost:8099/'); $server.Start()
            while ($true) {
                $request = $server.GetContext(); $answer = $request.Response
                try {
                    $file = Join-Path $site $request.Request.Url.AbsolutePath.Trim('/')
                    if (-not (Test-Path $file)) { $answer.StatusCode = 404; $answer.Close(); continue }
                    $stream = [IO.File]::OpenRead($file); $answer.ContentLength64 = $stream.Length
                    $buffer = New-Object byte[] 4194304
                    while (($read = $stream.Read($buffer, 0, $buffer.Length)) -gt 0) {
                        $answer.OutputStream.Write($buffer, 0, $read)
                        if (Test-Path "$site\slow") { Start-Sleep -Milliseconds 700 }
                    }
                } catch { } finally { if ($stream) { $stream.Dispose() }; try { $answer.Close() } catch { } }
            }
        }
        $newer = Resolve-Path "$PSScriptRoot\..\..\publish-newer\WindowsGSM.exe"
        $mine = (Get-FileHash "$Work\WindowsGSM.exe").Hash; $version = (Get-Item "$Work\WindowsGSM.exe").VersionInfo.FileVersion

        function Publish([string]$File, [string]$Sum = '') {
            Copy-Item $File "$site\WindowsGSM.exe" -Force
            $hash = (Get-FileHash $File).Hash.ToLower()
            Set-Content "$site\sums.txt" "$(if ($Sum) { $Sum } else { $hash })  WindowsGSM.exe"
            $assets = @(
                @{ name = 'WindowsGSM-v99.0.0.0-SHA256SUMS.txt'; size = 80; browser_download_url = 'http://localhost:8099/sums.txt' }
                @{ name = 'WindowsGSM.exe'; size = (Get-Item $File).Length; browser_download_url = 'http://localhost:8099/WindowsGSM.exe' }
            )
            Set-Content "$site\latest" (@{ tag_name = 'v99.0.0.0'; html_url = 'https://example.org/'; assets = $assets } | ConvertTo-Json -Depth 4)
        }
        # A "new version" that goes wrong, with the right version number
        function Broken([string]$Name, [string]$Code) {
            Add-Type -OutputAssembly "$site\$Name.exe" -OutputType WindowsApplication "[assembly: System.Reflection.AssemblyFileVersion(""99.0.0.0"")] class Broken { static int Main() { $Code } }"
            return "$site\$Name.exe"
        }
        function Bar { $t = Find 'textBlock_AppUpdate'; if ($t -and -not $t.Current.IsOffscreen) { $t.Current.Name } else { '' } }
        function Wait-Bar([string]$Text, [int]$Seconds = 60) { return Wait-Until { $b = Bar; if ($b -match $Text) { $b } } $Seconds }
        function Offer { Click-Menu 'Help' 'Check for updates'; if (-not (Wait-Bar '99\.0\.0\.0 is out')) { Shot 'no-offer'; throw "No offer, the bar says '$(Bar)'." } }
        function Leftovers { return (Get-ChildItem $Work -File | Where-Object { $_.Name -match '\.(new|part)$' }).Name -join ', ' }
        # The WindowsGSM that comes after this one. Returns the seconds without any.
        function Next-Wgsm([scriptblock]$InBetween, [int]$Seconds = 120) {
            $old = $script:Wgsm.Id
            if (-not $script:Wgsm.WaitForExit($Seconds * 1000)) { Shot 'does-not-close'; throw "WindowsGSM did not close. $(Bar)" }
            $watch = [Diagnostics.Stopwatch]::StartNew()
            if ($InBetween) { & $InBetween }
            $script:Window = $null
            $script:Window = Wait-Until {
                foreach ($p in Get-Process WindowsGSM* -ErrorAction SilentlyContinue) {
                    if ($p.Id -eq $old) { continue }
                    foreach ($w in $UIA::RootElement.FindAll($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition $UIA::ProcessIdProperty, $p.Id))) {
                        if ($w.Current.Name -like 'WindowsGSM Evolved*') { $script:Wgsm = $p; return $w }
                    }
                }
            } 240
            if (-not $script:Window) { Shot 'no-new-window'; Get-Content "$Work\update.json" -ErrorAction SilentlyContinue | Out-Host; throw 'No WindowsGSM came back.' }
            $gap = [int]$watch.Elapsed.TotalSeconds
            Wait-Until { Find 'button_Start' } 30 | Out-Null
            return $gap
        }
        function Same-Server([string]$When) {
            $now = Server-Process $Id
            Report ($now -and $now.ProcessId -eq $script:Running -and (Wait-Until { Row-Has 'PocketMine test' "$($script:Running)" } 20)) "${When}: the server ran on (process $($script:Running)) and is in the list"
        }

        # Who can read the token of the bot and the Steam login. The values are made up.
        New-Item -ItemType Directory -Force "$Work\configs\discordbot", "$Work\bin\steamcmd\config" | Out-Null
        $secrets = "$Work\configs\discordbot\token.txt", "$Work\bin\steamcmd\userData.txt", "$Work\bin\steamcmd\config\config.vdf"
        foreach ($file in $secrets) { Set-Content $file 'made-up' }
        Set-Content "$Work\configs\discordbot\prefix.txt" 'made-up!'
        Add-Type 'using System; using System.Runtime.InteropServices; public static class MenuClick { [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, int data, UIntPtr extra); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window); public static void At(double x, double y) { SetCursorPos((int)x, (int)y); System.Threading.Thread.Sleep(200); mouse_event(2, 0, 0, 0, UIntPtr.Zero); mouse_event(4, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(900); } }'
        function Open-Page([string]$Name) {
            [MenuClick]::SetForegroundWindow([IntPtr]$script:Window.Current.NativeWindowHandle) | Out-Null
            $list = Wait-Until { Find 'ButtonsListView' } 20
            if (-not $list) { throw 'The menu on the left is not there.' }
            $items = $list.FindAll($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::ListItem)))
            $entry = $items[@{ 'Home' = 0; 'Discord Bot' = 2 }[$Name]]
            if (-not $entry) { throw "No menu entry $Name." }
            $box = $entry.Current.BoundingRectangle
            [MenuClick]::At($box.X + [math]::Min(20, $box.Width / 2), $box.Y + $box.Height / 2)
        }
        # The bot's page shows its prefix, which is in the same folder as the token
        function Check-Bot([string]$When) {
            try {
                Open-Page 'Discord Bot'
                $prefix = Wait-Until { $v = (Find 'textBox_DiscordBotPrefix').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value; if ($v) { $v } } 10
                Shot "bot-$($When -replace '\W+', '-')"
                Report ($prefix -eq 'made-up!') "${When}: WindowsGSM reads the settings of its bot ('$prefix')"
                Open-Page 'Home'
            } catch { Report $false "${When}, page of the bot: $_"; Shot 'bot-page' }
        }
        function Check-Secrets([string]$When) {
            foreach ($file in $secrets) {
                $wide = Wait-Until { $w = @((Get-Acl $file).Access | Where-Object { $_.IdentityReference -match '\\Users$|Authenticated Users|Everyone' }); if (-not $w) { 'closed' } } 20
                Report ($wide -and (Get-Content $file) -eq 'made-up') "${When}: other users can't read $(Split-Path $file -Leaf), WindowsGSM's account can"
            }
        }

        Publish $newer
        Start-Wgsm
        Step 'Token and Steam login' { Check-Secrets 'At the start'; Check-Bot 'At the start' }
        Step 'Offer' {
            Report ([bool](Wait-Bar "99\.0\.0\.0 is out, you have $([regex]::Escape($version))" 60)) "A newer version is offered on its own: $(Bar)"
            Shot 'update-1-offer'
            Click 'button_UpdateLater'
            Report ([bool](Wait-Until { -not (Bar) } 10)) 'Later closes the bar'
        }
        Step 'Install a server' { $script:Id = Install-Game 'Minecraft: Pocket Edition Server (PocketMine-MP)' 'PocketMine test' -Embed }
        if (-not $script:Id) { break }
        $files = "$Work\servers\$Id\serverfiles"
        $s = @{
            Id = $Id; Name = 'PocketMine test'; Log = "$files\server.log"
            Ready = { (Console-Text) -match 'Done \(' }
            Tail = { Write-Host (Console-Text) }
            Saved = { param($since) $f = Newest "$files\worlds"; $f -and $f.LastWriteTime -ge $since }
        }
        Step 'Start the server' { Start-Server $s; $script:Running = (Server-Process $Id).ProcessId }

        if ($Game -eq 'UpdateOld') {
            Step 'From 1.26.0.1 per click' {
                Offer; Click 'button_UpdateInstall'
                $gap = Next-Wgsm
                Report ($script:Window.Current.Name -match 'v99\.0\.0\.0') "The new version runs, $gap s without WindowsGSM: $($script:Window.Current.Name)"
                Same-Server 'After the update'
                $run = Read-Shared "$Work\servers\$Id\cache\run.json" | ConvertFrom-Json
                Report ($run.wanted -and $run.pid -eq $script:Running) 'It has written down that the server should run'
                Stop-Server $s 'stop with the new version'; Start-Server $s; $script:Running = (Server-Process $Id).ProcessId
            }
            Step 'Back to 1.26.0.1 per click' {
                Click-Menu 'Help' "Go back to version $version"; Answer $true
                $gap = Next-Wgsm
                Report ($script:Window.Current.Name -match [regex]::Escape($version)) "1.26.0.1 runs again after $gap s: $($script:Window.Current.Name)"
                Same-Server 'After going back'
                Stop-Server $s 'stop with 1.26.0.1'; Start-Server $s; $script:Running = (Server-Process $Id).ProcessId
            }
            Step 'Once more, and the server ends in between' {
                Set-Setting $Id 'autorestart' '1'; Restart-WgsmOnly
                Offer; Click 'button_UpdateInstall'
                $from = (Wgsm-Log).Length
                $gap = Next-Wgsm { Stop-Process -Id $script:Running -Force }
                Report ([bool](Wait-Log $Id 'Action: Start \| (Closed during the update|Ended while WindowsGSM was closed)' $from 60)) 'It is started again'
                Start-Sleep 15; $text = (Wgsm-Log).Substring($from); Write-Host $text
                Report (([regex]::Matches($text, 'Action: Start')).Count -eq 1) 'And only once'
                Wait-Ready $s; Stop-Server $s 'stop after all of that'
            }
            Stop-Job $web
            break
        }

        Step 'Wrong checksum' {
            Publish $newer ('a' * 64)
            Offer; Click 'button_UpdateInstall'
            Report ([bool](Wait-Bar "couldn't be installed.*checksum")) "Nothing is installed: $(Bar)"
            Shot 'update-2-checksum'
            Report ((Get-FileHash "$Work\WindowsGSM.exe").Hash -eq $mine -and -not $script:Wgsm.HasExited -and -not (Leftovers)) "WindowsGSM is untouched, left over: '$(Leftovers)'"
            Click 'button_UpdateLater'
        }
        Step 'Cancel the download' {
            Publish $newer; Set-Content "$site\slow" ''
            Offer; Click 'button_UpdateInstall'
            Report ([bool](Wait-Bar 'Downloading.* [1-9]\d*%')) "The download shows how far it is: $(Bar)"
            Shot 'update-3-download'
            Click 'button_UpdateCancel'
            Report ([bool](Wait-Until { -not (Bar) -and -not (Leftovers) } 20)) "Canceled, left over: '$(Leftovers)'"
            Remove-Item "$site\slow"; Start-Sleep 3
        }
        Step 'A restart is planned in a few minutes' {
            $time = (Get-Date).AddMinutes(8)
            Set-Setting $Id 'restartcrontab' '1'; Set-Setting $Id 'crontabformat' "$($time.Minute) $($time.Hour) * * *"
            Restart-WgsmOnly
            Offer; Click 'button_UpdateInstall'
            Report ([bool](Wait-Bar 'after PocketMine test restarts' 120)) "It waits: $(Bar)"
            Shot 'update-4-waits'
            Start-Sleep 5
            Report (-not $script:Wgsm.HasExited) 'It goes on waiting'
            Click 'button_UpdateCancel'
            Report ([bool](Wait-Until { -not (Bar) -and -not (Leftovers) } 20)) 'Canceled while it waits'
        }
        Step 'Closed while the update waits' {
            Offer; Click 'button_UpdateInstall'
            Wait-Bar 'after PocketMine test restarts' 120 | Out-Null
            [Windows]::PostMessage([IntPtr]$script:Window.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
            Answer $true
            $closed = $script:Wgsm.WaitForExit(90000)
            Start-Sleep 15
            Report ($closed -and -not (Get-Process WindowsGSM* -ErrorAction SilentlyContinue) -and -not (Server-Process $Id)) 'WindowsGSM and the server are closed and stay closed'
            Report ((Get-FileHash "$Work\WindowsGSM.exe").Hash -eq $mine -and -not (Leftovers)) "Nothing was installed, left over: '$(Leftovers)'"
            Set-Setting $Id 'restartcrontab' '0'
            Start-Wgsm
            Start-Server $s; $script:Running = (Server-Process $Id).ProcessId
        }
        Step 'A new version that closes right away' {
            Publish (Broken 'ends' 'return 3;')
            Offer; Click 'button_UpdateInstall'
            $gap = Next-Wgsm
            Report ([bool](Wait-Bar "still have $([regex]::Escape($version)).*exit code 3")) "The old version is back after $gap s: $(Bar)"
            Shot 'update-5-failed'
            Report ((Get-FileHash "$Work\WindowsGSM.exe").Hash -eq $mine -and -not (Leftovers)) "It is the old EXE, left over: '$(Leftovers)'"
            Same-Server 'After the failed update'
        }
        Step 'A new version that never opens a window' {
            Publish (Broken 'hangs' 'System.Threading.Thread.Sleep(-1); return 0;')
            Offer; Click 'button_UpdateInstall'
            $gap = Next-Wgsm
            Report ([bool](Wait-Bar "still have $([regex]::Escape($version)).*2 minutes")) "The old version is back after $gap s: $(Bar)"
            Report ((Get-FileHash "$Work\WindowsGSM.exe").Hash -eq $mine -and @(Get-Process WindowsGSM*).Count -eq 1) "Only the old one runs: $((Get-Process WindowsGSM* | ForEach-Object { $_.ProcessName }) -join ', ')"
            Same-Server 'After the second failed update'
        }
        Step 'The new version stays locked' {
            # Starts itself once more, and that one holds the EXE like a virus scanner does
            Publish (Broken 'locked' @'
var mine = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
if (System.Environment.CommandLine.Contains("hold-it")) { using (System.IO.File.Open(mine, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read)) { System.Threading.Thread.Sleep(-1); } }
System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(mine, "hold-it") { UseShellExecute = false });
System.Threading.Thread.Sleep(2000);
return 4;
'@)
            Offer; Click 'button_UpdateInstall'
            $gap = Next-Wgsm
            $path = (Get-CimInstance Win32_Process -Filter "ProcessId=$($script:Wgsm.Id)").ExecutablePath
            Report ($path -like '*\WindowsGSM.exe.old' -and $script:Window.Current.Name -match [regex]::Escape($version)) "The old version runs from its copy after $gap s: $(Split-Path $path -Leaf)"
            Same-Server 'With the new version still locked'
            Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like '*hold-it*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
            Report ([bool](Wait-Until { (Get-FileHash "$Work\WindowsGSM.exe").Hash -eq $mine } 60)) 'Once the file is free, WindowsGSM.exe is the old version again'
            $second = Start-Process "$Work\WindowsGSM.exe" -WorkingDirectory $Work -PassThru
            $told = Wait-Until { $second.Refresh(); $second.MainWindowTitle -match 'already running' } 60
            Shot 'update-7-second-start'
            Report ([bool]$told) "A second start sees that one is open: '$($second.MainWindowTitle)'"
            Stop-Process -Id $second.Id -Force
            Restart-WgsmOnly
            Same-Server 'After the next start'
        }
        Step 'The real update' {
            Publish $newer
            Offer; Click 'button_UpdateInstall'
            # update.json can't be written for a moment, like with a virus scanner
            $gap = Next-Wgsm { $script:Held = [IO.File]::Open("$Work\update.json", 'Open', 'Read', 'Read') }
            Start-Sleep 3; $script:Held.Dispose()
            Report ([bool](Wait-Until { (Get-Content "$Work\update.json" -Raw) -match '"Phase": "Done"' } 20)) 'A locked update.json is written as soon as it is free'
            Report ($script:Window.Current.Name -match 'v99\.0\.0\.0') "The new version runs, $gap s without WindowsGSM: $($script:Window.Current.Name)"
            Report ([bool](Wait-Bar 'now have version 99')) "The bar says so: $(Bar)"
            Shot 'update-6-done'
            Same-Server 'After the update'
            Report ((Get-FileHash "$Work\WindowsGSM.exe.old").Hash -eq $mine) 'The old version is kept'
            Report ([bool](Wait-Until { @(Get-Process WindowsGSM*).Count -eq 1 } 20)) 'The helper is gone'
            Check-Secrets 'After the update'; Check-Bot 'After the update'
        }
        Step 'Back to the old version' {
            Click-Menu 'Help' "Go back to version $version"; Answer $true
            $gap = Next-Wgsm
            Report ($script:Window.Current.Name -match [regex]::Escape($version)) "The old version runs again after $gap s: $($script:Window.Current.Name)"
            Same-Server 'After going back'
        }
        Step 'The server ends during the update' {
            Set-Setting $Id 'autorestart' '1'; Restart-WgsmOnly
            Offer; Click 'button_UpdateInstall'
            $from = (Wgsm-Log).Length
            $gap = Next-Wgsm { Stop-Process -Id $script:Running -Force }
            Report ([bool](Wait-Log $Id 'Action: Start \| Ended while WindowsGSM was closed' $from 60)) 'It is started again, the log says why'
            $again = Wait-Until { $p = Server-Process $Id; if ($p -and $p.ProcessId -ne $script:Running) { $p } } 60
            Report ([bool]$again) "A new process runs ($($again.ProcessId))"
            Write-Host (Wgsm-Log).Substring($from)
            Wait-Ready $s
            $script:Running = (Server-Process $Id).ProcessId
        }
        Step 'It ends on the way back, with "Restart after a crash" off' {
            Set-Setting $Id 'autorestart' '0'; Restart-WgsmOnly
            $from = (Wgsm-Log).Length
            Click-Menu 'Help' "Go back to version $version"; Answer $true
            $gap = Next-Wgsm { Stop-Process -Id $script:Running -Force }
            Start-Sleep 20
            Report ($script:Window.Current.Name -match [regex]::Escape($version) -and -not (Server-Process $Id) -and (Row-Has 'PocketMine test' 'Stopped')) "It stays off, back on $($script:Window.Current.Name)"
            Write-Host (Wgsm-Log).Substring($from)
            Start-Server $s
            Stop-Server $s 'stop after the update'
        }
        Step 'An older version by hand' {
            # 1.25.9.0 knows nothing of the limited rights and has to get along with them
            Use-Released
            Report ($script:Window.Current.Name -match '1\.25\.9\.0' -and (Row-Has 'PocketMine test' 'Stopped')) "It opens with the server: $($script:Window.Current.Name)"
            Check-Bot 'With 1.25.9.0'
            Start-Server $s
            Stop-Server $s 'stop with 1.25.9.0'
        }
        Stop-Job $web
    }

    # Into the archive and back. The servers have no game files, a start would fail. That's enough to see who is started and who isn't.
    'Archive' {
        New-Server 1 'Minecraft: Java Edition Server' 'Survival world' 25570 25570 'world'
        New-Server 2 'Valheim Dedicated Server' 'Friday Valheim' 2456 2457 'Dedicated'
        New-Server 3 "Garry's Mod Dedicated Server" 'Prop Hunt test' 27015 27015 'gm_construct'
        New-Server 4 'Rust Dedicated Server' 'Summer event' 28015 28016 'Procedural Map'
        Set-Setting 3 'autostart' '1'
        $before = Get-Content "$Work\servers\3\configs\WindowsGSM.cfg"
        function In-List([string]$Name) { return Row-Has $Name $Name }
        function Archived { $t = Find 'textBlock_ArchiveCount'; if ($t -and -not $t.Current.IsOffscreen) { $t.Current.Name } else { '' } }
        function Named([string]$Name) { return $script:Window.FindFirst($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition $UIA::NameProperty, $Name)) }
        function Open-Archive { (Find 'toggle_Archive').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep 1 }
        function Bring-Back([string]$Name) {
            $button = Wait-Until { Named "Bring back $Name" } 10
            if (-not $button) { Shot 'no-bring-back'; throw "Nothing to bring back $Name with." }
            $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        }
        Start-Wgsm
        Step 'Into the archive' {
            Report (-not (Archived)) 'Without archived servers there is no archive to see'
            Report ((Wgsm-Log) -match '\[#3\] Action: Start \| Auto start') 'Before that, WindowsGSM starts the server with Auto start'
            foreach ($name in 'Prop Hunt test', 'Summer event') { Select-Server $name; Start-Sleep 1; Click-Menu 'Servers' 'Archive server'; Start-Sleep 1 }
            Report ((Archived) -eq '2 servers' -and -not (In-List 'Prop Hunt test') -and -not (In-List 'Summer event') -and (In-List 'Survival world')) "Two servers are in the archive and no longer in the list: '$(Archived)'"
            Report (-not (Named 'Bring back Prop Hunt test')) 'The archive is closed'
            Report ((Get-Setting 3 'archived') -eq (Get-Date -Format 'yyyy-MM-dd')) "The day is saved: $(Get-Setting 3 'archived')"
            Shot 'archive-1-closed'
            Open-Archive
            Report ([bool](Named 'Bring back Prop Hunt test')) 'A click opens it'
            Shot 'archive-2-open'
        }
        Step 'The menu' {
            $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::MenuItem)
            $menu = $script:Window.FindAll($Scope::Descendants, $type) | Where-Object { $_.Current.Name -eq 'Servers' } | Select-Object -First 1
            $open = $menu.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
            $open.Expand(); Start-Sleep 1
            Report ([bool](Named 'Archive server')) 'The menu Servers has Archive server'
            Shot 'archive-0-menu'
            $open.Collapse(); Start-Sleep 1
        }
        Step 'It rests' {
            $from = (Wgsm-Log).Length
            Restart-WgsmOnly; Start-Sleep 10
            $text = (Wgsm-Log).Substring($from)
            Report ($text -notmatch '\[#3\]' -and (Archived) -eq '2 servers') 'After WindowsGSM is opened again it is still in the archive, and Auto start leaves it alone'
        }
        Step 'Back again' {
            Open-Archive
            Bring-Back 'Prop Hunt test'
            Report ([bool](Wait-Until { (In-List 'Prop Hunt test') -and (Archived) -eq '1 server' } 10)) "It is back in the list: '$(Archived)'"
            Report (-not (Find 'PART_AffirmativeButton')) 'No question, its ports are free'
            $after = Get-Content "$Work\servers\3\configs\WindowsGSM.cfg" | Where-Object { $_ -notmatch '^archived=' -and $_ }
            Report (-not (Compare-Object ($before | Where-Object { $_ }) $after)) 'All its settings are as before'
            Report ((Get-Setting 3 'autostart') -eq '1') 'Auto start is still on'
            # It was off, so it only starts by itself after the next sign-in to Windows
            $from = (Wgsm-Log).Length
            Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null
            $run = "$Work\servers\3\cache\run.json"
            [IO.File]::WriteAllText($run, ([IO.File]::ReadAllText($run) -replace '("session": )("[^"]*"|null)', '$1"2026-01-01T00:00:00Z"'))
            Start-Wgsm
            Report ([bool](Wait-Log 3 'Action: Start \| Auto start' $from 30)) 'After the next sign-in to Windows Auto start starts it again'
        }
        Step 'Into the archive while others start' {
            # A big backup of the first server holds up the rest of "Start all"
            Set-Setting 1 'backuponstart' '1'
            $data = New-Object byte[] 104857600; (New-Object Random 1).NextBytes($data)
            New-Item -ItemType Directory -Force "$Work\servers\1\serverfiles" | Out-Null
            foreach ($i in 1..5) { [IO.File]::WriteAllBytes("$Work\servers\1\serverfiles\big$i.bin", $data) }
            Restart-WgsmOnly; Start-Sleep 8
            $from = (Wgsm-Log).Length
            Click-Menu 'Actions' 'More...' 'Start all'
            $busy = Wait-Until { Row-Has 'Survival world' 'Backing up' } 20
            Select-Server 'Prop Hunt test'; Click-Menu 'Servers' 'Archive server'
            $archived = Wait-Until { -not (In-List 'Prop Hunt test') } 10
            $still = Row-Has 'Survival world' 'Backing up'
            $next = Wait-Log 2 'Action: Start' $from 120
            Start-Sleep 10
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            Report ($busy -and $archived -and $still) 'It goes into the archive while the first server is still being backed up'
            Report ($next -and $text -notmatch '\[#3\] (Action: Start|Server:)') 'The others are started, the archived one is not'
            Set-Setting 1 'backuponstart' '0'; Remove-Item "$Work\servers\1\serverfiles\big*.bin"
            Restart-WgsmOnly; Open-Archive; Bring-Back 'Prop Hunt test'
            Report ([bool](Wait-Until { In-List 'Prop Hunt test' } 10)) 'And back'
        }
        Step 'A backup without its settings' {
            $file = "$Work\servers\1\configs\BackupConfig.cfg"
            $lock = [IO.File]::Open($file, 'Open', 'ReadWrite', 'None')
            try {
                $from = (Wgsm-Log).Length
                Select-Server 'Survival world'; Click 'button_Backup'
                if (Wait-Until { Find 'PART_AffirmativeButton' } 5) { Answer $true }
                $failed = Wait-Log 1 'Server: Failed to back up' $from 30
                $text = (Wgsm-Log).Substring($from); Write-Host $text
                Report ($failed -and $text -match "BackupConfig\.cfg couldn't be read" -and $text -notmatch 'Server: Backed up') 'It fails and says why'
            } finally { $lock.Dispose() }
        }
        Step 'The port is taken by now' {
            Set-Setting 1 'serverport' '28015'; Restart-WgsmOnly
            Open-Archive; Bring-Back 'Summer event'
            $told = Wait-Until { Find 'PART_AffirmativeButton' } 10
            # The text of a dialog is part of its template, only the raw view has it
            $raw = New-Object System.Windows.Automation.CacheRequest
            $raw.TreeFilter = [System.Windows.Automation.Automation]::RawViewCondition; $raw.Add($UIA::NameProperty)
            $text = Wait-Until { $in = $raw.Activate(); try { $script:Window.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Cached.Name } | Where-Object { $_ -match 'both use port 28015' } | Select-Object -First 1 } finally { $in.Dispose() } } 5
            Report ($told -and $text) "WindowsGSM says who has the port: $text"
            Shot 'archive-3-port'
            Answer $true
            Report ((In-List 'Summer event') -and -not (Archived)) 'It is back, and the empty archive is gone'
        }
        Step 'Everything in the archive, light theme' {
            foreach ($name in 'Survival world', 'Friday Valheim', 'Prop Hunt test', 'Summer event') { Select-Server $name; Start-Sleep 1; Click-Menu 'Servers' 'Archive server'; Start-Sleep 1 }
            Report ((Archived) -eq '4 servers' -and (Find 'label_select').Current.Name -match 'in the archive') "With an empty list WindowsGSM says where the servers are: $((Find 'label_select').Current.Name)"
            Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'False'; Restart-WgsmOnly
            Open-Archive; Bring-Back 'Survival world'; Start-Sleep 2
            Shot 'archive-4-light'
            Report (In-List 'Survival world') 'Back out of a list that was empty'
        }
    }

    # The template plugin as somebody would use it: folder into plugins, then install and run its game
    'Template' {
        New-Item -ItemType Directory -Force "$Work\plugins" | Out-Null
        Copy-Item "$PSScriptRoot\..\PluginTemplate\Necesse.cs" "$Work\plugins\Necesse.cs" -Recurse
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game 'Necesse Dedicated Server [Necesse.cs]' 'Necesse test' }
        if (-not $script:Id) { break }
        $files = "$Work\servers\$Id\serverfiles"; $log = "$files\latest-server-log.txt"
        $s = @{
            Id = $Id; Name = 'Necesse test'; Log = $log
            Ready = { [bool](Newest "$files\saves" '*.zip') -and (Read-Shared $log) -match 'Type help' }
            Tail = { Write-Host (Read-Shared $log); Get-ChildItem $files | Select-Object Name, LastWriteTime | Out-String | Write-Host }
            Saved = { param($since) $f = Newest "$files\saves" '*.zip'; $f -and $f.LastWriteTime -ge $since }
        }
        Step 'Start' { Start-Server $s; Shot 'template-running'; & $s.Tail
            Send-Command 'say hello'; Report ([bool](Wait-Until { (Read-Shared $log) -match '(?m)Server: hello' } 20)) 'The server answers a command'; Stop-Server $s 'stop' }
        Step 'Restart' { Start-Server $s; Stop-Server $s 'restart' 'button_Restart'; Wait-Ready $s; Stop-Server $s 'stop after restart' }
        Step 'Picked up after a WindowsGSM restart' {
            Start-Server $s; Restart-WgsmOnly; Check-PickedUp $s $null
            Select-Server $s.Name; Shot 'template-picked-up'
            Send-Command 'say still here'; Report ([bool](Wait-Until { (Read-Shared $log) -match '(?m)Server: still here' } 20)) 'It still answers commands'
            Stop-Server $s 'stop when picked up'
        }
        Step 'Update' { Update-Server $s }
        # The template is public before the next version is, so it has to work with the released one too
        Step 'With 1.25.9.0' {
            Use-Released
            Report ($script:Window.Current.Name -match '1\.25\.9\.0' -and (Row-Has $s.Name 'Stopped')) "It opens with the server: $($script:Window.Current.Name)"
            Start-Server $s; Send-Command 'say old version'; Report ([bool](Wait-Until { (Read-Shared $log) -match '(?m)Server: old version' } 20)) 'It takes commands'
            Stop-Server $s 'stop with 1.25.9.0'
            Start-Server $s; Restart-WgsmOnly; Check-PickedUp $s $null; Stop-Server $s 'stop with 1.25.9.0 when picked up'
            Update-Server $s
            Shot 'template-released'
        }
    }

    # Takes its stop command through the console window, which WindowsGSM hides
    'GMod' {
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game "Garry's Mod Dedicated Server" 'GMod test' -Embed }
        if (-not $script:Id) { break }
        $log = "$Work\servers\$Id\serverfiles\garrysmod\console.log"
        $s = @{
            Id = $Id; Name = 'GMod test'; Log = $log
            # On a machine without a way to Steam the server never logs in there, so the answer to the players query counts
            Ready = { (Row-Has 'GMod test' 'Started') -and (Players) }
            Tail = { Write-Host ((Read-Shared $log) -split "`n" | Where-Object { $_ -notmatch 'password' } | Select-Object -Last 15 | Out-String) }
            Saved = { $true }
        }
        Test-Common $s
        Step 'Console after a WindowsGSM restart' {
            Start-Server $s; Restart-WgsmOnly; Select-Server $s.Name
            Report ([bool](Wait-Until { (Console-Text).Length -gt 200 } 20)) 'The last lines of the console are back'
            Send-Command 'echo wgsm-still-here'
            Report ([bool](Wait-Until { (Console-Text) -match '(?m)^wgsm-still-here' } 20)) 'Commands arrive and new lines appear'
            Shot 'console-resumed'
            Stop-Server $s 'stop after the console was resumed'
        }
        Step 'Scheduled command after a WindowsGSM restart' {
            Start-Server $s
            Stop-Process -Id $script:Wgsm.Id -Force
            $crontab = "$Work\servers\$Id\configs\Crontab"
            New-Item -ItemType Directory -Force $crontab | Out-Null
            Set-Setting $Id 'restartcrontab' '1'; Set-Setting $Id 'crontabformat' '0 0 1 1 *'
            Set-Content "$crontab\test.csv" '* * * * *;ServerConsoleCommand;echo wgsm-from-schedule'
            $from = (Wgsm-Log).Length
            Start-Wgsm
            Report ([bool](Wait-Log $Id 'Scheduled command: echo wgsm-from-schedule' $from 130)) 'The schedule runs'
            Report ([bool](Wait-Until { (Read-Shared $log) -match '(?m)^wgsm-from-schedule' } 20)) 'A scheduled command arrives'
            Stop-Process -Id $script:Wgsm.Id -Force
            Remove-Item "$crontab\test.csv"; Set-Setting $Id 'restartcrontab' '0'
            Start-Wgsm
            Stop-Server $s 'stop after a scheduled command'
        }
        Step 'A crash with "Update on start"' {
            # Valheim shows no players on these machines, this one does
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting $Id 'updateonstart' '1'; Set-Setting $Id 'autorestart' '1'; Start-Wgsm
            Start-Server $s
            $from = (Wgsm-Log).Length; $old = Server-Process $Id
            Stop-Process -Id $old.ProcessId -Force
            $done = Wait-Log $Id 'Server: Started \| Restart after a crash' $from 600
            Write-Host (Wgsm-Log).Substring($from)
            Report ($done -and (Wgsm-Log).Substring($from) -match 'Server: Updated') 'The server is updated and started again'
            Report ([bool](Wait-Until { (Row-Has $s.Name 'Started') -and (Players) } 240)) "The players are back too: $(Players)"
            Stop-Server $s 'stop after the crash'
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting $Id 'updateonstart' '0'; Set-Setting $Id 'autorestart' '0'; Start-Wgsm
        }
        # The console of the server writes what it says as "Console: ..."
        Step 'Warn players' { Test-Warning $s 'warning with the console inside WindowsGSM' 'Console: Server restarts in 1 minute' }
        Step 'Warn players, picked up' { Test-Warning $s 'warning after a WindowsGSM restart' 'Console: Server restarts in 1 minute' -PickedUp }
        Step 'Warn players, window of the server' {
            # As most admins run it: the server keeps its own console window, and WindowsGSM types into it
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting $Id 'embedconsole' '0'; Start-Wgsm
            # Without the console inside WindowsGSM the server writes no console.log. What it says is on its own hidden console.
            $own = $s.Clone(); $own.Log = $null
            $own.Said = { $server = Server-Process $Id; if ($server) { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\ConsoleScreen.ps1" -ProcessId $server.ProcessId -Lines 40 2>&1 | Out-String } }
            Test-Warning $own 'warning in the window of the server' 'Console: Server restarts in 1 minute'
            # As after an EXE update on a machine like ours: the server has its own hidden window and WindowsGSM comes back
            Start-Server $own; $players = Wait-Until { Players } 30; Restart-WgsmOnly; Check-PickedUp $own $players; Stop-Server $own 'stop when picked up with its own hidden window'
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting $Id 'embedconsole' '1'; Start-Wgsm
        }
        Step 'Update' { Update-Server $s; Update-Server $s 'Check and repair files' }
        Step 'Delete with an open file' {
            Select-Server $s.Name
            $files = @(Get-ChildItem "$Work\servers\$Id" -Recurse -File).Count
            $open = [IO.File]::Open("$Work\servers\$Id\serverfiles\garrysmod\gameinfo.txt", 'Open', 'Read', 'Read')
            $from = (Wgsm-Log).Length
            Click-Menu 'Servers' 'Delete server'; Answer $true
            $done = Wait-Log $Id 'Server: (Deleted|Failed to delete)' $from 120
            Write-Host (Wgsm-Log).Substring($from)
            Report ($done -and (Wgsm-Log).Substring($from) -match 'Failed to delete' -and @(Get-ChildItem "$Work\servers\$Id" -Recurse -File).Count -eq $files) 'A server with an open file stays complete'
            $open.Dispose(); $from = (Wgsm-Log).Length
            Click-Menu 'Servers' 'Delete server'; Answer $true
            $done = Wait-Log $Id 'Server: (Deleted|Failed to delete)' $from 120
            Report ($done -and -not (Get-ChildItem "$Work\servers")) 'After closing the file it is deleted completely'
        }
    }

    'Addons' {
        Start-Wgsm
        $Name = 'HL2DM test'
        Step 'SourceMod' {
            $id = Install-Game 'Half-Life 2: Deathmatch Dedicated Server' $Name -Embed
            $mod = "$Work\servers\$id\serverfiles\hl2mp"; $log = "$mod\console.log"
            Select-Server $Name
            Install-Addon 'SourceMod + MetaMod' "$mod\addons\metamod\bin", "$mod\addons\sourcemod\configs"
            $s = @{ Id = $id; Name = $Name; Ready = { (Row-Has $Name 'Started') -and (Players) }; Tail = { Write-Host ((Read-Shared $log) -split "`n" | Select-Object -Last 25 | Out-String) }; Saved = { $true } }
            Start-Server $s; Send-Command 'sm version'
            Report ([bool](Wait-Until { (Read-Shared $log) -match 'SourceMod Version' } 20)) 'SourceMod runs'
            Stop-Server $s 'stop with SourceMod'; & $s.Tail
        }
        Step 'AMX Mod X' {
            $id = Install-Game 'Counter-Strike: 1.6 Dedicated Server' 'CS test' -Embed
            $mod = "$Work\servers\$id\serverfiles\cstrike"
            Select-Server 'CS test'
            Install-Addon 'AMX Mod X + MetaMod-P' "$mod\addons\amxmodx\dlls\amxmodx_mm.dll", "$mod\addons\metamod\dlls\metamod.dll", "$mod\addons\metamod\plugins.ini"
            $s = @{ Id = $id; Name = 'CS test'; Ready = { (Row-Has 'CS test' 'Started') -and (Row-Has 'CS test' "0 / $(Get-Setting $id 'servermaxplayer')") }; Tail = { Write-Host (Console-Text) }; Saved = { $true } }
            Start-Server $s; & $s.Tail; Stop-Server $s 'stop with AMX Mod X'
        }
        Step 'Oxide' {
            $id = Install-Game 'Rust Dedicated Server' 'Rust test'
            Select-Server 'Rust test'
            Install-Addon 'OxideMod' "$Work\servers\$id\serverfiles\RustDedicated_Data\Managed\Oxide.Core.dll"
        }
    }

    # Moves, sizes and maximizes the window with the mouse, the way a person does. Older releases go through the
    # same moves afterwards, so the log shows since which version something is different.
    'Window' {
        Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Mouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static void Down() { mouse_event(2, 0, 0, 0, UIntPtr.Zero); }
    public static void Up() { mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
    public static void Nudge() { mouse_event(1, 0, 0, 0, UIntPtr.Zero); }
}
'@
        function Rect { return $script:Window.Current.BoundingRectangle }
        function Shape { return $script:Window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern) }
        function State { return [string](Shape).Current.WindowVisualState }
        function Drag([double]$X1, [double]$Y1, [double]$X2, [double]$Y2, [int]$Steps = 25, [int]$Pause = 30) {
            [Mouse]::SetCursorPos([int]$X1, [int]$Y1) | Out-Null; Start-Sleep -Milliseconds 300
            [Mouse]::Down(); Start-Sleep -Milliseconds 200
            foreach ($i in 1..$Steps) { [Mouse]::SetCursorPos([int]($X1 + ($X2 - $X1) * $i / $Steps), [int]($Y1 + ($Y2 - $Y1) * $i / $Steps)) | Out-Null; [Mouse]::Nudge(); Start-Sleep -Milliseconds $Pause }
            Start-Sleep -Milliseconds 400; [Mouse]::Up(); Start-Sleep -Milliseconds 900
        }
        function Double-Click([double]$X, [double]$Y) {
            [Mouse]::SetCursorPos([int]$X, [int]$Y) | Out-Null; Start-Sleep -Milliseconds 300
            [Mouse]::Down(); [Mouse]::Up(); Start-Sleep -Milliseconds 90; [Mouse]::Down(); [Mouse]::Up(); Start-Sleep -Milliseconds 900
        }
        function Near([double]$A, [double]$B, [double]$By = 4) { return [math]::Abs($A - $B) -le $By }
        # A free spot of the title bar: right of the title, left of the buttons
        function Title-Spot { $r = Rect; return @(($r.X + $r.Width * 0.45), ([math]::Max($r.Y, 0) + 15)) }
        # Back to a known place with room on every side
        function Home { if ((State) -ne 'Normal') { (Shape).SetWindowVisualState('Normal'); Start-Sleep 1 }; $place = $script:Window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern); $place.Move(300, 150); $place.Resize(1100, 720); try { $script:Window.SetFocus() } catch { }; Start-Sleep -Milliseconds 600 }
        function Click-At([double]$X, [double]$Y) { [Mouse]::SetCursorPos([int]$X, [int]$Y) | Out-Null; Start-Sleep -Milliseconds 300; [Mouse]::Down(); [Mouse]::Up(); Start-Sleep 1 }
        # The buttons in the title bar, from left to right. The last three are minimize, maximize and close.
        function Title-Buttons {
            $r = Rect; $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Button)
            return @($script:Window.FindAll($Scope::Descendants, $type) | Where-Object { $b = $_.Current.BoundingRectangle; -not $b.IsEmpty -and $b.Y -lt $r.Y + 30 -and $b.Y + $b.Height -le $r.Y + 40 } | Sort-Object { $_.Current.BoundingRectangle.X })
        }

        # Every move a person makes with the window, each with what came of it
        function Test-Moves {
            $screen = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
            $done = [ordered]@{}
            Home; $r = Rect; $t = Title-Spot
            Drag $t[0] $t[1] ($t[0] + 150) ($t[1] + 80); $n = Rect
            # The first step or two of a drag only start it, so the window ends a few pixels short of the mouse
            $done['drag the title bar'] = (Near $n.X ($r.X + 150) 16) -and (Near $n.Y ($r.Y + 80) 10) -and (Near $n.Width $r.Width)
            Write-Host ("  title bar: from {0:0},{1:0} to {2:0},{3:0}" -f $r.X, $r.Y, $n.X, $n.Y)

            Home; $r = Rect
            Drag ($r.X + $r.Width - 3) ($r.Y + $r.Height / 2) ($r.X + $r.Width + 77) ($r.Y + $r.Height / 2); $n = Rect
            $done['drag the right edge'] = (Near $n.Width ($r.Width + 80) 8) -and (Near $n.X $r.X)
            Write-Host ("  right edge: width from {0:0} to {1:0}" -f $r.Width, $n.Width)

            Home; $r = Rect
            Drag ($r.X + $r.Width - 5) ($r.Y + $r.Height - 5) ($r.X + $r.Width + 45) ($r.Y + $r.Height + 35); $n = Rect
            $done['drag the corner'] = (Near $n.Width ($r.Width + 50) 8) -and (Near $n.Height ($r.Height + 40) 8)
            Write-Host ("  corner: size from {0:0}x{1:0} to {2:0}x{3:0}" -f $r.Width, $r.Height, $n.Width, $n.Height)

            Home; $t = Title-Spot
            Double-Click $t[0] $t[1]; $up = State
            $t = Title-Spot; Double-Click $t[0] $t[1]; $down = State
            $done['double click on the title bar'] = $up -eq 'Maximized' -and $down -eq 'Normal'
            Write-Host "  double click: $up, then $down"

            Home; $buttons = Title-Buttons
            Write-Host "  buttons in the title bar: $(($buttons | ForEach-Object { "'$($_.Current.Name)' $($_.Current.AutomationId)" }) -join ', ')"
            if ($buttons.Count -ge 3) {
                $b = $buttons[$buttons.Count - 2].Current.BoundingRectangle; Click-At ($b.X + $b.Width / 2) ($b.Y + $b.Height / 2); $up = State
                $buttons = Title-Buttons
                $b = $buttons[$buttons.Count - 2].Current.BoundingRectangle; Click-At ($b.X + $b.Width / 2) ($b.Y + $b.Height / 2); $down = State
                $done['maximize button'] = $up -eq 'Maximized' -and $down -eq 'Normal'
                Write-Host "  maximize button: $up, then $down"
            }

            # Out of the maximized window, three times each way. Before, the window sits near the top of the screen (20).
            # Pulled down = no longer maximized and came along with the mouse, which ends at 235.
            # A window that only goes back to its old place stays near 20.
            # Slow: 2 pixels at a time. Quick: 9. Jerk: the first step alone leaves the title bar.
            # MahApps looks where the mouse is when the window reacts, not where it went down. So up to 1.25.5.0 a jerk
            # leaves the window maximized, and a quick pull does whenever the window reacts a moment late.
            $pulled = [ordered]@{ slow = 0; quick = 0; jerk = 0 }; $tops = @()
            foreach ($round in 1..3) {
                foreach ($way in 'slow', 'quick', 'jerk') {
                    Home; $script:Window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Move(300, 20); Start-Sleep -Milliseconds 500
                    (Shape).SetWindowVisualState('Maximized'); Start-Sleep 2; $t = Title-Spot
                    switch ($way) {
                        'slow' { Drag $t[0] $t[1] $t[0] ($t[1] + 220) -Steps 110 -Pause 15 }
                        'quick' { Drag $t[0] $t[1] $t[0] ($t[1] + 220) }
                        'jerk' { Drag $t[0] $t[1] $t[0] ($t[1] + 220) -Steps 4 -Pause 120 }
                    }
                    $n = Rect
                    if ((State) -eq 'Normal' -and $n.Y -gt 120) { $pulled[$way]++ }; $tops += "$way $(State) $([int]$n.Y)"
                }
            }
            $done['drag down from maximized, slowly'] = $pulled.slow -eq 3
            $done['pull down from maximized, quickly'] = $pulled.quick -eq 3
            $done['pull down from maximized, in one jerk'] = $pulled.jerk -eq 3
            Write-Host "  from maximized: slowly $($pulled.slow) of 3, quickly $($pulled.quick) of 3, in one jerk $($pulled.jerk) of 3 ($($tops -join ', '))"

            # Windows maximizes a window that is dragged to the top edge of the screen
            Home; $t = Title-Spot
            Drag $t[0] $t[1] $t[0] $screen.Y
            $done['drag to the top edge maximizes'] = (State) -eq 'Maximized'
            Write-Host "  top edge of the screen: $(State)"

            # ... and docks one that is dragged to the left edge. Not every machine does that, so older releases are the measure.
            Home; $t = Title-Spot
            Drag $t[0] $t[1] $screen.X ($screen.Y + $screen.Height / 2); $n = Rect
            # A docked window fills the height of the screen and about its left half. Ours is at least 1000 wide, so it takes a bit more.
            $script:Docked = (Near $n.X $screen.X 12) -and (Near $n.Height $screen.Height 24) -and $n.Width -ge $screen.Width / 2 - 24 -and $n.Width -le $screen.Width * 0.6
            Write-Host ("  left edge of the screen: {0:0},{1:0} {2:0}x{3:0} on a screen of {4}x{5}, docked: {6}" -f $n.X, $n.Y, $n.Width, $n.Height, $screen.Width, $screen.Height, $script:Docked)
            return $done
        }

        Start-Wgsm
        # Three rounds in a row, and every move has to work in each of them
        Step 'The window follows the mouse' {
            $rounds = @(); $docked = @()
            foreach ($round in 1..3) { Write-Host "Round ${round}:"; $rounds += , (Test-Moves); $docked += $script:Docked }
            Shot 'window-moves'; $script:DockedNow = $docked[0]
            foreach ($move in $rounds[0].Keys) {
                $passed = @($rounds | Where-Object { $_[$move] }).Count
                Report ($passed -eq $rounds.Count) "The window can do this: $move ($passed of $($rounds.Count) rounds)"
            }
            Report (@($docked | Select-Object -Unique).Count -eq 1) "Docking at the left edge of the screen gives the same in every round ($($docked -join ', '))"
        }
        # The second window of the program. It is opened from About and belongs to the main window.
        Step 'The Licenses window follows the mouse too' {
            Home; $main = $script:Window
            Click-Menu 'Help' 'About WindowsGSM Evolved'; Answer $false
            $licenses = Wait-Until {
                $own = New-Object System.Windows.Automation.PropertyCondition $UIA::ProcessIdProperty, $script:Wgsm.Id
                foreach ($w in $UIA::RootElement.FindAll($Scope::Children, $own)) {
                    if ($w.Current.Name -eq 'Licenses') { return $w }
                    $inside = $w.FindFirst($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition $UIA::NameProperty, 'Licenses'))
                    if ($inside) { return $inside }
                }
            } 20
            if (-not $licenses) { Shot 'no-licenses-window'; throw 'The Licenses window did not open.' }
            Start-Sleep 2
            try {
                $script:Window = $licenses
                $moved = 0; $places = @()
                foreach ($round in 1..3) {
                    $r = Rect; $t = Title-Spot
                    Drag $t[0] $t[1] ($t[0] + 120) ($t[1] + 70); $n = Rect
                    if ((Near $n.X ($r.X + 120) 16) -and (Near $n.Y ($r.Y + 70) 10) -and (Near $n.Width $r.Width)) { $moved++ }
                    $places += ("{0:0},{1:0} to {2:0},{3:0}" -f $r.X, $r.Y, $n.X, $n.Y)
                    $t = Title-Spot; Drag $t[0] $t[1] ($t[0] - 120) ($t[1] - 70)
                }
                Shot 'licenses-window-moved'
                Write-Host "  Licenses window: $($places -join '; ')"
                Report ($moved -eq 3) "Dragging the title bar moves the Licenses window ($moved of 3 rounds)"

                $t = Title-Spot; Double-Click $t[0] $t[1]; $up = State
                $pulled = 0; $tops = @()
                foreach ($round in 1..3) {
                    # From a place near the top, so a window that only goes back there doesn't count as pulled down
                    if ((State) -ne 'Normal') { (Shape).SetWindowVisualState('Normal'); Start-Sleep 1 }
                    $licenses.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Move(300, 40); Start-Sleep -Milliseconds 600
                    (Shape).SetWindowVisualState('Maximized'); Start-Sleep 2
                    $t = Title-Spot; Drag $t[0] $t[1] $t[0] ($t[1] + 220) -Steps 4 -Pause 120; $n = Rect
                    if ((State) -eq 'Normal' -and $n.Y -gt 120) { $pulled++ }; $tops += "$(State) $([int]$n.Y)"
                }
                Report ($up -eq 'Maximized' -and $pulled -eq 3) "The Licenses window maximizes with a double click ($up) and can be pulled down again in one jerk, from a place at 40 ($pulled of 3 rounds: $($tops -join ', '))"
            }
            finally {
                $script:Window = $main
                try { $licenses.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch { Write-Host "Licenses window: $_" }
                Start-Sleep 2
            }
        }
        Step 'The head of an open panel moves the window too' {
            Home; $r = Rect
            Click-Menu 'Servers' 'Install server'; Start-Sleep 2
            $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::Text)
            $head = @($script:Window.FindAll($Scope::Descendants, $type) | Where-Object { $_.Current.Name -eq 'Install server' -and -not $_.Current.BoundingRectangle.IsEmpty }) | Select-Object -First 1
            if (-not $head) { Shot 'no-panel-head'; throw 'The head of the panel was not found.' }
            $h = $head.Current.BoundingRectangle
            Drag ($h.X + $h.Width + 40) ($h.Y + $h.Height / 2) ($h.X + $h.Width + 160) ($h.Y + $h.Height / 2 + 70); $n = Rect; Shot 'window-moved-by-panel'
            Write-Host ("  head of the panel at {0:0},{1:0}: window from {2:0},{3:0} to {4:0},{5:0}" -f $h.X, $h.Y, $r.X, $r.Y, $n.X, $n.Y)
            Report ((Near $n.X ($r.X + 120) 16) -and (Near $n.Y ($r.Y + 70) 10)) 'Dragging the head of an open panel moves the window'
        }
        # The same moves with the releases before. Nothing is reported for them, the lines only show what they did.
        Step 'The same with older releases' {
            Stop-All; Start-Sleep 2
            foreach ($tag in 'v1.25.6.0', 'v1.25.5.0', 'v1.25.4.16') {
                $folder = "$Work\release-$tag"; New-Item -ItemType Directory -Force $folder | Out-Null
                $repo = if ($env:GITHUB_REPOSITORY) { $env:GITHUB_REPOSITORY } else { 'PapaGordon/WindowsGSM-Evolved' }
                try { Invoke-WebRequest "https://github.com/$repo/releases/download/$tag/WindowsGSM.exe" -OutFile "$folder\WindowsGSM.exe" -UseBasicParsing }
                catch { Write-Host "${tag}: not downloaded, $_"; continue }
                $old = Start-Process "$folder\WindowsGSM.exe" '/ForceStart' -WorkingDirectory $folder -PassThru
                $script:Window = Wait-Until {
                    $all = $UIA::RootElement.FindAll($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition $UIA::ProcessIdProperty, $old.Id))
                    foreach ($w in $all) { if ($w.Current.Name -like 'WindowsGSM*' -and $w.Current.BoundingRectangle.Width -gt 900) { return $w } }
                } 90
                if (-not $script:Window) { Shot "no-window-$tag"; Write-Host "${tag}: its window did not open"; Stop-Process -Id $old.Id -Force -ErrorAction SilentlyContinue; continue }
                Start-Sleep 6
                Write-Host "$tag ($($script:Window.Current.Name)):"
                try { $then = Test-Moves; Shot "window-moves-$tag"; Write-Host "$tag -> $(($then.Keys | ForEach-Object { "${_}: $($then[$_])" }) -join ', '), docked: $script:Docked" }
                catch { Write-Host "${tag}: $_" }
                if ($tag -eq 'v1.25.4.16') { Report ($script:DockedNow -eq $script:Docked) "Docking at the left edge of the screen works as in 1.25.4.16 (now: $script:DockedNow, then: $script:Docked)" }
                Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$folder\*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
                Start-Sleep 2
            }
        }
    }

    # Auto update finds a new version while the servers run. WindowsGSM looks every 30 minutes, so three servers wait
    # at the same time: one that doesn't tell how many players are on, one with a planned restart close by, and an empty one.
    'AutoUpdate' {
        $env:JAVA_HOME = $env:JAVA_HOME_21_X64
        $old = '1.21.8'; $new = '1.21.10'
        $list = Invoke-RestMethod 'https://piston-meta.mojang.com/mc/game/version_manifest_v2.json'
        $meta = Invoke-RestMethod ($list.versions | Where-Object id -eq $old).url
        Invoke-WebRequest $meta.downloads.server.url -OutFile "$Work\server-old.jar" -UseBasicParsing
        $ports = @{ 1 = 25570; 2 = 25572; 3 = 25574 }
        function New-Updating([int]$Id, [string]$Name) {
            $port = $ports[$Id]
            New-Server $Id 'Minecraft: Java Edition Server' $Name $port $port 'world'
            $files = "$Work\servers\$Id\serverfiles"
            Copy-Item "$Work\server-old.jar" "$files\server.jar"
            Set-Content "$files\eula.txt" 'eula=true'
            # The version the admin wants. The installed one is older, so Auto update has something to do.
            Set-Content "$files\minecraft-version.txt" $new
            Set-Content "$files\server.properties" @("server-port=$port", 'level-type=minecraft\:flat', 'view-distance=4', 'simulation-distance=4', 'online-mode=false')
            Set-Setting $Id 'autoupdate' '1'; Set-Setting $Id 'warnplayers' '1'
            $log = "$files\logs\latest.log"
            return @{
                Id = $Id; Name = $Name; Files = $files; Log = $log
                Ready = { (Read-Shared $log) -match 'Done \(' }.GetNewClosure()
                Tail = { Write-Host ((Read-Shared $log) -split "`n" | Select-Object -Last 15 | Out-String) }.GetNewClosure()
                Saved = { param($since) (Get-Item "$files\world\level.dat").LastWriteTime -ge $since }.GetNewClosure()
            }
        }
        function Server-Process([int]$Id) {
            $owner = (Get-NetTCPConnection -State Listen -LocalPort $ports[$Id] -ErrorAction SilentlyContinue | Select-Object -First 1).OwningProcess
            if ($owner) { return Get-CimInstance Win32_Process -Filter "ProcessId=$owner" }
        }
        function Version([hashtable]$S) { if ((Read-Shared $S.Log) -match 'Starting minecraft server version (\S+)') { return $Matches[1] } }

        $silent = New-Updating 1 'Silent test'; $planned = New-Updating 2 'Planned test'; $empty = New-Updating 3 'Empty test'
        Set-Setting 1 'warnminutes' '1'
        Set-Setting 2 'warnminutes' '3'; Set-Setting 2 'restartcrontab' '1'
        # The first two servers can't open their query port, because this test holds it. WindowsGSM gets no answer
        # about their players, as with a game that has no query at all.
        $held = foreach ($port in $ports[1], $ports[2]) {
            $socket = New-Object System.Net.Sockets.Socket ([System.Net.Sockets.AddressFamily]::InterNetwork), ([System.Net.Sockets.SocketType]::Dgram), ([System.Net.Sockets.ProtocolType]::Udp)
            $socket.ExclusiveAddressUse = $true; $socket.Bind((New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Any), $port)); $socket
        }
        $unknown = [string][char]0x2013 + ' / 10'

        Step 'An update while the servers run' {
            # The planned restart of the second server falls a few minutes after the moment Auto update looks
            $restart = (Get-Date).AddMinutes(34)
            Set-Setting 2 'crontabformat' ($restart.ToString('m HH', [cultureinfo]::InvariantCulture) + ' * * *')
            Start-Wgsm
            $from = (Wgsm-Log).Length
            Start-Server $planned; Start-Server $silent; Start-Server $empty
            foreach ($server in $planned, $silent, $empty) { Wait-Ready $server }
            $rows = Wait-Until { (Row-Has $silent.Name $unknown) -and (Row-Has $planned.Name $unknown) -and (Row-Has $empty.Name '0 / 10') } 120
            Shot 'auto-update-waiting'
            Report ([bool]$rows -and (Version $silent) -eq $old -and (Version $planned) -eq $old -and (Version $empty) -eq $old) "Three servers run $old. Two don't tell their players, one is empty"

            # What each server writes into its chat. Its log starts anew with the restart, so it is read while it happens.
            $inChat = @{ 1 = @(); 2 = @(); 3 = @() }
            $done = Wait-Until {
                foreach ($server in $silent, $planned, $empty) {
                    $log = Read-Shared $server.Log
                    $said = @([regex]::Matches($log, '\[Server\] Server restarts in [^\r\n]*') | ForEach-Object { $_.Value })
                    if ($log -match "Starting minecraft server version $([regex]::Escape($old))" -and $said.Count -gt $inChat[$server.Id].Count) { $inChat[$server.Id] = $said; Write-Host ("{0:HH:mm:ss} {1} has in its chat: {2}" -f (Get-Date), $server.Name, ($said -join ' / ')) }
                }
                $text = (Wgsm-Log).Substring($from)
                ([regex]::Matches($text, "Server: Updated \($([regex]::Escape($new))\)")).Count -ge 3 -and $text -match '\[#2\] Server: Restarted \| Scheduled restart' -and (Version $silent) -eq $new -and (Version $empty) -eq $new -and (Version $planned) -eq $new
            } (42 * 60)
            # Nothing may follow: no second restart, no late warning
            Start-Sleep 150
            Shot 'auto-update-done'
            $text = (Wgsm-Log).Substring($from); Write-Host $text
            function Lines([int]$Id, [string]$Pattern) { return @([regex]::Matches($text, "\[#$Id\] $Pattern[^\r\n]*") | ForEach-Object { $_.Value }) }
            Report ([bool]$done) "All three servers run $new after the update: $(Version $silent), $(Version $planned), $(Version $empty)"

            $warned = @(Lines 1 'Players warned: ')
            Report ((Lines 1 "Checking: Version \($([regex]::Escape($old))\) => \($([regex]::Escape($new))\)").Count -eq 1 -and $warned.Count -eq 1 -and $warned[0] -match 'say Server restarts in 1 minute$' -and $inChat[1].Count -eq 1 -and $inChat[1][0] -match 'in 1 minute$') "Players unknown: the server is warned once, one minute before, and the text is in its chat (log: $($warned.Count), chat: $($inChat[1].Count))"
            Report ((Lines 1 "Server: Updated \($([regex]::Escape($new))\)").Count -eq 1 -and (Row-Has $silent.Name 'Started') -and [bool](Server-Process 1)) 'Players unknown: after the minute the server is updated and runs again'

            Report ((Lines 3 'Players warned: ').Count -eq 0 -and $inChat[3].Count -eq 0 -and (Lines 3 "Server: Updated \($([regex]::Escape($new))\)").Count -eq 1 -and (Row-Has $empty.Name 'Started') -and [bool](Server-Process 3)) 'Empty server: updated at once, without a warning'

            $warned = @(Lines 2 'Players warned: ')
            Report ((Lines 2 ('\[NOTICE\] An update is waiting\. The planned restart at ' + $restart.ToString('HH:mm', [cultureinfo]::InvariantCulture))).Count -eq 1) 'Planned restart close by: the update waits for it, and the log says so once'
            Report ($warned.Count -eq 1 -and $warned[0] -match 'say Server restarts in 3 minutes$' -and $inChat[2].Count -eq 1 -and $inChat[2][0] -match 'in 3 minutes$') "Planned restart close by: the players read one warning, the one of the planned restart (log: $($warned.Count), chat: $($inChat[2].Count))"
            Report ((Lines 2 'Action: Restart').Count -eq 1 -and (Lines 2 'Action: Update \| Auto update').Count -eq 1 -and (Lines 2 "Server: Updated \($([regex]::Escape($new))\)").Count -eq 1 -and (Lines 2 'Server: Restarted \| Scheduled restart').Count -eq 1 -and (Row-Has $planned.Name 'Started') -and [bool](Server-Process 2)) 'Planned restart close by: one restart, and it installs the update'
        }
        Step 'Stop' {
            foreach ($server in $silent, $planned, $empty) { Stop-Server $server "stop after the update" }
        }
        foreach ($socket in $held) { $socket.Close() }
    }

    'FiveM' {
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game 'Grand Theft Auto V Dedicated Server (FiveM)' 'FiveM test' -Embed }
        if (-not $script:Id) { break }
        $files = "$Work\servers\$Id\serverfiles"; $version = "$files\FiveM-version.txt"
        $s = @{ Id = $Id; Name = 'FiveM test' }
        Step 'Update' {
            $build = Get-Content $version
            Report ($build -match '^\d{4,}$' -and (Test-Path "$files\cfx-server-data-master\resources")) "Build $build is installed"
            Update-Server $s
            Report ((Get-Content $version) -eq $build) 'An up-to-date server stays as it is'
            Set-Content $version '7290-a654bcc2adfa27c4e020fc915a1a6343c3b4f921'; Remove-Item "$files\server\FXServer.exe"
            Update-Server $s
            Report ((Get-Content $version) -eq $build -and (Test-Path "$files\server\FXServer.exe")) 'An old version is updated'
            Set-Content $version '99999'
            Update-Server $s
            Report ((Get-Content $version) -eq '99999') 'A newer version is kept'
            Set-Content $version $build
        }
        # Without a license key from Cfx.re the server ends by itself. How far it comes shows that the files are complete.
        Step 'Start' {
            $from = (Wgsm-Log).Length
            Select-Server $s.Name; Click 'button_Start'
            Report ([bool](Wait-Log $Id 'Server: Started' $from 60)) 'FiveM starts'
            Wait-Until { (Console-Text) -match 'license key|sv_licenseKey' } 90 | Out-Null
            Shot 'fivem'; $text = Console-Text; Write-Host $text
            Report ($text -match 'license') 'FiveM loads and asks for its license key'
        }
    }

    'PocketMine' {
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game 'Minecraft: Pocket Edition Server (PocketMine-MP)' 'PocketMine test' -Embed }
        if (-not $script:Id) { break }
        $files = "$Work\servers\$Id\serverfiles"
        $s = @{
            Id = $Id; Name = 'PocketMine test'; Log = "$files\server.log"
            Ready = { (Console-Text) -match 'Done \(' }
            Tail = { Write-Host (Console-Text) }
            Saved = { param($since) $f = Newest "$files\worlds"; $f -and $f.LastWriteTime -ge $since }
        }
        Test-Common $s
        Step 'Warn players' { Test-Warning $s 'warning with console' 'Server\] Server restarts in 1 minute' }
        Step 'The command field after a WindowsGSM restart' {
            Start-Server $s; Restart-WgsmOnly; Select-Server $s.Name
            Report (-not (Find 'textbox_servercommand').Current.IsEnabled) 'It is locked, the console is out of reach'
            Stop-Server $s 'stop after that'
        }
        Step 'A running server does not go into the archive' {
            Start-Server $s
            Click-Menu 'Servers' 'Archive server'; Answer $true
            Report ((Row-Has $s.Name 'Started') -and -not (Get-Setting $Id 'archived')) 'It stays in the list'
            Stop-Server $s 'stop after that'
        }
        Step 'Update' {
            $phar = (Get-FileHash "$files\PocketMine-MP.phar").Hash
            Update-Server $s
            Report ((Get-FileHash "$files\PocketMine-MP.phar").Hash -eq $phar -and (Wgsm-Log) -match 'Server: Updated \(\d{4,}\)') 'The version is recognized'
            Start-Server $s; Stop-Server $s 'stop after an update'
        }
        # Bedrock servers from 1.26.5x on no longer answer the old status question. PocketMine-MP still does, so the
        # question that WindowsGSM asks Bedrock servers is checked against it.
        Step 'The status question of Bedrock against a real server' {
            Start-Server $s
            $port = Get-Setting $Id 'serverport'; $address = Get-Setting $Id 'serverip'
            $answer = (& dotnet run --project "$PSScriptRoot\..\Helpers" -c Release -- raknet $address $port 2>&1 | Out-String)
            Write-Host $answer.Trim()
            Report ($answer -match 'RakNet answer: \d+\s*/\s*\d+') 'PocketMine-MP answers the status question that WindowsGSM asks Bedrock servers'
            Stop-Server $s 'stop after the status question'
        }
    }

    # ATM10 itself is only available from CurseForge. A pack with the same layout and a real NeoForge goes through the same steps.
    'ATM10' {
        $env:JAVA_HOME = $env:JAVA_HOME_21_X64
        $maven = 'https://maven.neoforged.net/releases/net/neoforged/neoforge'
        $build = ([xml](Invoke-WebRequest "$maven/maven-metadata.xml" -UseBasicParsing).Content).metadata.versioning.versions.version | Where-Object { $_ -match '^21\.1\.\d+$' } | Sort-Object { [version]$_ } | Select-Object -Last 1
        New-Item -ItemType Directory -Force "$Work\pack\mods", "$Work\pack\config" | Out-Null
        Invoke-WebRequest "$maven/$build/neoforge-$build-installer.jar" -OutFile "$Work\pack\neoforge-$build-installer.jar" -UseBasicParsing
        Set-Content "$Work\pack\startserver.bat" "@echo off`r`nset NEOFORGE_VERSION=$build"
        Set-Content "$Work\pack\user_jvm_args.txt" '-Xmx3G'
        Set-Content "$Work\pack\config\test.toml" 'a = 1'
        Compress-Archive "$Work\pack\*" "$Work\ServerFiles-9.9.zip"
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game 'Minecraft: All the Mods 10 (ATM10)' 'ATM10 test' -Agree }
        if (-not $script:Id) { break }
        $files = "$Work\servers\$Id\serverfiles"; $log = "$files\logs\latest.log"
        function Server-Process([int]$Id) {
            $owner = (Get-NetTCPConnection -State Listen -LocalPort 25565 -ErrorAction SilentlyContinue | Select-Object -First 1).OwningProcess
            if ($owner) { return Get-CimInstance Win32_Process -Filter "ProcessId=$owner" }
        }
        $s = @{
            Id = $Id; Name = 'ATM10 test'; Log = $log
            Ready = { (Read-Shared $log) -match 'Done \(' }
            Tail = { Write-Host ((Read-Shared $log) -split "`n" | Select-Object -Last 15 | Out-String) }
            Saved = { param($since) (Read-Shared $log) -match 'Saved the game' -and (Get-Item "$files\world\level.dat").LastWriteTime -ge $since }
        }
        Test-Common $s
        Step 'Warn players' { Test-Warning $s 'warning with console' '\[Server\] Server restarts in 1 minute' }
    }

    # Any other game from the install list: install, start, answer, stop, start again, stop after a WindowsGSM restart
    default {
        if ($Game -match 'SCP') {
            # LocalAdmin asks for the EULA at its first start and waits for the answer. The test machine agrees this way.
            $env:ACCEPT_SCPSL_EULA = '1'
        }
        if ($Game -match 'Java Edition') {
            # Java runs from outside the server folder
            $env:JAVA_HOME = (Get-ChildItem env:JAVA_HOME_*_X64 | Sort-Object { [int]($_.Name -replace '\D+(\d+)_X64', '$1') } | Select-Object -Last 1).Value
            Write-Host "Java: $env:JAVA_HOME"
            function Server-Process([int]$Id) { return Get-CimInstance Win32_Process -Filter "Name='java.exe'" | Select-Object -First 1 }
        }
        Start-Wgsm
        Step 'Install' { $script:Id = Install-Game $Game 'Test server' -Agree:($Game -match 'Bedrock|Java Edition') -Minutes 90 }
        if (-not $script:Id) { break }
        # Steam runs the installers a game brings along (DirectX, Visual C++). SteamCMD leaves that to the admin, and so does this test machine.
        Step 'Installers the game brings along' {
            $files = "$Work\servers\$Id\serverfiles"
            $found = @()
            $found += Get-ChildItem "$files\Engine\Extras\Redist" -Recurse -Filter *PrereqSetup_x64.exe -ErrorAction SilentlyContinue
            $found += Get-ChildItem "$files\_CommonRedist" -Recurse -Include DXSETUP.exe, vc_redist.x64.exe, vcredist_x64.exe -ErrorAction SilentlyContinue
            if (-not $found) { Write-Host 'None.' }
            foreach ($installer in $found) {
                $switches = if ($installer.Name -eq 'DXSETUP.exe') { '/silent' } elseif ($installer.FullName -match '\\2010\\') { '/q /norestart' } else { '/quiet /norestart' }
                $run = Start-Process $installer.FullName -ArgumentList $switches -PassThru
                $ended = $run.WaitForExit(600000)
                Write-Host "$($installer.FullName.Substring($files.Length + 1)) $switches -> $(if ($ended) { "exit code $($run.ExitCode)" } else { 'still running after 10 minutes' })"
            }
            if ($Game -match 'ARK') {
                # ARK needs X3DAudio1_7.dll and XAPOFX1_5.dll from the DirectX runtime of June 2010 and brings no installer for it
                & choco install directx --no-progress -y 2>&1 | Select-Object -Last 4 | ForEach-Object { Write-Host "  $_" }
                Write-Host "X3DAudio1_7.dll is there: $(Test-Path "$env:WINDIR\System32\X3DAudio1_7.dll")"
            }
            # The files a server signs in to Steam with, as the game brought them and as SteamCMD has them
            foreach ($folder in "$files", "$files\bin", "$Work\bin\steamcmd") {
                Get-ChildItem "$folder\*" -File -Include steamclient*.dll, tier0_s*.dll, vstdlib_s*.dll, steam_api*.dll -ErrorAction SilentlyContinue |
                    ForEach-Object { Write-Host "  $($_.FullName.Substring($Work.Length + 1)): version $($_.VersionInfo.FileVersion), $($_.Length) bytes" }
            }
            Write-Host "steam_appid.txt before the first start: $(if (Test-Path "$files\steam_appid.txt") { (Get-Content "$files\steam_appid.txt" -Raw).Trim() } else { 'missing' })"
            if ($Game -eq 'Insurgency Dedicated Server') {
                # srcds ends in the second it starts, with exit code -1 and no message. Started by hand, without WindowsGSM:
                Write-Host "Programs: $((Get-ChildItem "$files\*.exe" | ForEach-Object { "$($_.Name) ($([ServerWindows]::Kind($_.FullName)))" }) -join ', '); bin has $(@(Get-ChildItem "$files\bin" -Filter *.dll -ErrorAction SilentlyContinue).Count) DLLs, bin\x64 has $(@(Get-ChildItem "$files\bin\x64" -Filter *.dll -ErrorAction SilentlyContinue).Count)"
                Write-Host "32 bit parts: $(('bin\dedicated.dll', 'bin\engine.dll', 'bin\tier0.dll', 'bin\vstdlib.dll', 'bin\steam_api.dll', 'insurgency\bin\server.dll' | ForEach-Object { "$_ $(if (Test-Path "$files\$_") { (Get-Item "$files\$_").Length } else { 'missing' })" }) -join ', ')"
                # Once more as a program starts it that reads the exit code itself, with the engine's own log
                $info = New-Object Diagnostics.ProcessStartInfo "$files\srcds.exe", '-console -condebug -nominidumps -game insurgency -port 27015 -maxplayers 8 +map "market skirmish"'
                $info.WorkingDirectory = $files; $info.UseShellExecute = $false
                $direct = [Diagnostics.Process]::Start($info)
                if ($direct.WaitForExit(30000)) { Write-Host "By hand, srcds.exe with its own window: ended with exit code $($direct.ExitCode) after $([int]($direct.ExitTime - $direct.StartTime).TotalMilliseconds) ms" }
                else { Write-Host 'By hand, srcds.exe with its own window: still runs after 30 seconds'; [ServerWindows]::List([int[]]@($direct.Id)) | ForEach-Object { Write-Host $_ }; $direct.Kill(); $direct.WaitForExit(10000) | Out-Null }
                Get-Content "$files\insurgency\console.log" -ErrorAction SilentlyContinue | Select-Object -Last 15 | ForEach-Object { Write-Host "    $($_.Substring(0, [math]::Min(190, $_.Length)))" }
                Get-ChildItem $files -Recurse -Include *.mdmp, *.dmp -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  dump: $($_.FullName.Substring($files.Length + 1)), $($_.Length) bytes" }
                Windows-Errors
                foreach ($program in @(Get-ChildItem "$files\srcds*.exe")) {
                    $out = "$files\by-hand-out.txt"; $err = "$files\by-hand-err.txt"
                    $run = Start-Process $program.FullName -ArgumentList '-console -game insurgency -port 27015 -maxplayers 8 +map "market skirmish"' -WorkingDirectory $files -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
                    $ended = $run.WaitForExit(30000)
                    Write-Host "By hand, $($program.Name): $(if ($ended) { "ended with exit code $($run.ExitCode)" } else { 'still runs after 30 seconds' })"
                    Get-Content $out, $err -ErrorAction SilentlyContinue | Select-Object -Last 15 | ForEach-Object { Write-Host "    $($_.Substring(0, [math]::Min(190, $_.Length)))" }
                    if (-not $ended) { [ServerWindows]::List([int[]]@($run.Id)) | ForEach-Object { Write-Host $_ }; $run.Kill(); $run.WaitForExit(10000) | Out-Null }
                    Windows-Errors
                }
            }
            if ($Game -match '7 Days') {
                # The server signs in at Epic at every start. Since December 2026 Epic refuses new servers on and off
                # ("Failed creating DeviceId", "NoLoginTicket"), and the server then ends itself after a few seconds, with and
                # without WindowsGSM. Started by hand once to see what Epic says today:
                $logFile = "$files\by-hand.txt"; Remove-Item $logFile -ErrorAction SilentlyContinue
                $run = Start-Process "$files\7DaysToDieServer.exe" -ArgumentList "-logfile `"$logFile`" -quit -batchmode -nographics -configfile=serverconfig.xml -dedicated" -WorkingDirectory $files -PassThru
                $ended = $run.WaitForExit(60000)
                Write-Host "By hand, as WindowsGSM starts it: $(if ($ended) { "ended with exit code $($run.ExitCode)" } else { 'still runs after 60 seconds' }), log has $(if (Test-Path $logFile) { (Get-Item $logFile).Length } else { 'no' }) bytes"
                $lines = @(if (Test-Path $logFile) { Get-Content $logFile })
                $lines | Where-Object { $_ -match '\[EOS\]|NoLoginTicket|Error starting|StartGame done|GameServer\.LogOn' -and $_ -notmatch 'password|token|secret' } | Select-Object -First 14 | ForEach-Object { Write-Host "    $($_.Substring(0, [math]::Min(230, $_.Length)))" }
                if (-not $ended) { $run.Kill(); $run.WaitForExit(10000) | Out-Null }
                Windows-Errors
                if ($lines -match 'NoLoginTicket|Failed creating DeviceId') {
                    # What server owners do meanwhile: without the sign-in at Epic, for players on Steam only.
                    # WindowsGSM starts and stops the server the same way in both cases.
                    $platform = "$files\platform.cfg"
                    $text = @(if (Test-Path $platform) { Get-Content $platform }) | Where-Object { $_ -notmatch '^\s*(crossplatform|serverplatforms)\s*=' }
                    Set-Content $platform (@($text) + 'crossplatform=NONE' + 'serverplatforms=Steam,LAN')
                    $config = Get-Content "$files\serverconfig.xml" -Raw
                    foreach ($name in 'EACEnabled', 'ServerAllowCrossplay') {
                        if ($config -match "name=`"$name`"") { $config = $config -replace "(<property\s+name=`"$name`"\s+value=`")[^`"]*", '${1}false' }
                        else { $config = $config -replace '</ServerSettings>', "`t<property name=`"$name`" value=`"false`" />`r`n</ServerSettings>" }
                    }
                    Set-Content "$files\serverconfig.xml" $config -NoNewline
                    Write-Host "Epic refuses the sign-in today. The test goes on without it: platform.cfg now says $((Get-Content $platform | Where-Object { $_ -match '^\w+=' }) -join ', ')"
                }
                # What the Telnet console of the game says, and whether "shutdown" there ends the server. By hand, without WindowsGSM.
                $settings = @{}; ([xml](Get-Content "$files\serverconfig.xml" -Raw)).ServerSettings.property | ForEach-Object { $settings[$_.name] = $_.value }
                Write-Host "Telnet in serverconfig.xml: enabled=$($settings.TelnetEnabled), port=$($settings.TelnetPort), password set=$([bool]$settings.TelnetPassword)"
                $run = Start-Process "$files\7DaysToDieServer.exe" -ArgumentList "-logfile `"$logFile`" -quit -batchmode -nographics -configfile=serverconfig.xml -dedicated" -WorkingDirectory $files -PassThru
                $listens = $false
                foreach ($second in 1..150) {
                    if ($run.HasExited) { break }
                    if (Get-NetTCPConnection -State Listen -LocalPort ([int]$settings.TelnetPort) -ErrorAction SilentlyContinue | Where-Object { $_.OwningProcess -eq $run.Id }) { $listens = $true; break }
                    Start-Sleep 1
                }
                Write-Host "By hand for Telnet: $(if ($run.HasExited) { "ended with exit code $($run.ExitCode)" } elseif ($listens) { "listens on $($settings.TelnetPort) after $second seconds" } else { 'does not listen after 150 seconds' })"
                if ($listens) {
                    Start-Sleep 20
                    $client = New-Object Net.Sockets.TcpClient
                    try {
                        $client.Connect('127.0.0.1', [int]$settings.TelnetPort); $stream = $client.GetStream(); $buffer = New-Object byte[] 4096
                        $say = { param($text, $shown) $bytes = [Text.Encoding]::UTF8.GetBytes("$text`r`n"); $stream.Write($bytes, 0, $bytes.Length); $stream.Flush(); Write-Host "    > $shown" }
                        $hear = { param($ms) $until = (Get-Date).AddMilliseconds($ms); $all = ''
                            while ((Get-Date) -lt $until) {
                                $stream.ReadTimeout = [math]::Max(100, [int]($until - (Get-Date)).TotalMilliseconds)
                                try { $n = $stream.Read($buffer, 0, $buffer.Length) } catch { break }
                                if ($n -le 0) { $all += '[closed]'; break }
                                $all += [Text.Encoding]::UTF8.GetString($buffer, 0, $n)
                            }
                            if ($settings.TelnetPassword) { $all = $all.Replace($settings.TelnetPassword, '***') }
                            ($all -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -First 14) | ForEach-Object { Write-Host "    < $($_.Substring(0, [math]::Min(170, $_.Length)))" } }
                        & $hear 2500
                        if ($settings.TelnetPassword) { & $say $settings.TelnetPassword '(the password)'; & $hear 2500 }
                        & $say 'shutdown' 'shutdown'; & $hear 8000
                    } catch { Write-Host "    Telnet by hand failed: $_" } finally { $client.Dispose() }
                    $ended = $run.WaitForExit(60000)
                    Write-Host "By hand, after shutdown on Telnet: $(if ($ended) { "ended with exit code $($run.ExitCode)" } else { 'still runs after 60 seconds' })"
                }
                if (-not $run.HasExited) { $run.Kill(); $run.WaitForExit(10000) | Out-Null }
            }
            if ($Game -match 'BlackWake') {
                # Started by hand after an install, the game trips over the Admin.txt it just created, stays in its menu
                # and opens no port (run 52494337596). WindowsGSM puts Admin.txt and Mod.txt in place before the start.
                # So the first start below has to show the players, and the files must not be there yet.
                Write-Host "Admin.txt and Mod.txt before the first start: $(Test-Path "$files\Admin.txt"), $(Test-Path "$files\Mod.txt")"
            }
        }
        if ($Game -match 'SCP') {
            # Without it LocalAdmin asks at its first start whether the settings are right
            Set-Setting $Id 'serverparam' '--useDefault'
            Write-Host "Start parameters: $(Get-Setting $Id 'serverparam')"
        }
        $s = @{
            Id = $Id; Name = 'Test server'
            Tail = { Write-Host (((Console-Text) -split "`n" | Where-Object { $_ -notmatch 'password|token' } | Select-Object -Last 40) -join "`n") }
            Saved = { $true }
        }
        # Games whose class names a way to ask for the players have to show them. Others only have to stay up.
        $class = Get-ChildItem "$PSScriptRoot\..\..\WindowsGSM\GameServer" -Recurse -Filter *.cs | Where-Object { (Get-Content $_.FullName -Raw) -match ('FullName = "' + [regex]::Escape($Game) + '"') } | Select-Object -First 1
        $asks = $class -and ((Get-Content $class.FullName -Raw) -notmatch 'QueryMethod\s*=\s*null')
        if ($Game -match 'Bedrock') {
            # Bedrock 1.26.5x and later only speak NetherNet and answer no status question (transport=raknet is refused).
            # The question WindowsGSM asks is checked against PocketMine-MP in the group 'PocketMine'.
            $asks = $false
            Write-Host 'Current Bedrock servers answer no status question. The players column stays empty for them.'
        }
        if ($Game -match 'Barotrauma') {
            # A Barotrauma server that is not public opens no query port (seen in four runs). The step for a public server below asks.
            $asks = $false
            Write-Host 'Barotrauma only opens its query port as a public server. The step for a public server checks the players.'
        }
        if ($Game -match 'Mordhau') {
            # The current Mordhau server registers with PlayFab, loads no Steam part and opens no query port (seen in three runs,
            # with and without -MultiHome). Nothing answers the question its class asks.
            $asks = $false
            Write-Host 'The current Mordhau server opens no query port. The players column stays empty for it.'
        }
        Write-Host "Class: $($class.Name), asks for players: $asks"
        $script:Up = $null; $script:Open = $null
        $s.Ready = {
            if (-not (Row-Has $s.Name 'Started')) { throw 'Not started.' }
            if (Players) { return $true }
            if (-not $script:Up) { $script:Up = Get-Date }
            $waited = ((Get-Date) - $script:Up).TotalSeconds
            if ($asks -and -not $script:Asked) { return $waited -gt 480 }
            # A server that has opened no port yet is still loading. Stopping it then says nothing about a stop while it runs.
            if (-not $script:Open -and (Listens $Id)) { $script:Open = Get-Date }
            if ($script:Open) { return $waited -gt 90 -and ((Get-Date) - $script:Open).TotalSeconds -gt 45 }
            return $waited -gt 480
        }
        if ($Game -match 'Heat|Reign') {
            # Both answer queries while they still load, and a /shutdown typed in that time is lost.
            # Their console says "Type /shutdown to shut down the server." once they are up.
            $script:BaseReady = $s.Ready
            $s.Ready = {
                if (-not (& $script:BaseReady)) { return $false }
                $wrapper = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\servers\$Id\*" -and [ServerWindows]::Kind($_.ExecutablePath) -eq 3 }) | Select-Object -First 1
                if (-not $wrapper) { return $true }
                if ($script:LoadingSince -ne $wrapper.ProcessId) { $script:LoadingSince = $wrapper.ProcessId; $script:LoadingFrom = Get-Date }
                $screen = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\ConsoleScreen.ps1" -ProcessId $wrapper.ProcessId -Lines 200 2>&1 | Out-String)
                if ($screen -match 'Type /shutdown') { return $true }
                if (((Get-Date) - $script:LoadingFrom).TotalSeconds -gt 420) { Write-Host 'The console never said that the server is up.'; return $true }
                return $false
            }
        }
        Step 'Start and stop' {
            Start-Server $s; Shot 'running'; & $s.Tail; Find-Query $Id
            # Waited eight minutes once. The later starts do not wait that long again.
            $script:Asked = $true
            # A stopped or crashed server shows "0 / limit" too, so the row has to say Started as well
            if ($asks) {
                $shown = Players; Report ([bool]$shown -and (Row-Has $s.Name 'Started')) "$Game shows its players: $shown"
                # Why a running server gives no answer often stands in its own log, for example a failed sign-in at Steam
                if (-not $shown) { Game-Logs $Id (Get-Date) }
            } else { Report $true "$Game runs. Its class has no way to ask for players." }
            if ($Game -match 'Reign Of Kings|Heat') {
                Get-ChildItem "$Work\servers\$Id\serverfiles" -Recurse -Filter ServerSettings.cfg -ErrorAction SilentlyContinue | ForEach-Object {
                    Write-Host "Settings file: $($_.FullName.Substring($_.FullName.IndexOf('serverfiles')))"
                    Get-Content $_.FullName | Where-Object { $_ -match "^\s*(version|serverName|portNumber|steamAuthPort|bindIP|maxPlayers)\b" } | ForEach-Object { Write-Host "  $_" }
                }
            }
            Stop-Server $s 'stop'
        }
        Step 'Picked up after a WindowsGSM restart' { $script:Up = $null; $script:Open = $null; Start-Server $s; $players = Players; Restart-WgsmOnly; Check-PickedUp $s $players; Shot 'picked-up'; Find-Query $Id; Stop-Server $s 'stop when picked up' }
        # The other way to run a server: its console inside WindowsGSM. Also shows what the server wrote.
        Step 'With the console inside WindowsGSM' {
            Embed-Console $Id $s.Name
            if ((Get-Setting $Id 'embedconsole') -ne '1') { return }
            $script:Up = $null; $script:Open = $null; Start-Server $s; Shot 'embedded'; & $s.Tail; Find-Query $Id; Stop-Server $s 'stop with the console inside WindowsGSM'
        }
        # Games whose console takes a chat command. The console inside WindowsGSM shows what the server made of it.
        # A game only gets a warning command in its class once this step has passed for it.
        # These passed on 2026-12-29. The proof is what their server writes when it says the line.
        $proof = if ($Game -match 'Counter-Strike: (Global Offensive|Source)|Day of Defeat: Source|Half-Life 2: Deathmatch|Left 4 Dead 2|No More Room in Hell|Team Fortress 2|Zombie Panic') { 'Console: Server restarts in 1 minute' }
            elseif ($Game -match 'Counter-Strike: (1\.6|Condition Zero)|^Day of Defeat Dedicated|Deathmatch Classic|Opposing Force|Ricochet|Team Fortress Classic') { '(?m)^<[^>]+> Server restarts in 1 minute' }
            elseif ($Game -match 'Vintage Story') { 'Message to all in group 0: .*Server restarts in 1 minute' }
        # Not passed yet: Insurgency does not start on these machines, Source SDK Base 2013 is not in the list of games.
        # Bedrock takes "say" without a word and writes nothing, so only a player could tell. Rust has no console inside WindowsGSM.
        $tryCommand = if ($Game -match '^Insurgency Dedicated|Source SDK') { 'say {message}' }
        if (($proof -or $tryCommand) -and (Get-Setting $Id 'embedconsole') -eq '1') {
            Step 'Warn players' {
                if ($tryCommand) { Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting $Id 'warncommand' $tryCommand; Start-Wgsm; Write-Host "Command tried for this game: $tryCommand"; $proof = 'Console: Server restarts in 1 minute' }
                $s.Said = { Console-Text }
                $script:Up = $null; $script:Open = $null
                Test-Warning $s 'warning with the console inside WindowsGSM' $proof -Ahead 6
            }
        }
        if ($Game -match 'Barotrauma') {
            # The settings template makes the server private, and a private Barotrauma server opens no query port
            Step 'Players as a public server' {
                $settings = "$Work\servers\$Id\serverfiles\serversettings.xml"
                $text = Get-Content $settings -Raw
                # The server writes the file anew in its own spelling, so the setting is looked for in both
                Write-Host "before: $((([regex]::Matches($text, '(?i)\b(?:is)?public="[^"]*"|\b\w*port\w*="[^"]*"')) | ForEach-Object { $_.Value }) -join ' ')"
                [IO.File]::WriteAllText($settings, ($text -replace '(?i)\b((?:is)?public)="[^"]*"', '$1="True"'))
                $script:Up = $null; $script:Open = $null; $script:Asked = $false
                Start-Server $s; Find-Query $Id
                Report ([bool](Players) -and (Row-Has $s.Name 'Started')) "Barotrauma as a public server shows its players: $(Players)"
                Stop-Server $s 'stop as a public server'
            }
        }
        if ($Game -match 'Bedrock') {
            # An update brings the whole server again. What the admin added or changed has to be there afterwards.
            Step 'An update keeps packs, settings and worlds' {
                $files = "$Work\servers\$Id\serverfiles"
                New-Item -ItemType Directory -Force "$files\behavior_packs\MyAddon", "$files\resource_packs\MyTextures" | Out-Null
                Set-Content "$files\behavior_packs\MyAddon\manifest.json" 'mine'; Set-Content "$files\resource_packs\MyTextures\manifest.json" 'mine'
                Add-Content "$files\server.properties" '# mine'
                $gamePack = Get-ChildItem "$files\behavior_packs" -Directory | Where-Object { $_.Name -ne 'MyAddon' } | Select-Object -First 1
                Set-Content "$($gamePack.FullName)\left-over.txt" 'from the old version'
                $world = @(Get-ChildItem "$files\worlds" -Recurse -File).Count
                Write-Host "Before: $world files in worlds, pack of the game: $($gamePack.Name)"
                Set-Content "$files\MCBE-version.txt" '1.0.0.0'
                Update-Server $s
                Report ((Get-Content "$files\MCBE-version.txt") -ne '1.0.0.0' -and (Test-Path "$files\bedrock_server.exe")) "The update installed $(Get-Content "$files\MCBE-version.txt")"
                Report ((Test-Path "$files\behavior_packs\MyAddon\manifest.json") -and (Test-Path "$files\resource_packs\MyTextures\manifest.json")) 'Packs that the admin added are still there'
                Report ((Test-Path "$($gamePack.FullName)\manifest.json") -and -not (Test-Path "$($gamePack.FullName)\left-over.txt")) 'A pack of the game is replaced as a whole'
                Report ((Get-Content "$files\server.properties" -Raw) -match '# mine' -and $world -gt 0 -and @(Get-ChildItem "$files\worlds" -Recurse -File).Count -ge $world) 'server.properties and the world are untouched'
                Report (-not (Test-Path "$files\__temp") -and -not (Test-Path "$files\__temp.old")) 'Nothing is left over from the update'
                $script:Up = $null; $script:Open = $null
                Start-Server $s; Stop-Server $s 'stop after the update'
            }
        }
    }
}

Stop-All
[IO.File]::WriteAllText("$Out\WindowsGSM.log", (Wgsm-Log))
Write-Host "`n$(Get-Content "$Out\result.txt" -Raw)"
if ($script:Failed) { Write-Host "$script:Failed checks failed."; exit 1 }
Write-Host 'All checks passed.'
exit 0 # SteamCMD leaves its own exit code behind

# Made by PapaGordon
# Starts real game servers through the WindowsGSM window and checks that they save when they are stopped.
# Meant for a throwaway Windows machine, see .github/workflows/real-servers.yml
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][ValidateSet('Minecraft', 'Zomboid', 'Valheim', 'GMod')][string]$Game,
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
        embedconsole = 1; showconsole = 0; cpupriority = 2; cpuaffinity = ''; autoscroll = 1; stoptimeout = ''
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
    if (-not (Wait-Until { Find 'button_Start' } 30)) { throw 'The main view did not load.' }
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

# Message boxes belong to Windows, so they are answered by their button number: 1 OK, 2 Cancel, 6 Yes, 7 No
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class Boxes
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
    public static void Close(IntPtr window) { PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero); }
    public static string Answer(int process, int button)
    {
        for (IntPtr box = IntPtr.Zero; (box = FindWindowEx(IntPtr.Zero, box, "#32770", null)) != IntPtr.Zero;)
        {
            int owner; GetWindowThreadProcessId(box, out owner);
            if (owner != process || GetDlgItem(box, button) == IntPtr.Zero) continue;
            var title = new StringBuilder(200); GetWindowText(box, title, 200);
            PostMessage(box, 0x111, (IntPtr)button, GetDlgItem(box, button));
            return title.Length > 0 ? title.ToString() : "(no title)";
        }
        return null;
    }
}
'@

function Answer([int]$Button) {
    $title = Wait-Until { [Boxes]::Answer($script:Wgsm.Id, $Button) } 15
    if (-not $title) { Shot "no-question-$Button"; throw 'WindowsGSM did not ask.' }
    Write-Host "Answered '$title' with $Button"
}

function Click-Menu([string]$Menu, [string]$Item) {
    function By-Name($In, [string]$Name) {
        $type = New-Object System.Windows.Automation.PropertyCondition $UIA::ControlTypeProperty, ([System.Windows.Automation.ControlType]::MenuItem)
        foreach ($m in $In.FindAll($Scope::Descendants, $type)) { if ($m.Current.Name -eq $Name) { return $m } }
    }
    $top = Wait-Until { By-Name $script:Window $Menu } 10
    if (-not $top) { throw "The menu $Menu is missing." }
    $top.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $entry = Wait-Until { By-Name $top $Item } 10
    if (-not $entry) { Shot "menu-$Menu"; throw "$Item is missing in $Menu." }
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

function Wgsm-Log { return Read-Shared ("$Work\logs\L{0:yyyyMMdd}.log" -f (Get-Date)) }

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

# The log of the run before still says "ready", so it only counts once the new process has written to it
function Wait-Ready([hashtable]$S) {
    $ready = Wait-Until {
        $process = Server-Process $S.Id
        if (-not $process -or -not (& $S.Ready)) { return $false }
        return -not $S.Log -or (Get-Item $S.Log).LastWriteTime -gt $process.CreationDate
    } 600
    if (-not $ready) { Shot "ready-$($S.Id)"; & $S.Tail; throw "$($S.Name) did not get ready." }
    Start-Sleep 5
}

function Check-Stopped([hashtable]$S, [string]$What, $Process, [int]$From, [datetime]$Since, [switch]$Restarted) {
    $done = Wait-Log $S.Id $(if ($Restarted) { 'Server: Restarted' } else { 'Server: Stopped' }) $From 400
    $seconds = [int]((Get-Date) - $Since).TotalSeconds
    $text = (Wgsm-Log).Substring($From)
    $forced = $text -match "\[#$($S.Id)\].*(did not close within|ended by force)"
    # Windows needs a moment to clear a process with a lot of memory after it has ended
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $alive = -not (Wait-Until { -not (Get-Process -Id $Process.ProcessId -ErrorAction SilentlyContinue) } 15)
    $gone = [math]::Round($watch.Elapsed.TotalSeconds, 1)
    $saved = & $S.Saved $Since
    Report ($done -and -not $forced -and -not $alive -and $saved) "$($S.Name), ${What}: finished=$([bool]$done) forced=$forced stillRunning=$alive (gone after ${gone}s) saved=$([bool]$saved) after ${seconds}s"
    if (-not ($done -and -not $forced -and $saved)) { Write-Host $text; & $S.Tail; Shot "fail-$($S.Id)-$($What -replace '\W+', '-')" }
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
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$Work\*" -or ($Game -eq 'Minecraft' -and $_.Name -eq 'java.exe') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

function Step([string]$Name, [scriptblock]$Action) {
    Write-Host "`n=== $Name"
    try { & $Action }
    catch {
        Report $false "${Name}: $_"
        # Clean start for the next step
        Stop-All
        Start-Sleep 2
        Start-Wgsm
    }
}

# Steps that every game goes through
function Test-Common([hashtable]$S) {
    Step 'Stop with console' { Start-Server $S; Shot "running-$($S.Id)"; Stop-Server $S 'stop' }
    Step 'Restart' { Start-Server $S; Stop-Server $S 'restart' 'button_Restart'; Wait-Ready $S; Stop-Server $S 'stop after restart' }
    Step 'Picked up after a WindowsGSM restart' { Start-Server $S; Restart-WgsmOnly; Shot "picked-up-$($S.Id)"; Stop-Server $S 'stop when picked up' }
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

function Newest([string]$Folder, [string]$Filter = '*') {
    return Get-ChildItem $Folder -Recurse -File -Filter $Filter -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
}

Copy-Item $Exe "$Work\WindowsGSM.exe" -Force
New-Item 'HKCU:\SOFTWARE\WindowsGSM' -Force | Out-Null
foreach ($value in @{ HardWareAcceleration = 'True'; UIAnimation = 'False'; DarkTheme = 'True'; StartOnBoot = 'False'; MinimizedOnStart = 'False'; RestartOnCrash = 'False'; ThemeColor = 'Cobalt'; Height = '1000'; Width = '1800'; DiscordBotAutoStart = 'False' }.GetEnumerator()) {
    Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' $value.Key $value.Value
}

switch ($Game) {
    'Minecraft' {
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

        $java = New-Minecraft 1 'Minecraft: Java Edition Server' 'Vanilla test' 25570
        $neo = New-Minecraft 2 'Minecraft: NeoForge' 'NeoForge test' 25571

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
            $port = @{ 1 = 25570; 2 = 25571 }[$Id]
            $owner = (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -First 1).OwningProcess
            if ($owner) { return Get-CimInstance Win32_Process -Filter "ProcessId=$owner" }
        }

        Start-Wgsm
        Shot 'main-dark'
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
            Start-Server $java
            Report (-not (Row-Has $java.Name 'Crashed')) 'Crashed is gone after the next start'
            Stop-Server $java 'stop after a crash'
        }
        Step 'Restart after a crash' {
            Stop-Process -Id $script:Wgsm.Id -Force; Set-Setting 1 'autorestart' '1'; Start-Wgsm
            Start-Server $java
            $old = (Server-Process 1).ProcessId; $from = (Wgsm-Log).Length
            Stop-Process -Id $old -Force
            Report ([bool](Wait-Log 1 'Server: Started \| Auto Restart' $from 60)) 'A crashed server is started again'
            if (-not (Wait-Until { $p = Server-Process 1; $p -and $p.ProcessId -ne $old } 120)) { throw 'No new process.' }
            Wait-Ready $java
            Report (Row-Has $java.Name 'Started') 'The list shows Started after the automatic restart'
            Stop-Server $java 'stop after the automatic restart'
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
            Report ($done -and -not (Server-Process 1) -and (Row-Has $java.Name 'Crashed') -and [regex]::Matches($text, 'Server: Started \| Auto Restart').Count -eq 2) 'After 3 crashes in a row the server stays off'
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
            Click 'button_Backup'; Answer 6
            $done = Wait-Log 1 'Server: (Backed up|Fail)' $from 300
            $file = Get-ChildItem "$Work\backups\1" -Filter '*.zip'
            Report ($done -and (Wgsm-Log).Substring($from) -match 'Server: Backed up' -and @($file).Count -eq 1) "Backup is written: $($file.Name), $([int]($file.Length / 1MB)) MB"

            # One changed, one new and one damaged file
            Set-Content $marker 'after'; Set-Content $extra 'new'; Set-Content "$($java.Files)\world\level.dat" 'broken'
            $from = (Wgsm-Log).Length
            Click-Menu 'Actions' 'Restore backup'; Start-Sleep 2; Shot 'restore'; Click 'button_RestoreBackup'; Answer 6
            $done = Wait-Log 1 'Server: (Restored|Fail)' $from 300
            Report ($done -and (Get-Content $marker) -eq 'before' -and -not (Test-Path $extra) -and (Get-FileHash "$($java.Files)\world\level.dat").Hash -eq $level) 'Restore brings the world back as it was'
            Write-Host (Wgsm-Log).Substring($from)
            Report (-not (Get-ChildItem "$Work\servers\1" -Recurse -Filter '*before-restore*')) 'Restore leaves nothing behind'
            Start-Sleep 1; Start-Server $java; Stop-Server $java 'stop after a restore'
        }
        Step 'Closing WindowsGSM' {
            Start-Server $neo
            $process = Server-Process 2; $since = Get-Date
            [Boxes]::Close([IntPtr]$script:Window.Current.NativeWindowHandle)
            Answer 1
            $closed = $script:Wgsm.WaitForExit(200000)
            Report ($closed -and -not (Get-Process -Id $process.ProcessId -ErrorAction SilentlyContinue) -and (& $neo.Saved $since)) 'Closing WindowsGSM saves and stops the server first'
        }
        Step 'Light theme' { Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' DarkTheme 'False'; Start-Wgsm; Select-Server $java.Name; Shot 'main-light' }
        Step 'Delete a server' {
            $from = (Wgsm-Log).Length
            Click-Menu 'Servers' 'Delete server'; Answer 7; Start-Sleep 2
            Report (Test-Path "$Work\servers\1\configs\WindowsGSM.cfg") 'No in the question keeps the server'
            Click-Menu 'Servers' 'Delete server'; Answer 6
            $done = Wait-Log 1 'Server: (Deleted|Fail)' $from 120
            Report ($done -and -not (Test-Path "$Work\servers\1") -and (Test-Path "$($neo.Files)\world\level.dat") -and @(Get-ChildItem "$Work\backups\1" -Filter '*.zip').Count -eq 1) 'Deleting removes only this server, its backups stay'
            Report (-not (Row-Has $java.Name 'Stopped')) 'The deleted server is gone from the list'
        }
    }

    'Zomboid' {
        New-Server 1 'Project Zomboid Dedicated Server' 'Zomboid test' 16261 16261 'Muldraugh, KY' "-Xms3g -Xmx3g -servername wgsmtest -adminpassword $Password"
        Install-Steam 1 380870
        $home1 = "$Work\servers\1\Zomboid"; $log = "$home1\server-console.txt"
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
        Step 'Picked up with RCON' { Set-Rcon $Password; Start-Server $s; Restart-WgsmOnly; Stop-Server $s 'stop when picked up with RCON'; & $s.Tail }
        Step 'Picked up, RCON off' { Set-Rcon ''; Start-Server $s; Restart-WgsmOnly; Stop-Server $s 'stop when picked up without RCON'; & $s.Tail }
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
        Start-Wgsm
        Test-Common $s
    }

    # Takes its stop command through the console window, which WindowsGSM hides
    'GMod' {
        New-Server 1 'Garry''s Mod Dedicated Server' 'GMod test' 27015 27015 'gm_construct' '-nocrashdialog -tickrate 66 +gamemode sandbox +sv_lan 1'
        Install-Steam 1 4020
        $s = @{
            Id = 1; Name = 'GMod test'
            Ready = { (Row-Has 'GMod test' 'Started') -and (Row-Has 'GMod test' '0 / 10') }
            Tail = { Write-Host ((Read-Shared "$Work\servers\1\serverfiles\garrysmod\console.log") -split "`n" | Select-Object -Last 15 | Out-String) }
            Saved = { $true }
        }
        Start-Wgsm
        Test-Common $s
    }
}

Stop-All
[IO.File]::WriteAllText("$Out\WindowsGSM.log", (Wgsm-Log))
Write-Host "`n$(Get-Content "$Out\result.txt" -Raw)"
if ($script:Failed) { Write-Host "$script:Failed checks failed."; exit 1 }
Write-Host 'All checks passed.'

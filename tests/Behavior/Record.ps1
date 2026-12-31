# Plays the steps of Behavior.cs with a WindowsGSM.exe and writes down what it does. See README.md.
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][ValidateSet('Quick', 'AutoUpdate')][string]$Part, # Auto update only looks every 30 minutes
    [Parameter(Mandatory)][string]$Out,
    [string]$Work = 'C:\wgsm-behavior'
)

$ErrorActionPreference = 'Stop'
$notes = "$Work\behavior"
if (Test-Path $Work) { throw "$Work is already there." }
New-Item -ItemType Directory -Force $notes, $Out, "$Work\plugins\Behavior.cs" | Out-Null
Copy-Item $Exe "$Work\WindowsGSM.exe"
Copy-Item "$PSScriptRoot\Behavior.cs" "$Work\plugins\Behavior.cs\Behavior.cs"
Add-Type -OutputType ConsoleApplication -OutputAssembly "$Work\StandIn.exe" -TypeDefinition (Get-Content "$PSScriptRoot\StandIn.cs" -Raw)

$start = @{ backuponstart = 1; updateonstart = 1 }
$again = @{ autorestart = 1 }
$alert = @{ discordalert = 1 }
$servers = @{
    Quick = @{
        1 = @(); 2 = @($start); 3 = @(@{ embedconsole = 0 }); 4 = $start, $alert; 5 = @(@{ warnplayers = 1; warnminutes = '1' })
        6 = $start, $again, $alert; 7 = @($alert); 8 = $start, $again, $alert; 9 = @($alert)
        10 = $start, $alert, @{ restartonhang = 1 }; 11 = @($alert)
        18 = $again, $alert; 19 = $again, $alert; 20 = @($alert); 22 = $alert, @{ stoptimeout = 10 }
        24 = @(); 25 = @(); 26 = $alert, @{ updateonstart = 1 }; 27 = @(); 28 = @()
        30 = @(); 31 = @($again); 32 = @($alert); 33 = $again, $alert; 34 = $alert, @{ autostart = 1 }
        35 = $start, $alert, @{ autostart = 1 }; 36 = $again, $alert, @{ autostart = 1 }; 37 = @()
    }
    AutoUpdate = @{
        12 = $start, $alert, @{ autoupdate = 1 }; 13 = $alert, @{ autoupdate = 1 }
        14 = $alert, @{ autoupdate = 1; warnplayers = 1; warnminutes = '3' }; 15 = $alert, @{ autoupdate = 1; warnplayers = 1; warnminutes = '3' }
        16 = $again, $alert, @{ autoupdate = 1; warnplayers = 1; warnminutes = '3' }; 17 = $alert, @{ autoupdate = 1; warnplayers = 1; warnminutes = '1' }
    }
}[$Part]

foreach ($id in $servers.Keys) {
    $folder = "$Work\servers\$id"
    New-Item -ItemType Directory -Force "$folder\configs", "$folder\serverfiles" | Out-Null
    Copy-Item "$Work\StandIn.exe" "$folder\serverfiles\StandIn.exe"
    $settings = [ordered]@{
        servergame = 'Stand-in Server [Behavior.cs]'; servername = "Server $id"; serverip = '127.0.0.1'; serverport = 28000 + $id; serverqueryport = 28000 + $id
        servermap = 'map'; servermaxplayer = 10; servergslt = ''; serverparam = "number $id"
        autorestart = 0; autostart = 0; autoupdate = 0; updateonstart = 0; backuponstart = 0; restartonhang = 0; autofirewall = 0
        warnplayers = 0; warncommand = ''; warnminutes = ''; warntext = ''
        discordalert = 0; discordmessage = "Message $id"; discordwebhook = "http://localhost:8091/$id"
        restartcrontab = 0; crontabformat = '0 6 1 1 *'
        autostartalert = 1; autorestartalert = 1; autoupdatealert = 1; restartcrontabalert = 1; crashalert = 1; autoipupdatealert = 0; skipusersetup = 0; sendjoincodealert = 0
        embedconsole = 1; showconsole = 0; cpupriority = 2; cpuaffinity = ''; autoscroll = 1; consoledebug = 0; stoptimeout = ''
    }
    foreach ($more in $servers[$id]) { foreach ($key in $more.Keys) { $settings[$key] = $more[$key] } }
    [IO.File]::WriteAllLines("$folder\configs\WindowsGSM.cfg", ($settings.GetEnumerator() | ForEach-Object { '{0}="{1}"' -f $_.Key, $_.Value }))
}

New-Item 'HKCU:\SOFTWARE\WindowsGSM' -Force | Out-Null
Set-ItemProperty 'HKCU:\SOFTWARE\WindowsGSM' LookForUpdates 'False'

function Stop-Servers([int[]]$Ids) {
    Get-Process StandIn -ErrorAction SilentlyContinue | Where-Object { $path = $_.Path; $Ids | Where-Object { $path -like "$Work\servers\$_\*" } } | Stop-Process -Force
}

function Play([string]$Phase, [int]$Minutes) {
    Remove-Item "$notes\done" -ErrorAction SilentlyContinue
    Set-Content "$notes\phase" $Phase
    $script:Wgsm = Start-Process "$Work\WindowsGSM.exe" '/ForceStart' -WorkingDirectory $Work -PassThru
    $null = $script:Wgsm.Handle
    $end = (Get-Date).AddMinutes($Minutes)
    while (-not (Test-Path "$notes\done")) {
        if ($script:Wgsm.HasExited) { Add-Content "$notes\0.txt" "WindowsGSM ended in phase $Phase."; return }
        if ((Get-Date) -gt $end) { Add-Content "$notes\0.txt" "Phase $Phase took longer than $Minutes minutes."; break }
        Start-Sleep -Milliseconds 500
    }
}

function End-Wgsm { if (-not $script:Wgsm.HasExited) { Stop-Process -Id $script:Wgsm.Id -Force; $script:Wgsm.WaitForExit(10000) | Out-Null } }

try {
    if ($Part -eq 'Quick') {
        Play 1 15
        End-Wgsm
        # Nobody watches the servers now
        Stop-Servers 32, 33
        Start-Sleep 1
        Play 2 5
        if (-not $script:Wgsm.WaitForExit(90000)) { Add-Content "$notes\0.txt" 'WindowsGSM did not close.' }
        End-Wgsm
        Play 3 3
    } else {
        Play 1 45
    }
} finally {
    End-Wgsm
    Stop-Servers @($servers.Keys)
    Copy-Item "$notes\times.txt" $Out -ErrorAction SilentlyContinue
    Get-ChildItem "$Work\logs" -File -ErrorAction SilentlyContinue | Copy-Item -Destination $Out
}

$record = foreach ($file in Get-ChildItem $notes -Filter '*.txt' | Where-Object { $_.BaseName -match '^\d+$' } | Sort-Object { [int]$_.BaseName }) {
    "##### Server $($file.BaseName)"
    [IO.File]::ReadAllLines($file.FullName)
    ''
}
[IO.File]::WriteAllLines("$Out\$Part.txt", [string[]]@($record))
Write-Host "$(@($record).Count) lines"
Get-Content "$Out\times.txt" -ErrorAction SilentlyContinue | Where-Object { $_ -like '* PAUSE *' } | Write-Host
if (Get-ChildItem "$Work\logs\CRASH_*", "$Work\logs\ERROR_*" -ErrorAction SilentlyContinue) { Write-Host '::error::WindowsGSM wrote an error report.'; exit 1 }
exit 0

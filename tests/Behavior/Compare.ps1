# Compares a recording with the one in recordings/, server by server
param(
    [Parameter(Mandatory)][string]$Part,
    [Parameter(Mandatory)][string]$Result
)

$ErrorActionPreference = 'Stop'
$before = "$PSScriptRoot\recordings\$Part.txt"
if (-not (Test-Path $before)) { throw "There is no recording of $Part yet." }
git --no-pager diff --no-index --no-color --ignore-space-at-eol --unified=6 -- $before "$Result\$Part.txt"
$different = $LASTEXITCODE
# When everything happened, a difference can come from a machine that stood still
$times = if (Test-Path "$Result\times.txt") { [IO.File]::ReadAllLines("$Result\times.txt") }
$times | Where-Object { $_ -like '* PAUSE *' }
if ($different) {
    Write-Host '::group::Times'; $times | Write-Host; Write-Host '::endgroup::'
    Write-Host '::error::WindowsGSM does something else than in the recording.'
    exit 1
}
Write-Host 'No difference.'
exit 0

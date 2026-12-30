# Builds the release ZIP, the checksum file and the release text with the checksums in it.
# Links in the copied pages to files outside the ZIP become links to the tag on GitHub,
# so nothing in the ZIP leads nowhere.
#
#   .\tools\Build-ReleaseZip.ps1 -Exe publish\WindowsGSM.exe -Version 1.25.6.0 -Out release
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Out = 'release'
)
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$appInfo = Get-Content (Join-Path $root 'WindowsGSM/AppInfo.cs') -Raw
if ($appInfo -notmatch 'Repository = "(https://github\.com/[^"]+)"') { throw 'The repository address is missing in AppInfo.cs.' }
$repository = $Matches[1]
$tag = "v$Version"

if (-not (Test-Path $Exe)) { throw "$Exe not found." }
if (-not (Select-String -Path (Join-Path $root 'CHANGELOG.md') -Pattern "^## $([regex]::Escape($Version)) " -Quiet)) { throw "CHANGELOG.md has no section for $Version." }

New-Item $Out -ItemType Directory -Force | Out-Null
$Out = (Resolve-Path $Out).Path
$stage = Join-Path $Out 'zip'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item $stage -ItemType Directory | Out-Null

# What goes into the ZIP, with its folders
Copy-Item $Exe (Join-Path $stage 'WindowsGSM.exe')
foreach ($file in 'README.md', 'CHANGELOG.md', 'LICENSE', 'CREDITS.md', 'Encrypt-SteamPassword.cmd', 'tools/Set-SteamCredentials.ps1') {
    $target = Join-Path $stage $file
    New-Item (Split-Path $target) -ItemType Directory -Force | Out-Null
    Copy-Item (Join-Path $root $file) $target
}
foreach ($folder in 'docs', 'licenses') { Copy-Item (Join-Path $root $folder) (Join-Path $stage $folder) -Recurse }

function Get-RelativePath([string]$Base, [string]$Path) {
    return $Path.Substring($Base.TrimEnd('\', '/').Length + 1).Replace('\', '/')
}

# Links to files that are not in the ZIP go to the tag on GitHub
$pattern = '(?<image>!?)\[(?<text>[^\]]*)\]\((?<url>[^)\s]+)(?<title>\s+"[^"]*")?\)|(?<attribute>(?:src|href)=")(?<url2>[^"]+)"'
$rewritten = 0
foreach ($page in Get-ChildItem $stage -Recurse -Filter *.md) {
    $folder = Split-Path (Get-RelativePath $stage $page.FullName)
    $text = [IO.File]::ReadAllText($page.FullName)
    $new = [regex]::Replace($text, $pattern, {
        param($match)
        $url = if ($match.Groups['url'].Success) { $match.Groups['url'].Value } else { $match.Groups['url2'].Value }
        if ($url -match '^(https?:|mailto:|#)') { return $match.Value }

        $path = ($url -split '[#?]')[0]
        $rest = $url.Substring($path.Length)
        if (-not $path) { return $match.Value }
        if (Test-Path (Join-Path (Split-Path $page.FullName) $path)) { return $match.Value }

        # Where the link points, seen from the top folder of the repository
        $parts = New-Object System.Collections.Generic.List[string]
        foreach ($part in (($folder.Replace('\', '/') + '/' + $path) -split '/')) {
            if ($part -eq '' -or $part -eq '.') { continue }
            if ($part -eq '..') { if ($parts.Count) { $parts.RemoveAt($parts.Count - 1) }; continue }
            $parts.Add($part)
        }
        $inRepository = $parts -join '/'
        if (-not (Test-Path (Join-Path $root $inRepository))) { throw "$(Get-RelativePath $stage $page.FullName) links to $url, which does not exist." }

        $isImage = $match.Groups['image'].Value -eq '!' -or $match.Groups['attribute'].Value -like 'src*'
        $address = if ($isImage) { $repository.Replace('https://github.com/', 'https://raw.githubusercontent.com/') + "/$tag/$inRepository" } else { "$repository/blob/$tag/$inRepository$rest" }
        $script:rewritten++
        if ($match.Groups['url'].Success) { return "$($match.Groups['image'].Value)[$($match.Groups['text'].Value)]($address$($match.Groups['title'].Value))" }
        return "$($match.Groups['attribute'].Value)$address`""
    })
    if ($new -ne $text) { [IO.File]::WriteAllText($page.FullName, $new, (New-Object Text.UTF8Encoding $false)) }
}

$zip = Join-Path $Out "WindowsGSM-$tag-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Every file is added by hand with forward slashes in its name. Compress-Archive and ZipFile.CreateFromDirectory
# write a backslash under Windows PowerShell 5.1, and other unpackers take that for part of the file name.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $stage -Recurse -File | Sort-Object FullName) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, (Get-RelativePath $stage $file.FullName), [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names = @($archive.Entries | ForEach-Object FullName)
} finally { $archive.Dispose() }
$wrong = @($names | Where-Object { $_ -match '\\' })
if ($wrong) { throw "The ZIP names folders with a backslash: $($wrong[0])" }
foreach ($needed in 'WindowsGSM.exe', 'README.md', 'docs/README.md') {
    if ($names -notcontains $needed) { throw "The ZIP is missing $needed" }
}
Copy-Item (Join-Path $stage 'WindowsGSM.exe') (Join-Path $Out 'WindowsGSM.exe') -Force

# One line per file: hash in lower case, two spaces, file name. Plain line feeds, or sha256sum -c on Linux trips over them
$lines = foreach ($file in 'WindowsGSM.exe', (Split-Path $zip -Leaf)) { "$((Get-FileHash (Join-Path $Out $file) -Algorithm SHA256).Hash.ToLower())  $file" }
[IO.File]::WriteAllText((Join-Path $Out "WindowsGSM-$tag-SHA256SUMS.txt"), (($lines -join "`n") + "`n"))

# the release text, with the checksums of exactly these two files
$notes = Join-Path $root "releases/$tag.md"
if (Test-Path $notes) {
    $marker = '<!-- checksums -->'
    $text = [IO.File]::ReadAllText($notes)
    if (-not $text.Contains($marker)) { throw "releases/$tag.md has no line $marker to put the checksums in." }
    $table = @('| File | SHA-256 |', '| --- | --- |') + ($lines | ForEach-Object { $hash, $name = $_ -split '  ', 2; "| ``$name`` | ``$hash`` |" })
    [IO.File]::WriteAllText((Join-Path $Out "WindowsGSM-$tag-release-notes.md"), $text.Replace($marker, ($table -join "`n")))
} else {
    Write-Host "releases/$tag.md is not written yet, so there is no release text with checksums."
}

Remove-Item $stage -Recurse -Force
Write-Host "$(Split-Path $zip -Leaf) is ready in $Out with $($names.Count) files. $rewritten links now point to $tag on GitHub."
$lines | ForEach-Object { Write-Host $_ }

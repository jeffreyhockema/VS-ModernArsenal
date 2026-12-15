<#
.SYNOPSIS
  Dev only (0.530, v053-mauser): runs the in-game check of the Mauser Kar98k, the S84/98 and the Pattern 1907 bayonets in the real
  client through AutoShot (v053-mauser-shots.js), on a scratch data path. Takes BOTH client locks first: %LOCALAPPDATA%\vs-client.lock
  (shared with other projects on this machine; an "owner" file names the holder) and %TEMP%\ma-autoshot.lock. Waits while either is
  held (never removes a lock it did not take) and releases both when the client exits, also on failure. Prints warnings and errors
  from the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-mauser-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-mauser-run.ps1 -Set bayonet -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-mauser"),
    [string]$Set = "all",
    [string]$Filter = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
if ($Filter) { $env:SHOT_FILTER = $Filter } else { Remove-Item Env:SHOT_FILTER -ErrorAction SilentlyContinue }
node (Join-Path $PSScriptRoot "v053-mauser-shots.js") $list $shots $Set
$clientLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"
$shotLock = Join-Path $env:TEMP "ma-autoshot.lock"
$haveClient = $false; $haveShot = $false
try {
    while (-not $haveClient) {
        try { New-Item -ItemType Directory $clientLock -ErrorAction Stop | Out-Null; $haveClient = $true
              Set-Content -Path (Join-Path $clientLock "owner") -Value "Modern Arsenal v053-mauser" -Encoding utf8 }
        catch { Write-Host "vs-client.lock held; waiting 90 s"; Start-Sleep -Seconds 90 }
    }
    while (-not $haveShot) {
        try { New-Item -ItemType Directory $shotLock -ErrorAction Stop | Out-Null; $haveShot = $true }
        catch { Write-Host "AutoShot lock held; waiting 60 s"; Start-Sleep -Seconds 60 }
    }
    try {
        $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-mauser"; TimeoutMinutes = 25 }
        if ($SkipBuild) { $a.SkipBuild = $true }
        & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
    }
    finally {
        & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    }
}
finally {
    if ($haveShot) { Remove-Item $shotLock -Recurse -Force -ErrorAction SilentlyContinue }
    if ($haveClient) { Remove-Item $clientLock -Recurse -Force -ErrorAction SilentlyContinue }
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

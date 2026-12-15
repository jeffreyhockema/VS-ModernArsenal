<#
.SYNOPSIS
  Dev only (0.530, v053-54r): runs the in-game check of the Mosin-Nagant and the SVD (v053-54r-shots.js) in the real client through
  AutoShot, on a scratch data path with its own build tag. Takes BOTH client locks first: %LOCALAPPDATA%\vs-client.lock (shared with other
  projects that use the client; an "owner" file names the holder) and %TEMP%\ma-autoshot.lock (Modern Arsenal runs). If either is held it
  does NOT wait or touch it: it prints the holder and exits 3, so the caller can do other work and try again later. Both locks are
  released when the client exits, also on failure. Prints warnings and errors from the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-54r-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-54r-run.ps1 -Guns mosin -Set core -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-54r"),
    [string]$Guns = "mosin,svd",
    [string]$Set = "all",
    [string]$Owner = "Modern Arsenal v053-54r",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
$clientLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"
$shotLock = Join-Path $env:TEMP "ma-autoshot.lock"
foreach ($l in @($clientLock, $shotLock)) {
    if (Test-Path $l) {
        $o = Join-Path $l "owner"; $who = if (Test-Path $o) { (Get-Content $o -Raw).Trim() } else { "(no owner file)" }
        Write-Host "LOCK HELD: $l by $who; not starting (try again later)"; exit 3
    }
}
try { New-Item -ItemType Directory $clientLock -ErrorAction Stop | Out-Null }
catch { Write-Host "LOCK HELD: $clientLock (taken just now by someone else)"; exit 3 }
Set-Content -Path (Join-Path $clientLock "owner") -Value $Owner -Encoding UTF8
try { New-Item -ItemType Directory $shotLock -ErrorAction Stop | Out-Null }
catch { Remove-Item $clientLock -Recurse -Force; Write-Host "LOCK HELD: $shotLock (taken just now by someone else)"; exit 3 }
Set-Content -Path (Join-Path $shotLock "owner") -Value $Owner -Encoding UTF8
try {
    New-Item -ItemType Directory -Force $Work | Out-Null
    Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
    node (Join-Path $PSScriptRoot "v053-54r-shots.js") $list $shots $Guns $Set
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-54r"; TimeoutMinutes = 30 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    try { & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup } catch { Write-Host "cleanup: $_" }
    Remove-Item $shotLock -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $clientLock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

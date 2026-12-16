<#
.SYNOPSIS
  Dev only (0.520 pre.4, v053-mp40): runs the in-game check of the MP40 in the real client through AutoShot (v053-mp40-shots.js) on a scratch
  data path, inside BOTH client locks: %LOCALAPPDATA%\vs-client.lock (shared with other projects that start the client; an `owner`
  file names who holds it) and %TEMP%\ma-autoshot.lock (the Modern Arsenal AutoShot lock). Waits while either is held by someone else
  (never removes a lock it did not take) and releases both when the client exits, also on failure. Prints warnings and errors from
  the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-mp40-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-mp40-run.ps1 -Set fp -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-mp40"),
    [string]$Set = "all",
    [switch]$SkipBuild,
    [int]$MaxWaitMinutes = 240
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v053-mp40-shots.js") $list $shots $Set
if ($LASTEXITCODE -ne 0) { throw "shot list failed" }

# the client locks (Real World lane 1, vs-client, ma-autoshot) are taken by run.ps1 for the run (tools/clientlaunch)
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-mp40"; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

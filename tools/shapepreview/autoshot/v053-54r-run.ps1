<#
.SYNOPSIS
  Dev only (0.600 pre.1, v053-54r): runs the in-game check of the Mosin-Nagant and the SVD (v053-54r-shots.js) in the real client through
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
# the client locks (Real World lane 1, vs-client, ma-autoshot) are taken by run.ps1 for the run (tools/clientlaunch)
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v053-54r-shots.js") $list $shots $Guns $Set
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-54r"; TimeoutMinutes = 30 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

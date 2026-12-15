<#
.SYNOPSIS
  Dev only (v06p-hands-b): runs the hands check of the Thompson, Garand, BAR and S&W (v06p-hands-b-shots.js) in the real client through AutoShot, inside the
  one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. Prints warnings and errors from the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v06p-hands-b-run.ps1
  powershell -File tools/shapepreview/autoshot/v06p-hands-b-run.ps1 -Guns sw27,garand -Work $env:TEMP\ma-v06p-hands-b-before
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v06p-hands-b"),
    [string]$Guns = "",
    [string]$Filter = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v06p-hands-b-shots.js") $list $shots $(if ($Guns) { $Guns } else { "all" }) $Filter
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v06phandsb"; TimeoutMinutes = 20 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "count |reload key|WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "server-debug.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "mech:" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

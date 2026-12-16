<#
.SYNOPSIS
  Dev only (0.520): runs the in-game check of the Lewis gun in the real client through AutoShot (make-shotlist.js, any preset), inside the
  one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. Prints warnings and errors from the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-lewis-run.ps1
  powershell -File tools/shapepreview/autoshot/v052-lewis-run.ps1 -Preset quick -Guns lewis,bar -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v052-lewis"),
    [string]$Preset = "full",
    [string]$Guns = "lewis",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "make-shotlist.js") $list $shots $Preset $Guns
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052lewis"; TimeoutMinutes = 20 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

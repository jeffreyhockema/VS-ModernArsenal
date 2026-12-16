<#
.SYNOPSIS
  Dev only (0.600, v060-handflicker): in-game check of the wrist flicker (z-fighting) of the first-person arms, Native (shirt, short
  shirt + gloves, bare) and Gloved style, M4A1 and M1911: static frames and live sequences (v060-handflicker-shots.js), through run.ps1
  (client locks, off-screen, muted). Then diff the wrists with v060-handflicker-diff.js.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v060-handflicker-run.ps1 -Work $env:TEMP\ma-handflicker-before
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v060-handflicker"),
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v060-handflicker-shots.js") $list $shots
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v060-handflicker"; TimeoutMinutes = 30 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)|Native" | Select-Object -First 30 | ForEach-Object { $_.Line } }

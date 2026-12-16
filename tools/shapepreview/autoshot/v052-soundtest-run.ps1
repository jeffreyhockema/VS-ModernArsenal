<#
.SYNOPSIS
  Dev only (0.520): runs the in-game check of the sound test (panel screenshots, HUD strip, equip / preview / gain log lines) in the real
  client through AutoShot, inside the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. Never installs anything.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-soundtest-run.ps1 -Size 1280x720
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-soundtest"),
    [string]$Size = "1600x900",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Size); $list = Join-Path $Work ("list-" + $Size + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-soundtest-shots.js") $list $shots $Size
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "soundtest"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|soundtest" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "Sound test|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 80 | ForEach-Object { $_.Line } }

<#
.SYNOPSIS
  Dev only (v053-simpleammo): in-game check of the Simple Ammo world option through AutoShot on a scratch data path whose
  ModConfig sets SimpleAmmo 1 (a fresh "autoshot" world, so the mode is on and fixed at creation).
  Takes BOTH client locks: %LOCALAPPDATA%\vs-client.lock (with an owner file) and %TEMP%\ma-autoshot.lock. A held lock is waited for
  (checked every 90 s), never removed; both are released when the client exits, also on failure.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-simpleammo-run.ps1
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-simpleammo"),
    [string]$Tag = "r1",
    [string]$Only = "",   # shot name prefixes, comma-separated (a short re-check)
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Saves") -Recurse -Force -ErrorAction SilentlyContinue   # a fresh world each run (the mode is fixed at creation)
New-Item -ItemType Directory -Force (Join-Path $data "ModConfig") | Out-Null
Set-Content (Join-Path $data "ModConfig\modernarsenal.json") '{"SimpleAmmo": 1}' -Encoding ascii
node (Join-Path $PSScriptRoot "v053-simpleammo-shots.js") $list $shots $Only

# the client locks (Real World lane 1, vs-client, ma-autoshot) are taken by run.ps1 for the run (tools/clientlaunch)
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-simpleammo"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|unknown|usage|count |grid filled|reload key|status|Simple" | ForEach-Object { $_.Line } }
$out = Join-Path $Work ("log-" + $Tag + ".txt")
Get-ChildItem (Join-Path $data "Logs") -Filter "*.log" -ErrorAction SilentlyContinue | ForEach-Object {
    Select-String -Path $_.FullName -Pattern "Simple Ammo|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | ForEach-Object { $_.Line }
} | Set-Content $out
Write-Host "log lines: $out"

<#
.SYNOPSIS
  Dev only (v0.700): in-game check of the per-gun extended magazines, the pistol attachments and the Simple Ammo handbook through AutoShot
  (v0601-attach-shots.js), inside the one-client-at-a-time lock, on a scratch data path. -Classic: the same with SimpleAmmo -1 (per-caliber rounds).
  -NoSpecial: without special ammunition (the server option; the world setting has the same effect).
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v0601-attach-run.ps1
  powershell -File tools/shapepreview/autoshot/v0601-attach-run.ps1 -Guns book -Classic -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v0601-attach"),
    [string]$Guns = "",
    [switch]$SkipBuild,
    [switch]$Classic,
    [switch]$NoSpecial
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v0601-attach-shots.js") $list $shots $Guns
New-Item -ItemType Directory -Force (Join-Path $data "ModConfig") | Out-Null
Set-Content (Join-Path $data "ModConfig\modernarsenal.json") ('{"SimpleAmmo": ' + $(if ($Classic) { -1 } else { 0 }) + ', "EnableAmmoTypes": ' + $(if ($NoSpecial) { 'false' } else { 'true' }) + '}') -Encoding ascii
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v0601attach"; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

<#
.SYNOPSIS
  Dev only (0.520, v052-loudset): runs the in-game check of the gunshot set A / B switch and the layered playback (panel and HUD
  screenshots, log lines) in the real client through AutoShot, inside the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. Never installs anything.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-loudset-run.ps1
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-loudset"),
    [string]$Size = "1600x900",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Size); $list = Join-Path $Work ("list-" + $Size + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-loudset-shots.js") $list $shots $Size
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch {
        $age = (Get-Date) - (Get-Item $lock).CreationTime
        if ($age.TotalMinutes -gt 25) { Write-Host "Removing a stale AutoShot lock"; Remove-Item $lock -Recurse -Force; continue }
        Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30
    }
}
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "loudset"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|soundtest|loud" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "Sound test|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 120 | ForEach-Object { $_.Line } }

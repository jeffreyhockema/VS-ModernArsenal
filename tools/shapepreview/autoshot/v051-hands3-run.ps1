<#
.SYNOPSIS
  Dev only (v051-hands3): runs the per-pose hand anchors and cheek-weld ADS check (v051-hands3-shots.js) in the real client through AutoShot, inside the
  one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. -Tag names the shots folder (before / after).
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v051-hands3-run.ps1
  powershell -File tools/shapepreview/autoshot/v051-hands3-run.ps1 -Tag before -Guns marlin39a
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v051-hands3"),
    [string]$Guns = "",
    [string]$Tag = "after",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v051-hands3-shots.js") $list $shots $Guns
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
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v051hands3"; TimeoutMinutes = 30 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "count |reload key|WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "server-debug.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "mech:" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

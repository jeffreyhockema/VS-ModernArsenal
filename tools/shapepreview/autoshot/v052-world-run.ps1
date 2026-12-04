<#
.SYNOPSIS
  Dev only (0.520 v052-world): in-game proof of the bird flush, the ground muzzle blast, the far bullet hole and the terrain echoes through
  AutoShot, inside the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. MA_FEEDBACK_TRACE=1 logs the decisions,
  MA_SOUNDPATH=1 creates real sound sources (the master volume stays 0), MA_VIEWDIST=448 loads the 300 m wall and the far granite walls.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-world-run.ps1 -Part blast
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v052-world"),
    [string]$Part = "all",
    [string]$Tag = "r1",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-world-shots.js") $list $shots $Part
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch {
        $age = (Get-Date) - (Get-Item $lock).CreationTime
        if ($age.TotalMinutes -gt 35) { Write-Host "Removing a stale AutoShot lock"; Remove-Item $lock -Recurse -Force; continue }
        Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30
    }
}
try {
    $env:MA_FEEDBACK_TRACE = "1"; $env:MA_SOUNDPATH = "1"; $env:MA_VIEWDIST = "448"
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052-world"; TimeoutMinutes = 30 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    Remove-Item Env:\MA_FEEDBACK_TRACE, Env:\MA_SOUNDPATH, Env:\MA_VIEWDIST -ErrorAction SilentlyContinue
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|unknown|usage" | ForEach-Object { $_.Line } }
$out = Join-Path $Work ("log-" + $Tag + ".txt")
Get-ChildItem (Join-Path $data "Logs") -Filter "client-main.log" -ErrorAction SilentlyContinue | ForEach-Object {
    Select-String -Path $_.FullName -Pattern "echoes:|echo voice|muzzle blast|backblast on|bird flush|bird sound|decal added|decal refused|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | ForEach-Object { $_.Line } | Set-Content $out
}
Write-Host "log lines: $out"

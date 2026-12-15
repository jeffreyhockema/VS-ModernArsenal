<#
.SYNOPSIS
  Dev only (0.520, v052-nativearms): runs the in-game check of the first-person arm styles (FpArmsStyle native / gloved: every gun,
  three outfits, grenades, bipod, tripod, live switching) in the real client through AutoShot (v052-nativearms-shots.js), inside the
  one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path. Prints warnings and errors from the logs. Waits while
  another run holds the lock (never removes it).
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-nativearms-run.ps1
  powershell -File tools/shapepreview/autoshot/v052-nativearms-run.ps1 -Set outfits -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v052-nativearms"),
    [string]$Set = "all",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-nativearms-shots.js") $list $shots $Set
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch { Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30 }
}
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052-nativearms"; TimeoutMinutes = 50 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)|Native" | Select-Object -First 30 | ForEach-Object { $_.Line } }

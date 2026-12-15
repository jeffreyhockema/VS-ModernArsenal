<#
.SYNOPSIS
  Dev only (0.520, v052-wallgun): in-game check of guns leaning against a wall through AutoShot (v052-wallgun-shots.js), inside the
  one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-wallgun-run.ps1
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v052-wallgun"),
    [string]$Tag = "r1",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-wallgun-shots.js") $list $shots
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch { Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30 }
}
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052-wallgun"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|unknown|usage|not leaned|refused" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object {
    Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|leanedgun|MABELeaned" | ForEach-Object { $_.Line }
}
Write-Host "shots: $shots"

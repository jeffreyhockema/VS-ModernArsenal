<#
.SYNOPSIS
  Dev only (0.520, v052-trim): the in-game check of the trim pass (barrel smoke without heat gameplay, the BAR's rate when hot, close impacts
  with ReducedFlash, brass, terrain echoes) through AutoShot (v052-trim-shots.js), inside the one-client-at-a-time lock
  (%TEMP%\ma-autoshot.lock), on a scratch data path, with MA_FEEDBACK_TRACE=1. Prints the relevant client log lines.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-trim-run.ps1
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v052-trim"),
    [string]$Sets = "smoke,bar,impact,brass,echo",
    [string]$Tag = "r1",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-trim-shots.js") $list $shots $Sets
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch { Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30 }
}
try {
    $env:MA_FEEDBACK_TRACE = "1"
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052-trim"; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    Remove-Item Env:\MA_FEEDBACK_TRACE -ErrorAction SilentlyContinue
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|unknown|usage" | ForEach-Object { $_.Line } }
$out = Join-Path $Work ("log-" + $Tag + ".txt")
Get-ChildItem (Join-Path $data "Logs") -Filter "client-main.log" -ErrorAction SilentlyContinue | ForEach-Object {
    Select-String -Path $_.FullName -Pattern "barrel heat|barrel smoke wisp|close impact|brass landing|echoes:|echo voice|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | ForEach-Object { $_.Line } | Set-Content $out
}
Write-Host "log lines: $out"

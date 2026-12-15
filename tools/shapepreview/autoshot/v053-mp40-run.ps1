<#
.SYNOPSIS
  Dev only (0.530, v053-mp40): runs the in-game check of the MP40 in the real client through AutoShot (v053-mp40-shots.js) on a scratch
  data path, inside BOTH client locks: %LOCALAPPDATA%\vs-client.lock (shared with other projects that start the client; an `owner`
  file names who holds it) and %TEMP%\ma-autoshot.lock (the Modern Arsenal AutoShot lock). Waits while either is held by someone else
  (never removes a lock it did not take) and releases both when the client exits, also on failure. Prints warnings and errors from
  the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-mp40-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-mp40-run.ps1 -Set fp -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-mp40"),
    [string]$Set = "all",
    [switch]$SkipBuild,
    [int]$MaxWaitMinutes = 240
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v053-mp40-shots.js") $list $shots $Set
if ($LASTEXITCODE -ne 0) { throw "shot list failed" }

$clientLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"
$shotLock = Join-Path $env:TEMP "ma-autoshot.lock"
$owner = "Modern Arsenal v053-mp40"
$held = @()
$deadline = (Get-Date).AddMinutes($MaxWaitMinutes)
try {
    while ($true) {
        foreach ($l in @($clientLock, $shotLock)) {
            if ($held -contains $l) { continue }
            try {
                New-Item -ItemType Directory $l -ErrorAction Stop | Out-Null
                Set-Content -Path (Join-Path $l "owner") -Value ("$owner " + (Get-Date -Format "yyyy-MM-dd HH:mm:ss") + " pid $PID") -Encoding utf8
                $held += $l
            } catch { }
        }
        if ($held.Count -eq 2) { break }
        # do not sit on one lock while waiting for the other: give back what we took and try again later
        foreach ($l in $held) { Remove-Item $l -Recurse -Force -ErrorAction SilentlyContinue }
        $held = @()
        if ((Get-Date) -gt $deadline) { throw "client locks still held after $MaxWaitMinutes minutes" }
        $who = @($clientLock, $shotLock) | Where-Object { Test-Path $_ } | ForEach-Object { $o = Join-Path $_ "owner"; if (Test-Path $o) { "$_ : " + (Get-Content $o -Raw).Trim() } else { $_ } }
        Write-Host ("client lock held (" + ($who -join "; ") + "); waiting 90 s")
        Start-Sleep -Seconds 90
    }
    Write-Host "took both client locks"
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-mp40"; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    if ($held.Count -gt 0) { & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup }
    foreach ($l in $held) { Remove-Item $l -Recurse -Force -ErrorAction SilentlyContinue }
    if ($held.Count -gt 0) { Write-Host "released the client locks" }
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

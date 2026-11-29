<#
.SYNOPSIS
  Dev only (0.520 v052-gunfire): in-game proof of the stretched gunfire curve and the sound-test gain baseline, through AutoShot, inside
  the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), on a scratch data path, silent (MA_SOUNDPATH=1: the sound slider at 100 so real
  OpenAL sources are created and logged, the master volume at 0 so nothing is heard). Never installs anything.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v052-gunfire-run.ps1
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-gunfire"),
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-gunfire-shots.js") $list $shots
# a sound-test file saved before the bake (no GainBaseline, the removed set-B fields): its gunfire gains must be superseded
$mc = Join-Path $data "ModConfig"; New-Item -ItemType Directory -Force $mc | Out-Null
$old = '{"ModVersion":"0.520.0-pre.1","GunshotSet":"B","ApplyTuned":true,"AutoSetup":false,"PreviewDistance":1,"Gains":{"weapon/m4a1-fire":3.0,"weapon/distant-rifle":2.0,"weapon/casing":0.9},"Tests":{"m4a1":{"Rating":4,"Notes":"300 % is right","PreferredSet":"A"}}}'
[System.IO.File]::WriteAllText((Join-Path $mc "modernarsenal-soundtest.json"), $old)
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
    $env:MA_SOUNDPATH = "1"
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "gunfire"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    Remove-Item Env:\MA_SOUNDPATH -ErrorAction SilentlyContinue
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|soundtest" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "Sound test|\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 120 | ForEach-Object { $_.Line } }
Write-Host "saved sound-test file after the run:"
Get-Content (Join-Path $mc "modernarsenal-soundtest.json") -ErrorAction SilentlyContinue

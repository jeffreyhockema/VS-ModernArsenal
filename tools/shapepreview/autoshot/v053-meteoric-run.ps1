<#
.SYNOPSIS
  Dev only (v053-meteoric): runs the in-game check of the meteoric iron look (v053-meteoric-shots.js) in the real client through
  AutoShot, on a scratch data path. Takes BOTH client locks first (%LOCALAPPDATA%\vs-client.lock with an owner file, and
  %TEMP%\ma-autoshot.lock), waits while either is held (never removes a lock it did not take), releases both at the end, also on failure.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-meteoric-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-meteoric-run.ps1 -Guns win21 -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-meteoric"),
    [string]$Guns = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
$shotArgs = @($list, $shots); if ($Guns) { $shotArgs += $Guns }
node (Join-Path $PSScriptRoot "v053-meteoric-shots.js") @shotArgs

$clientLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"
$maLock = Join-Path $env:TEMP "ma-autoshot.lock"
$haveClient = $false; $haveMa = $false
try {
    while (-not $haveClient) {
        try { New-Item -ItemType Directory $clientLock -ErrorAction Stop | Out-Null; $haveClient = $true }
        catch { Write-Host "vs-client.lock held ($((Get-Content (Join-Path $clientLock 'owner') -ErrorAction SilentlyContinue) -join ' ')); waiting 60 s"; Start-Sleep -Seconds 60 }
    }
    Set-Content -Path (Join-Path $clientLock "owner") -Value "Modern Arsenal v053-meteoric" -Encoding utf8
    while (-not $haveMa) {
        try { New-Item -ItemType Directory $maLock -ErrorAction Stop | Out-Null; $haveMa = $true }
        catch { Write-Host "ma-autoshot.lock held; waiting 60 s"; Start-Sleep -Seconds 60 }
    }
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-meteoric"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    if ($haveMa) { Remove-Item $maLock -Recurse -Force -ErrorAction SilentlyContinue }
    if ($haveClient) { Remove-Item $clientLock -Recurse -Force -ErrorAction SilentlyContinue }
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|grid filled" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

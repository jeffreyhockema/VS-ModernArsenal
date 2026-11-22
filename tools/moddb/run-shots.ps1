<#
.SYNOPSIS
  Dev only: runs one ModDB shot list through the AutoShot harness with release graphics (MA_GFX=high, 1920x1080, far view),
  inside the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock), and removes the scratch login copy afterwards.
.EXAMPLE
  node tools/moddb/shots.js $env:TEMP\ma-shots\main.json $env:TEMP\ma-shots\out\main main
  powershell -File tools/moddb/run-shots.ps1 -ShotList $env:TEMP\ma-shots\main.json
.PARAMETER TrackingRange
  Entity tracking range in chunks for this run only (DefaultEntityTrackingRange in the scratch servermagicnumbers.json; vanilla 4 =
  128 blocks, so creatures further away are never sent to the client). The long-range shots use 10. Restored afterwards.
#>
param(
    [Parameter(Mandatory = $true)][string]$ShotList,
    [string]$DataPath = (Join-Path $env:TEMP "ma-shots\vsclient"),
    [string]$World = "moddb",
    [int]$ViewDistance = 384,
    [int]$TimeoutMinutes = 40,
    [int]$TrackingRange = 0,
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$lock = Join-Path $env:TEMP "ma-autoshot.lock"
while ($true) {
    try { New-Item -ItemType Directory $lock -ErrorAction Stop | Out-Null; break }
    catch {
        $age = (Get-Date) - (Get-Item $lock).CreationTime
        if ($age.TotalMinutes -gt 25) { Write-Host "Removing a stale AutoShot lock ($([int]$age.TotalMinutes) min)"; Remove-Item $lock -Recurse -Force; continue }
        Write-Host "AutoShot lock held; waiting 30 s"; Start-Sleep -Seconds 30
    }
}
$magic = Join-Path $DataPath "servermagicnumbers.json"
$oldRange = $null
function Set-TrackingRange([int]$chunks) {
    # node, not PowerShell: no BOM in the file the game reads
    node -e "const fs=require('fs');const f=process.argv[1];const j=JSON.parse(fs.readFileSync(f,'utf8'));console.log(j.DefaultEntityTrackingRange);j.DefaultEntityTrackingRange=+process.argv[2];fs.writeFileSync(f,JSON.stringify(j,null,2))" $magic $chunks
}
try {
    & (Join-Path $PSScriptRoot "make-world.ps1") -DataPath $DataPath -World $World
    if ($TrackingRange -gt 0 -and (Test-Path $magic)) { $oldRange = Set-TrackingRange $TrackingRange; Write-Host "Entity tracking range $TrackingRange chunks (was $oldRange)" }
    $env:MA_GFX = "high"; $env:MA_VIEWDIST = "$ViewDistance"
    $run = Join-Path $PSScriptRoot "..\shapepreview\autoshot\run.ps1"
    $a = @{ DataPath = $DataPath; ShotList = $ShotList; World = $World; BuildTag = "shots"; TimeoutMinutes = $TimeoutMinutes }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & $run @a
}
finally {
    if ($oldRange) { Set-TrackingRange ([int]$oldRange) | Out-Null }
    Remove-Item Env:\MA_GFX -ErrorAction SilentlyContinue; Remove-Item Env:\MA_VIEWDIST -ErrorAction SilentlyContinue
    & (Join-Path $PSScriptRoot "..\shapepreview\autoshot\run.ps1") -DataPath $DataPath -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}

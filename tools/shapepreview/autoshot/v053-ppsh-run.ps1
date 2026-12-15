<#
.SYNOPSIS
  Dev only (0.530, v053-ppsh): runs the in-game check of the PPSh-41 in the real client through AutoShot (v053-ppsh-shots.js), on a
  scratch data path. Takes BOTH client locks first (%LOCALAPPDATA%\vs-client.lock with an owner file, then %TEMP%\ma-autoshot.lock),
  waits while another run or project holds either (never removes a lock it did not take), and releases both when the client exits,
  also on failure. Prints warnings and errors from the logs.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-ppsh-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-ppsh-run.ps1 -Parts fp,clips -SkipBuild -Work $env:TEMP\ma-v053-ppsh-r2
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-ppsh"),
    [string]$Parts = "",
    [switch]$SkipBuild,
    [int]$WaitSeconds = 90
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
if ($Parts) { node (Join-Path $PSScriptRoot "v053-ppsh-shots.js") $list $shots $Parts } else { node (Join-Path $PSScriptRoot "v053-ppsh-shots.js") $list $shots }
$clientLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"
$shotLock = Join-Path $env:TEMP "ma-autoshot.lock"
$haveClient = $false; $haveShot = $false
try {
    while (-not ($haveClient -and $haveShot)) {
        if (-not $haveClient) {
            try { New-Item -ItemType Directory $clientLock -ErrorAction Stop | Out-Null; Set-Content -Path (Join-Path $clientLock "owner") -Value "Modern Arsenal v053-ppsh" -Encoding utf8; $haveClient = $true }
            catch { $o = Get-Content (Join-Path $clientLock "owner") -ErrorAction SilentlyContinue; Write-Host "client lock held by '$o'; waiting $WaitSeconds s" }
        }
        if ($haveClient -and -not $haveShot) {
            try { New-Item -ItemType Directory $shotLock -ErrorAction Stop | Out-Null; $haveShot = $true; Set-Content -Path (Join-Path $shotLock "owner") -Value "Modern Arsenal v053-ppsh" -Encoding utf8 }
            catch { Write-Host "AutoShot lock held; waiting $WaitSeconds s" }
        }
        if (-not ($haveClient -and $haveShot)) { Start-Sleep -Seconds $WaitSeconds }
    }
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-ppsh"; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    if ($haveClient -or $haveShot) { & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup }
    if ($haveShot) { Remove-Item $shotLock -Recurse -Force -ErrorAction SilentlyContinue }
    if ($haveClient) { Remove-Item $clientLock -Recurse -Force -ErrorAction SilentlyContinue }
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

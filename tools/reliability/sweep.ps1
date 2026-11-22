<#
.SYNOPSIS
  Dev only: real-client crash sweep. Opens EVERY Modern Arsenal handbook page (items, blocks, guide pages, with their recipe grids and
  "also found / sold by" sections) and renders every creative-inventory tooltip, records exceptions and log errors, prints a
  pass/fail summary. Uses the AutoShot harness, a scratch data path and the one-client-at-a-time lock (%TEMP%\ma-autoshot.lock).
.EXAMPLE
  powershell -File tools/reliability/sweep.ps1                 # builds the worktree, runs both sweeps
  powershell -File tools/reliability/sweep.ps1 -What handbook -SkipBuild
.NOTES
  Exit code 0 = PASS. Results: <Work>\out\sweep-*.json, autoshot.log; client logs in <Work>\vsclient\Logs.
  A hard client crash leaves no DONE file; the summary prints the last page that was open.
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-reliability"),
    [ValidateSet("both", "handbook", "tooltips")][string]$What = "both",
    [string]$Domain = "modernarsenal",
    [string]$BuildTag = "reliability",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$data = Join-Path $Work "vsclient"; $out = Join-Path $Work "out"; $list = Join-Path $Work "sweep.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "make-sweep-shotlist.js") $list $out $What $Domain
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
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = $BuildTag; TimeoutMinutes = 25 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
    Remove-Item $lock -Recurse -Force -ErrorAction SilentlyContinue
}
node (Join-Path $PSScriptRoot "summarize-sweep.js") $out $data
exit $LASTEXITCODE

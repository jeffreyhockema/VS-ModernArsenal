<#
.SYNOPSIS
  Dev only (v052-m4sight): runs v052-m4sight-shots.js in the real client through AutoShot inside the one-client lock. -Tag before|after.
#>
param([string]$Work = (Join-Path $env:TEMP "ma-v052-m4sight"), [string]$Tag = "after", [switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work ("shots-" + $Tag); $list = Join-Path $Work ("list-" + $Tag + ".json")
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
node (Join-Path $PSScriptRoot "v052-m4sight-shots.js") $list $shots
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v052-m4sight"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|unknown|usage" | ForEach-Object { $_.Line } }

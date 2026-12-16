<#
.SYNOPSIS
  Dev only: one client run with the VanillaCam helper (VanillaCam.cs), WITHOUT Modern Arsenal by default, or with the MA dev zip (-WithMA),
  so a look can be compared with and without MA through the same camera script.
.DESCRIPTION
  - Scratch data path only (its Mods folder holds the helper zip, plus the MA dev zip with -WithMA); the game's own Mods folder (vanilla)
    is loaded as always. A copy of your clientsettings.json is made there (login session) and adjusted by prep-settings.js, as for run.ps1.
  - Launch through tools/clientlaunch (the three client locks, the off-screen move without activation, focus handed back, muted).
  - Captures: the helper's in-engine grabs (<out>/<name>.png) and, for "printWindow" shots, a PrintWindow grab of the off-screen window
    (<out>/<name>_pw.png).
.EXAMPLE
  powershell -File tools/clientlaunch/vanillacam/run.ps1 -DataPath $env:TEMP\vc\novanilla -Script $env:TEMP\vc\script.json
  powershell -File tools/clientlaunch/vanillacam/run.ps1 -DataPath $env:TEMP\vc\withma -Script $env:TEMP\vc\script-ma.json -WithMA
#>
param(
    [Parameter(Mandatory = $true)][string]$DataPath,
    [Parameter(Mandatory = $true)][string]$Script,
    [switch]$WithMA,
    [string]$World = "vanillacam",
    [int]$TimeoutMinutes = 15,
    [string]$VintageStoryPath = "G:\Games\Vintagestory"
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$here = $PSScriptRoot
$mods = Join-Path $DataPath "Mods"
$settings = Join-Path $DataPath "clientsettings.json"

# ---- the helper mod (and MA's dev zip with -WithMA; autoshot/run.ps1 -PackOnly empties the Mods folder first)
if ($WithMA) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $DataPath -PackOnly -BuildTag vanillacam
    if ($LASTEXITCODE -ne 0) { throw "MA pack failed" }
} else {
    New-Item -ItemType Directory -Force $mods | Out-Null
    Get-ChildItem $mods -Filter *.zip | Remove-Item -Force
}
& "C:\Program Files\dotnet\dotnet.exe" build (Join-Path $here "VanillaCam.csproj") -c Release -o (Join-Path $here "bin") "-p:VintageStoryPath=$VintageStoryPath" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "VanillaCam build failed" }
$zip = Join-Path $mods "vanillacam.zip"
Remove-Item $zip -Force -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$z = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, (Join-Path $here "modinfo.json"), "modinfo.json")
    [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, (Join-Path $here "bin\VanillaCam.dll"), "VanillaCam.dll")
} finally { $z.Dispose() }
Write-Host ("Mods in the scratch data path: " + ((Get-ChildItem $mods -Filter *.zip | ForEach-Object { $_.Name }) -join ", "))

Import-Module (Join-Path $root "tools\clientlaunch\ClientLaunch.psm1") -Force -DisableNameChecking
$tookLocks = $false
try {
    $tookLocks = Enter-ClientLocks -Label "vanillacam $World"
    if (-not (Test-Path $settings)) {
        Copy-Item (Join-Path $env:APPDATA "VintagestoryData\clientsettings.json") $settings
        Write-Host "Copied clientsettings.json into the scratch data path (local only)."
    }
    Initialize-ClientSettings -Settings $settings -ModsDir $mods
    $out = (Get-Content $Script -Raw | ConvertFrom-Json).out
    New-Item -ItemType Directory -Force $out | Out-Null
    Remove-Item (Join-Path $out "DONE") -ErrorAction SilentlyContinue
    Get-ChildItem $out -Filter *.ready -ErrorAction SilentlyContinue | Remove-Item -Force
    $env:VANILLACAM = (Resolve-Path $Script).Path
    $onPoll = {
        param($proc, $hwnd)
        foreach ($rf in @(Get-ChildItem $out -Filter *.ready -ErrorAction SilentlyContinue)) {
            $name = [IO.Path]::GetFileNameWithoutExtension($rf.Name)
            $png = Join-Path $out ($name + "_pw.png")
            $lit = Save-ClientWindowImage -Hwnd $hwnd -Path $png
            Write-Host ("PrintWindow " + $name + " -> " + $png + $(if ($lit) { "" } else { " (ALL BLACK)" }))
            [IO.File]::WriteAllText((Join-Path $out ($name + ".taken")), "1")
            Remove-Item $rf.FullName -Force -ErrorAction SilentlyContinue
        }
    }.GetNewClosure()
    try {
        $vsArgs = @("--dataPath", "`"$DataPath`"", "--openWorld", $World)
        $p = Invoke-ClientRun -Exe (Join-Path $VintageStoryPath "Vintagestory.exe") -ArgumentList $vsArgs -WorkingDirectory $VintageStoryPath `
            -WorldInLog (Join-Path $out "vanillacam.log") -TimeoutMinutes $TimeoutMinutes -OnPoll $onPoll
    } finally { Remove-Item Env:\VANILLACAM -ErrorAction SilentlyContinue }
} finally { if ($tookLocks) { Exit-ClientLocks } }
if (Test-Path (Join-Path $out "DONE")) { Write-Host ("VanillaCam finished: " + (Get-Content (Join-Path $out "DONE")) + " captures in $out") }
else { Write-Host "VanillaCam did not report DONE; see $out\vanillacam.log and $DataPath\Logs\client-main.log" }

<#
.SYNOPSIS
  Dev only: builds a dev zip, starts the real Vintage Story client on a SCRATCH data path with only that zip loaded, runs a
  shot list with the in-mod AutoShot harness (MA_AUTOSHOT) and waits until the game has quit.
.DESCRIPTION
  - Builds into separate dirs (obj/visual, bin/visual) so it never collides with build.ps1 / dist.
  - The scratch data path gets a Mods folder with ONLY the dev zip, and a COPY of your clientsettings.json (the login session
    is needed to start the client). The copy stays local, its modPaths are rewritten so your real Mods folder is never loaded.
    Delete it afterwards with -Cleanup. Nothing under %APPDATA%\VintagestoryData is modified.
  - Only the process this script starts is ever stopped (on timeout).
.EXAMPLE
  node tools/shapepreview/autoshot/make-shotlist.js $env:TEMP\ma\list.json $env:TEMP\ma\shots quick
  powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath $env:TEMP\ma\vsclient -ShotList $env:TEMP\ma\list.json
#>
param(
    [Parameter(Mandatory = $true)][string]$DataPath,
    [string]$ShotList,
    [int]$TimeoutMinutes = 60,
    [string]$World = "autoshot",
    [string]$VintageStoryPath = "G:\Games\Vintagestory",
    [string]$BuildTag = "visual",   # own obj/bin dirs (obj/<tag>, bin/<tag>) so parallel agents never collide
    [switch]$SkipBuild,
    [switch]$PackOnly,
    [switch]$Cleanup,
    [string[]]$ExtraMods = @(),   # other mods' zips to load next to the dev zip (copied into the scratch Mods folder; the originals are only read)
    [string]$PlayStyle = "",   # a new world only: the playstyle it is created with (e.g. surviveandbuild = real terrain, survival)
    # v06-reliability (tools/mp): -PlayerName / -PlayerUid rewrite the scratch settings copy so two clients can join one server that does not
    # verify logins (VerifyPlayerAuth false); -Window "WxH" sets the window size. The client still starts with --openWorld (never --connect: that
    # forwards to an already running client, see AutoShotRunner.Mp.cs MpHopOnce); the shot list "mp.hop" makes it join the server from inside.
    [string]$PlayerName = "",
    [string]$PlayerUid = "",
    [string]$Window = ""
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$proj = Join-Path $root "ModernArsenal"
$settings = Join-Path $DataPath "clientsettings.json"

if ($Cleanup) {
    if (Test-Path $settings) { Remove-Item $settings -Force; Write-Host "Removed the scratch login copy $settings" }
    foreach ($f in @("clientsettings.bkp")) { $p = Join-Path $DataPath $f; if (Test-Path $p) { Remove-Item $p -Force } }
    return
}
if (-not $ShotList -and -not $PackOnly) { throw "-ShotList is required" }

# ---- build + package (own dirs)
$out = Join-Path $proj ("bin\" + $BuildTag)
if (-not $SkipBuild) {
    & "C:\Program Files\dotnet\dotnet.exe" build (Join-Path $proj "ModernArsenal.csproj") -c Release "-p:BaseIntermediateOutputPath=obj/$BuildTag/" "-p:OutputPath=bin/$BuildTag/" "-p:VintageStoryPath=$VintageStoryPath" --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}
$mods = Join-Path $DataPath "Mods"
New-Item -ItemType Directory -Force $mods | Out-Null
Get-ChildItem $mods -Filter *.zip | Remove-Item -Force
$zip = Join-Path $mods "modernarsenal_dev.zip"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $add = {
        param($file, $entry)
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $file, $entry.Replace('\', '/')) | Out-Null
    }
    & $add (Join-Path $proj "modinfo.json") "modinfo.json"
    if (Test-Path (Join-Path $proj "modicon.png")) { & $add (Join-Path $proj "modicon.png") "modicon.png" }
    if (Test-Path (Join-Path $proj "worldconfig.json")) { & $add (Join-Path $proj "worldconfig.json") "worldconfig.json" }   # v053-worldopts: the world settings (Create World screen, /worldconfig)
    & $add (Join-Path $out "ModernArsenal.dll") "ModernArsenal.dll"
    if (Test-Path (Join-Path $out "ModernArsenal.pdb")) { & $add (Join-Path $out "ModernArsenal.pdb") "ModernArsenal.pdb" }
    $assets = Join-Path $proj "assets"
    Get-ChildItem $assets -Recurse -File | ForEach-Object { & $add $_.FullName ("assets/" + $_.FullName.Substring($assets.Length + 1)) }
}
finally { $z.Dispose() }
Write-Host "Dev zip: $zip"
foreach ($em in $ExtraMods) {
    foreach ($emz in ($em -split ',')) {
        if (-not $emz) { continue }
        if (-not (Test-Path $emz)) { throw "extra mod not found: $emz" }
        Copy-Item $emz $mods -Force
        Write-Host ("Extra mod: " + (Split-Path $emz -Leaf))
    }
}
if ($PackOnly) { return }

# ---- client launch (tools/clientlaunch: the Real World rig's rules; docs/DEVELOPMENT.md "Client test runs")
Import-Module (Join-Path $root "tools\clientlaunch\ClientLaunch.psm1") -Force -DisableNameChecking
$tookLocks = $false
try {
    # all three locks (Real World lane 1, vs-client, ma-autoshot) for the whole run; waits while one is held by a live owner, never breaks one.
    # A wrapper script that already holds them (env MA_CLIENTLOCK_OWNER) makes this a no-op.
    $tookLocks = Enter-ClientLocks -Label "autoshot $World"

    # ---- scratch settings (local copy of the login session; never printed)
    if (-not (Test-Path $settings)) {
        Copy-Item (Join-Path $env:APPDATA "VintagestoryData\clientsettings.json") $settings
        Write-Host "Copied clientsettings.json into the scratch data path (local only; remove with -Cleanup)."
    }
    if ($PlayerName) { $env:MA_PLAYERNAME = $PlayerName }; if ($PlayerUid) { $env:MA_PLAYERUID = $PlayerUid }; if ($Window) { $env:MA_WINDOW = $Window }
    Initialize-ClientSettings -Settings $settings -ModsDir $mods
    Remove-Item Env:MA_PLAYERNAME, Env:MA_PLAYERUID, Env:MA_WINDOW -ErrorAction SilentlyContinue

    # ---- launch
    $shotsDir = (Get-Content $ShotList -Raw | ConvertFrom-Json).out
    if ($shotsDir) { New-Item -ItemType Directory -Force $shotsDir | Out-Null; Remove-Item (Join-Path $shotsDir "DONE") -ErrorAction SilentlyContinue }
    $env:MA_AUTOSHOT = (Resolve-Path $ShotList).Path
    $exe = Join-Path $VintageStoryPath "Vintagestory.exe"
    $vsArgs = @("--dataPath", "`"$DataPath`"", "--openWorld", $World)
    if ($PlayStyle) { $vsArgs += @("-p", $PlayStyle) }
    # v06-reliability: a test client with another playeruid fails the online session check ("Bad" = login screen, the client never reaches the world), so
    # the auth server (https://auth3.vintagestory.at) is made unreachable for THIS process only: the client then starts "offline", which is enough
    # to join a server with VerifyPlayerAuth false. (.NET honours HTTPS_PROXY; connections to the local server are not proxied.)
    if ($PlayerUid) { $env:HTTPS_PROXY = "http://127.0.0.1:9"; $env:HTTP_PROXY = "http://127.0.0.1:9"; $env:NO_PROXY = "127.0.0.1,localhost" }
    try {
        $log = if ($shotsDir) { Join-Path $shotsDir "autoshot.log" } else { $null }
        # the window is moved off-screen (never activated) once AutoShot logs "in world", and focus goes back to the window that had it
        $p = Invoke-ClientRun -Exe $exe -ArgumentList $vsArgs -WorkingDirectory $VintageStoryPath -WorldInLog $log -TimeoutMinutes $TimeoutMinutes
    }
    finally {
        Remove-Item Env:\MA_AUTOSHOT -ErrorAction SilentlyContinue
        if ($PlayerUid) { Remove-Item Env:\HTTPS_PROXY, Env:\HTTP_PROXY, Env:\NO_PROXY -ErrorAction SilentlyContinue }
    }
}
finally { if ($tookLocks) { Exit-ClientLocks } }
$done = if ($shotsDir) { Join-Path $shotsDir "DONE" } else { $null }
if ($done -and (Test-Path $done)) { Write-Host ("AutoShot finished: " + (Get-Content $done) + " captures in $shotsDir") }
else { Write-Host "AutoShot did not report DONE; see $shotsDir\autoshot.log and $DataPath\Logs\client-main.log" }

<#
.SYNOPSIS
  Dev only: two-player multiplayer test. Starts a scratch dedicated server (auth check off, everybody admin, PvP on) and two REAL
  clients that join it with --connect under two different names, plays a scripted session (both fire, ADS, reload, shoot each other,
  grenades, then client B is killed twice, during a grenade cook and during a reload, and logs in a third time) and checks the logs
  of all three processes. Runs inside the one-client-at-a-time AutoShot lock (it holds the lock for the two clients together).
.EXAMPLE
  powershell -File tools/mp/run-mp.ps1             # builds the worktree first
  powershell -File tools/mp/run-mp.ps1 -SkipBuild  # reuse the last build (BuildTag mp)
  powershell -File tools/mp/run-mp.ps1 -Scenario gaps   # v052-gaps: A watches B draw from the sling, thrust, hit a block, stow (frames in out-a)
  powershell -File tools/mp/run-mp.ps1 -Scenario laser  # v0.600: A watches B's laser beam in the hold and aim poses (frames in out-a)
  powershell -File tools/mp/run-mp.ps1 -Scenario guns   # v0.700: TT-33, MG 42, sawn-off in the holster, extended magazine, saw button, Simple Ammo
.NOTES
  Works because a server with "VerifyPlayerAuth": false takes the name and uid a client sends, so the login session in the scratch copy of
  clientsettings.json is not checked and the second client only needs a different playername / playeruid (rewritten in ITS scratch copy).
  Nothing under %APPDATA%\VintagestoryData is written; only processes started here are stopped.
  Result: summary on the console, exit code 0 = PASS. Logs: <Work>\server\Logs, <Work>\client*\Logs, <Work>\out-*\autoshot.log.
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-mp"),
    [string]$BuildTag = "mp",
    [string]$Game = "G:\Games\Vintagestory",
    [int]$Port = 0,
    [switch]$SkipBuild,
    [ValidateSet("default", "gaps", "laser", "guns")][string]$Scenario = "default"
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$run = Join-Path $root "tools\shapepreview\autoshot\run.ps1"
if ($Port -le 0) { $l = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $l.Start(); $Port = $l.LocalEndpoint.Port; $l.Stop() }
Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $Work | Out-Null
$srvData = Join-Path $Work "server"; $srvMods = Join-Path $Work "servermods"
New-Item -ItemType Directory -Force $srvData, $srvMods | Out-Null

# the client locks (Real World lane 1, vs-client, ma-autoshot; tools/clientlaunch) are held over the server and both clients; run.ps1 sees them held
Import-Module (Join-Path $root "tools\clientlaunch\ClientLaunch.psm1") -Force -DisableNameChecking
$tookLocks = Enter-ClientLocks -Label "mp"
$server = $null
# Safety: two clients on one machine need distinct --openWorld starts (see AutoShotRunner.Mp.cs MpHopOnce). Any other running client is left alone,
# but its presence makes the run slower and unreliable, so say so.
$others = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq "Vintagestory" }
if ($others) { Write-Host "NOTE: other Vintage Story client processes are running (left alone): $($others.Id -join ', ')" }
function Stop-ClientByData([string]$data) {
    # only the client started with THIS scratch data path
    Get-CimInstance Win32_Process -Filter "Name like 'Vintagestory%'" | Where-Object { $_.CommandLine -like "*$data*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue; Write-Host "killed client pid $($_.ProcessId) ($data)" }
}
function Start-Client([string]$tag, [string]$name, [string]$uid, [string]$list) {
    $data = Join-Path $Work $tag
    $a = @("-NoProfile", "-File", "`"$run`"", "-DataPath", "`"$data`"", "-ShotList", "`"$list`"", "-BuildTag", $BuildTag, "-TimeoutMinutes", "14",
        "-PlayerName", $name, "-PlayerUid", $uid, "-Window", "800x450", "-SkipBuild")
    Start-Process powershell -ArgumentList $a -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $Work "$tag-run.txt")
}
function Wait-Started([string]$tag) {
    # a client launcher waits (up to 30 min) while a foreign client runs: the marker timeouts below count from the real start
    $f = Join-Path $Work "$tag-run.txt"; $end = (Get-Date).AddMinutes(31)
    while ((Get-Date) -lt $end -and -not ((Test-Path $f) -and (Select-String -Path $f -Pattern 'Started Vintage Story pid' -Quiet))) { Start-Sleep 1 }
}
function Wait-Marker([string]$file, [int]$seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end -and -not (Test-Path (Join-Path $Work "sync\$file"))) { Start-Sleep 1 }
    return (Test-Path (Join-Path $Work "sync\$file"))
}
try {
    # v0.700: wait for it before the server starts; held back one by one, the clients all joined at once and the session failed.
    Wait-NoForeignClient -MaxWaitMinutes 60
    # ---- build once, pack the dev zip, give the server a copy of it
    $pack = @{ DataPath = (Join-Path $Work "clientA"); BuildTag = $BuildTag; PackOnly = $true }
    if ($SkipBuild) { $pack.SkipBuild = $true }
    & $run @pack
    Copy-Item (Join-Path $Work "clientA\Mods\modernarsenal_dev.zip") $srvMods -Force
    node (Join-Path $PSScriptRoot "make-mp-shotlists.js") $Work $Port $Scenario

    # ---- server
    $save = (Join-Path $srvData "Saves\mptest.vcdbs") -replace '\\', '/'
    $cfg = "{ VerifyPlayerAuth: false, DefaultRoleCode: 'admin', AllowPvP: true, MaxClients: 8, WorldConfig: { PlayStyle: 'creativebuilding', WorldType: 'superflat', WorldName: 'mptest', Seed: '1', WorldConfiguration: { spawnRadius: '0' }, SaveFileLocation: '$save' } }"
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = Join-Path $Game "VintagestoryServer.exe"
    $psi.Arguments = "--dataPath `"$srvData`" --addModPath `"$srvMods`" --port $Port --withconfig `"$cfg`""
    $psi.WorkingDirectory = $Game
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $psi.EnvironmentVariables["MA_AUTOSHOT"] = (Join-Path $Work "a.json")   # registers /mashot on the server (dev only)
    $server = [Diagnostics.Process]::Start($psi)
    $null = $server.StandardOutput.ReadToEndAsync()
    $log = Join-Path $srvData "Logs\server-main.log"; $ready = $false
    for ($i = 0; $i -lt 90; $i++) { Start-Sleep 2; if ((Test-Path $log) -and ((Get-Content $log -Raw) -match 'Dedicated Server now running')) { $ready = $true; break } }
    if (-not $ready) { throw "server did not start, see $log" }
    Write-Host "server ready on port $Port (pid $($server.Id))"

    if ($Scenario -in "gaps", "laser", "guns") {   # v0.600 laser: A watches B's laser beam
        # ---- v052-gaps: A observes, B acts; both end on their own
        $pA = Start-Client "clientA" "MaA" "matesta0000000000000001" (Join-Path $Work "a.json")
        Start-Sleep 8
        $pB1 = Start-Client "clientB1" "MaB" "matestb0000000000000002" (Join-Path $Work "b1.json")
        $end = (Get-Date).AddMinutes(10)
        while ((Get-Date) -lt $end -and -not ($pA.HasExited -and $pB1.HasExited)) { Start-Sleep 2 }
        Start-Sleep 3
    } else {
    # ---- clients: A stays; B logs in three times
    $pA = Start-Client "clientA" "MaA" "matesta0000000000000001" (Join-Path $Work "a.json")
    Start-Sleep 8
    $pB1 = Start-Client "clientB1" "MaB" "matestb0000000000000002" (Join-Path $Work "b1.json")
    Wait-Started "clientA"; Wait-Started "clientB1"
    if (-not (Wait-Marker "B1_cooking" 360)) { Write-Host "B1 never reached the cook phase" }
    Start-Sleep 1; Stop-ClientByData (Join-Path $Work "clientB1")   # a disconnect with the pin pulled
    Start-Sleep 6
    $pB2 = Start-Client "clientB2" "MaB" "matestb0000000000000002" (Join-Path $Work "b2.json")
    Wait-Started "clientB2"
    if (-not (Wait-Marker "B2_reloading" 200)) { Write-Host "B2 never reached the reload phase" }
    Start-Sleep 1; Stop-ClientByData (Join-Path $Work "clientB2")   # a disconnect during a reload
    Start-Sleep 6
    $pB3 = Start-Client "clientB3" "MaB" "matestb0000000000000002" (Join-Path $Work "b3.json")
    Wait-Started "clientB3"
    $end = (Get-Date).AddMinutes(8)
    while ((Get-Date) -lt $end -and -not ($pA.HasExited -and $pB3.HasExited)) { Start-Sleep 2 }
    Start-Sleep 3
    }
}
finally {
    foreach ($t in "clientA", "clientB1", "clientB2", "clientB3") { Stop-ClientByData (Join-Path $Work $t) }
    if ($server -and -not $server.HasExited) {
        try { $server.StandardInput.WriteLine('/stop'); $server.StandardInput.Flush() } catch {}
        if (-not $server.WaitForExit(15000)) { $server.Kill() }
    }
    foreach ($t in "clientA", "clientB1", "clientB2", "clientB3") { & $run -DataPath (Join-Path $Work $t) -Cleanup }   # delete the scratch login copies
    if ($tookLocks) { Exit-ClientLocks }
}
node (Join-Path $PSScriptRoot "summarize-mp.js") $Work
exit $LASTEXITCODE

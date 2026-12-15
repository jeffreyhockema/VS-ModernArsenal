<#
.SYNOPSIS
  Dev only (v053-worldopts): a fresh survival join with non-default world settings, checked in the real client. Starts a scratch dedicated
  server whose new world has maStarterWeapon = smle and maFpArms = gloved (survival, superflat, auth check off, admin role), then one real
  client that hops onto it (AutoShot "mp" scenario "shots") and captures the starting kit, the arms and the handbook page
  (v053-worldopts-shots.js). Takes BOTH client locks (%LOCALAPPDATA%\vs-client.lock with an owner file, %TEMP%\ma-autoshot.lock), waits while
  either is held (never removes a lock it did not take), releases both at the end, also on failure. Only processes started here are stopped.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-worldopts-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-worldopts-run.ps1 -Starter r870 -Era 1918 -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-worldopts"),
    [string]$Starter = "smle",
    [string]$Arms = "gloved",
    [string]$Era = "0",
    [string]$BuildTag = "v053-worldopts",
    [string]$Game = "G:\Games\Vintagestory",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$run = Join-Path $root "tools\shapepreview\autoshot\run.ps1"
$l = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $l.Start(); $Port = $l.LocalEndpoint.Port; $l.Stop()
Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue
$srvData = Join-Path $Work "server"; $srvMods = Join-Path $Work "servermods"; $cliData = Join-Path $Work "client"; $shots = Join-Path $Work "shots"
New-Item -ItemType Directory -Force $srvData, $srvMods, $cliData | Out-Null
$list = Join-Path $Work "list.json"
node (Join-Path $PSScriptRoot "v053-worldopts-shots.js") $list $shots "127.0.0.1:$Port"

# ---- both client locks (other projects share this machine)
$vsLock = Join-Path $env:LOCALAPPDATA "vs-client.lock"; $maLock = Join-Path $env:TEMP "ma-autoshot.lock"
$haveVs = $false; $haveMa = $false; $server = $null; $client = $null
try {
    while (-not $haveVs) {
        try { New-Item -ItemType Directory $vsLock -ErrorAction Stop | Out-Null; Set-Content (Join-Path $vsLock "owner") "Modern Arsenal v053-worldopts"; $haveVs = $true }
        catch { Write-Host ("vs-client.lock held by " + ((Get-Content (Join-Path $vsLock "owner") -ErrorAction SilentlyContinue) -join ' ') + "; waiting 90 s"); Start-Sleep -Seconds 90 }
    }
    while (-not $haveMa) {
        try { New-Item -ItemType Directory $maLock -ErrorAction Stop | Out-Null; $haveMa = $true }
        catch { Write-Host "ma-autoshot.lock held; waiting 60 s"; Start-Sleep -Seconds 60 }
    }
    Write-Host "both client locks taken"

    # ---- build + pack once; the server gets a copy of the dev zip
    $pack = @{ DataPath = $cliData; BuildTag = $BuildTag; PackOnly = $true }
    if ($SkipBuild) { $pack.SkipBuild = $true }
    & $run @pack
    Copy-Item (Join-Path $cliData "Mods\modernarsenal_dev.zip") $srvMods -Force

    # ---- server: a NEW survival world made with the world settings under test
    $save = (Join-Path $srvData "Saves\wotest.vcdbs") -replace '\\', '/'
    $cfg = "{ VerifyPlayerAuth: false, DefaultRoleCode: 'admin', MaxClients: 4, WorldConfig: { PlayStyle: 'surviveandbuild', WorldType: 'superflat', WorldName: 'wotest', Seed: '1', WorldConfiguration: { spawnRadius: '0', maStarterWeapon: '$Starter', maFpArms: '$Arms', maEraLimit: '$Era' }, SaveFileLocation: '$save' } }"
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = Join-Path $Game "VintagestoryServer.exe"
    $psi.Arguments = "--dataPath `"$srvData`" --addModPath `"$srvMods`" --port $Port --withconfig `"$cfg`""
    $psi.WorkingDirectory = $Game
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $psi.EnvironmentVariables["MA_AUTOSHOT"] = $list   # registers /mashot on the server (dev only)
    $server = [Diagnostics.Process]::Start($psi)
    $null = $server.StandardOutput.ReadToEndAsync()
    $slog = Join-Path $srvData "Logs\server-main.log"; $ready = $false
    for ($i = 0; $i -lt 120; $i++) { Start-Sleep 2; if ((Test-Path $slog) -and ((Get-Content $slog -Raw) -match 'Dedicated Server now running')) { $ready = $true; break } }
    if (-not $ready) { throw "server did not start, see $slog" }
    Write-Host "server ready on port $Port (pid $($server.Id))"

    # ---- the client (hops from its scratch singleplayer world onto the server)
    & $run -DataPath $cliData -ShotList $list -BuildTag $BuildTag -TimeoutMinutes 12 -PlayerName "MaWorldOpts" -PlayerUid "maworldopts000000000001" -SkipBuild
}
finally {
    Get-CimInstance Win32_Process -Filter "Name like 'Vintagestory%'" | Where-Object { $_.CommandLine -like "*$cliData*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue; Write-Host "stopped our client pid $($_.ProcessId)" }
    if ($server -and -not $server.HasExited) {
        try { $server.StandardInput.WriteLine('/stop'); $server.StandardInput.Flush() } catch {}
        if (-not $server.WaitForExit(15000)) { $server.Kill() }
    }
    & $run -DataPath $cliData -Cleanup   # the scratch login copy
    if ($haveMa) { Remove-Item $maLock -Recurse -Force -ErrorAction SilentlyContinue }
    if ($haveVs) { Remove-Item $vsLock -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "locks released"
}
$alog = Join-Path $shots "autoshot.log"
if (Test-Path $alog) { Select-String -Path $alog -Pattern "WARNING|ERROR|hop|confirmed|DONE" | ForEach-Object { $_.Line } }
Select-String -Path (Join-Path $srvData "Logs\server-main.log") -Pattern "ModernArsenal.*(Starting kit|Error|Warning)|\[Error\]" -ErrorAction SilentlyContinue | ForEach-Object { $_.Line }
Get-ChildItem (Join-Path $cliData "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed|FpArmsStyle)" | Select-Object -First 30 | ForEach-Object { $_.Line } }

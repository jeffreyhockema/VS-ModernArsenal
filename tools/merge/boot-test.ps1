<#
  Headless dedicated-server boot test. Uses a scratch data dir (never %APPDATA%) and a mods dir holding only the built zip.
  Usage: powershell -File tools\merge\boot-test.ps1 [-Scratch <dir>] [-Zip <zip>] [-ExtraMods <folder | zip,zip,...>] [-FailOnError]
  -ExtraMods copies every *.zip of the folder (or the listed zips) into the scratch mods dir next to our zip (compatibility matrix,
  docs/COMPATIBILITY.md). A user's own Mods folder may be passed: it is only ever READ (files are copied out), never written.
  -FailOnError exits 1 when the server never became ready or the main log has [Error]/[Fatal] lines (errors>0).
  Prints every log line that mentions modernarsenal or is a Warning/Error/Exception (minus known vanilla noise).
#>
param(
  # Unique scratch dir + free port per run, so several agents can boot-test at the same time without colliding
  # (and never clash with the user's own dev servers).
  [string]$Scratch = (Join-Path $env:TEMP ("ma-vsserver-" + $PID)),
  [int]$Port = 0,
  # review-2026-12: the zip of the current modinfo version; the newest zip in dist/ only when that one is missing
  [string]$Zip = $(
    $dist = Join-Path $PSScriptRoot "..\..\dist"
    $ver = (Get-Content (Join-Path $PSScriptRoot "..\..\ModernArsenal\modinfo.json") -Raw | ConvertFrom-Json).version
    $cur = Join-Path $dist ("modernarsenal_" + $ver + ".zip")
    if (Test-Path $cur) { (Resolve-Path $cur).Path } else { (Get-ChildItem $dist -Filter "modernarsenal_*.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName }
  ),
  [string]$Game = "G:\Games\Vintagestory",
  [string[]]$ExtraMods = @(),
  [switch]$FailOnError,
  # v052-era: seed the gun era cap. -EraLimit writes ModConfig/modernarsenal.json {EraLimit}; -WorldEra seeds the world setting maEraLimit through --withconfig
  [string]$EraLimit = "",
  [string]$WorldEra = "",
  # v053-worldopts: more world settings for --withconfig, as key: 'value' pairs (for example "maStarterWeapon: 'smle', maFpArms: 'gloved'")
  [string]$WorldConfig = "",
  # v053-worldopts: a file copied as ModConfig/modernarsenal.json; wins over -EraLimit and -SimpleAmmo
  [string]$ModConfigFile = "",
  # v053-simpleammo: -SimpleAmmo writes ModConfig/modernarsenal.json {SimpleAmmo} (-1 off, 0 world setting, 1 on); -WorldSimpleAmmo seeds the world setting maSimpleAmmo (true/false)
  [string]$SimpleAmmo = "",
  [string]$WorldSimpleAmmo = "",
  # v0.700: seeds the world setting maSpecialAmmo (true/false)
  [string]$WorldSpecialAmmo = ""
)
if ($Port -le 0) {
  # ask the OS for a free TCP port
  $l = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $l.Start(); $Port = $l.LocalEndpoint.Port; $l.Stop()
}
"scratch=$Scratch port=$Port"
$data = Join-Path $Scratch "data"; $mods = Join-Path $Scratch "mods"
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $data, $mods -Force | Out-Null
Copy-Item $Zip $mods -Force
$cfg = @()
if ($EraLimit -ne "") { $cfg += ('"EraLimit": ' + $EraLimit) }
if ($SimpleAmmo -ne "") { $cfg += ('"SimpleAmmo": ' + $SimpleAmmo) }   # v053-simpleammo
if ($cfg.Count -gt 0) { New-Item -ItemType Directory (Join-Path $data "ModConfig") -Force | Out-Null; Set-Content (Join-Path $data "ModConfig\modernarsenal.json") ('{' + ($cfg -join ', ') + '}') -Encoding ascii }
if ($ModConfigFile -ne "") { New-Item -ItemType Directory (Join-Path $data "ModConfig") -Force | Out-Null; Copy-Item $ModConfigFile (Join-Path $data "ModConfig\modernarsenal.json") -Force }   # v053-worldopts: wins over -EraLimit / -SimpleAmmo
foreach ($e in $ExtraMods) {
  if (Test-Path $e -PathType Container) { Get-ChildItem $e -Filter *.zip | ForEach-Object { Copy-Item $_.FullName $mods -Force; "extra mod: $($_.Name)" } }
  elseif (Test-Path $e) { Copy-Item $e $mods -Force; "extra mod: $(Split-Path $e -Leaf)" }
  else { "WARNING: extra mod path not found: $e" }
}
$psi = New-Object Diagnostics.ProcessStartInfo
$psi.FileName = Join-Path $Game "VintagestoryServer.exe"
$psi.Arguments = "--dataPath `"$data`" --addModPath `"$mods`" --port $Port"
$wc = @(); if ($WorldEra -ne "") { $wc += "maEraLimit: '$WorldEra'" }; if ($WorldConfig -ne "") { $wc += $WorldConfig }
if ($WorldSimpleAmmo -ne "") { $wc += "maSimpleAmmo: $WorldSimpleAmmo" }   # v053-simpleammo
if ($WorldSpecialAmmo -ne "") { $wc += "maSpecialAmmo: $WorldSpecialAmmo" }   # v0.700
if ($wc.Count -gt 0) { $psi.Arguments += " --withconfig `"{ WorldConfig: { WorldConfiguration: { " + ($wc -join ", ") + " } } }`"" }   # v052-era / v053-worldopts / v053-simpleammo: the world settings, as the Create World screen would set them
$psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
$p = [Diagnostics.Process]::Start($psi)
$null = $p.StandardOutput.ReadToEndAsync()
$log = Join-Path $data "Logs\server-main.log"; $ready = $false
for ($i = 0; $i -lt 90; $i++) { Start-Sleep 2; if ((Test-Path $log) -and ((Get-Content $log -Raw) -match 'Dedicated Server now running')) { $ready = $true; break } }
"ready=$ready"
Start-Sleep 8
try { $p.StandardInput.WriteLine('/stop'); $p.StandardInput.Flush() } catch {}
if (-not $p.WaitForExit(20000)) { "server ignored /stop on stdin, killing"; $p.Kill() }   # stdin /stop is not honoured when redirected; kill is fine for a scratch world
Get-ChildItem (Join-Path $data "Logs") -Filter *.log | ForEach-Object {
  Get-Content $_.FullName | Select-String -Pattern 'modernarsenal|ModernArsenal|\[(Error|Warning|Fatal)\]|Exception' | Where-Object { $_ -notmatch 'Server overloaded|advertise' } | ForEach-Object { "$((Split-Path $_.Path -Leaf)): $($_.Line)" }
}
# Summary line agents can grep: counts of Error/Fatal lines in the main log.
$errCount = @(Select-String -Path (Join-Path $data "Logs\server-main.log") -Pattern '\[(Error|Fatal)\]' -ErrorAction SilentlyContinue).Count
"errors=$errCount"
# v07-bridge: the mod pushes modernarsenal:bridge and modernarsenal:noise at GameReady and logs the answers; both lines must be there
$selfTest = @(Select-String -Path (Join-Path $data "Logs\server-main.log") -Pattern 'bridge self-test OK', 'noise self-test OK' -ErrorAction SilentlyContinue).Count
"bridge-selftest-lines=$selfTest"
# v053-simpleammo: the mode line and the GameReady leak check
Select-String -Path (Join-Path $data "Logs\server-main.log") -Pattern 'Simple Ammo' -ErrorAction SilentlyContinue | Select-Object -First 3 | ForEach-Object { "simpleammo: " + $_.Line }
Start-Sleep 2
Remove-Item $Scratch -Recurse -Force -ErrorAction SilentlyContinue   # per-run scratch; logs already printed above
if ($FailOnError -and $ready -and $selfTest -lt 2) { "BOOT FAIL (bridge / noise self-test lines missing)"; exit 1 }
if ($FailOnError -and ((-not $ready) -or $errCount -gt 0)) { "BOOT FAIL (ready=$ready errors=$errCount)"; exit 1 }

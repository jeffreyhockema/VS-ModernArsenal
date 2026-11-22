<#
.SYNOPSIS
  Dev only: creates the ModDB screenshot world (real survival terrain, a FIXED seed so the spots in shots.js stay valid) in a
  scratch data path, with the dedicated server (the client's --openWorld can only make worlds with a random seed), then stops it.
.DESCRIPTION
  Vanilla only (no mods are loaded for the creation). Never touches %APPDATA%\VintagestoryData. Only the server process this script
  starts is ever stopped. Skips everything when the save already exists.
.EXAMPLE
  powershell -File tools/moddb/make-world.ps1 -DataPath $env:TEMP\ma-shots\vsclient
#>
param(
    [Parameter(Mandatory = $true)][string]$DataPath,
    [string]$World = "moddb",
    [string]$Seed = "421337",
    [string]$VintageStoryPath = "G:\Games\Vintagestory"
)
$ErrorActionPreference = "Stop"
$save = Join-Path $DataPath ("Saves\" + $World + ".vcdbs")
if (Test-Path $save) { Write-Host "World exists: $save"; return }
New-Item -ItemType Directory -Force (Split-Path $save) | Out-Null
$srv = Join-Path $DataPath "_server"
if (Test-Path $srv) { Remove-Item -Recurse -Force $srv }
New-Item -ItemType Directory -Force $srv | Out-Null
$cfg = "{ WorldConfig: { Seed: '$Seed', WorldType: 'standard', PlayStyle: 'surviveandbuild', WorldName: '$World', SaveFileLocation: '" + ($save -replace '\\', '/') + "', MapSizeY: 256 } }"
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = Join-Path $VintageStoryPath "VintagestoryServer.exe"
$psi.Arguments = "--dataPath `"$srv`" --port 42987 --withconfig `"$cfg`""   # own port: the user may run another server
$psi.WorkingDirectory = $VintageStoryPath
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true   # discarded (the log file has it)
$p = [System.Diagnostics.Process]::Start($psi)
$p.BeginOutputReadLine()
Write-Host ("Creating world '$World' seed $Seed (server pid " + $p.Id + ")")
$log = Join-Path $srv "Logs\server-main.log"
$deadline = (Get-Date).AddMinutes(10)
while (-not $p.HasExited -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 3
    if ((Test-Path $log) -and (Select-String -Path $log -Pattern "Dedicated Server now running" -Quiet)) {
        Start-Sleep -Seconds 5
        $p.StandardInput.Write("/stop`r`n"); $p.StandardInput.Flush()
        break
    }
}
if (-not $p.WaitForExit(300000)) { Write-Host "Server did not stop: killing our own pid $($p.Id)"; $p.Kill() }
if (-not (Test-Path $save)) { throw "world creation failed, see $srv\Logs" }
Write-Host "World created: $save"

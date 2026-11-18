<#
  Headless dedicated-server boot test. Uses a scratch data dir (never %APPDATA%) and a mods dir holding only the built zip.
  Usage: powershell -File tools\merge\boot-test.ps1 [-Scratch <dir>] [-Zip <zip>]
  Prints every log line that mentions modernarsenal or is a Warning/Error/Exception (minus known vanilla noise).
#>
param(
  [string]$Scratch = (Join-Path $env:TEMP "ma-vsserver"),
  [string]$Zip = (Join-Path $PSScriptRoot "..\..\dist\modernarsenal_0.1.0.zip"),
  [string]$Game = "G:\Games\Vintagestory"
)
$data = Join-Path $Scratch "data"; $mods = Join-Path $Scratch "mods"
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $data, $mods -Force | Out-Null
Copy-Item $Zip $mods -Force
$psi = New-Object Diagnostics.ProcessStartInfo
$psi.FileName = Join-Path $Game "VintagestoryServer.exe"
$psi.Arguments = "--dataPath `"$data`" --addModPath `"$mods`" --port 42999"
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

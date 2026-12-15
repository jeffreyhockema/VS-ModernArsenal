<#
.SYNOPSIS
  Builds Modern Arsenal (Release) and packages dist/modernarsenal_<version>.zip.
.PARAMETER Install
  Copy the zip into %APPDATA%\VintagestoryData\Mods (older modernarsenal_*.zip are removed first).
.PARAMETER Configuration
  Build configuration (default Release).
.PARAMETER VintageStoryPath
  Game install directory (default G:\Games\Vintagestory).
.PARAMETER IncludePdb
  Also ship ModernArsenal.pdb in the zip (line numbers in crash reports). Off by default: the release zip stays free of source paths.
#>
param(
    [switch]$Install,
    [string]$Configuration = "Release",
    [string]$VintageStoryPath = "G:\Games\Vintagestory",
    [switch]$IncludePdb
)

$ErrorActionPreference = "Stop"
$dotnet  = "C:\Program Files\dotnet\dotnet.exe"
$root    = $PSScriptRoot
$projDir = Join-Path $root "ModernArsenal"
$proj    = Join-Path $projDir "ModernArsenal.csproj"
$outDir  = Join-Path $projDir "bin\$Configuration"
$distDir = Join-Path $root "dist"

if (-not (Test-Path $dotnet)) { throw "dotnet not found at $dotnet" }

# Version comes from modinfo.json (single source of truth).
$modinfo = Get-Content (Join-Path $projDir "modinfo.json") -Raw | ConvertFrom-Json
$version = $modinfo.version
$modid   = $modinfo.modid

Write-Host "Building $modid $version ($Configuration)..."
& $dotnet build $proj -c $Configuration -p:VintageStoryPath=$VintageStoryPath --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE)" }

# Stage the zip contents: zip root must be the mod root (modinfo.json at the top level).
$stage = Join-Path $distDir "stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

Copy-Item (Join-Path $projDir "modinfo.json") $stage
Copy-Item (Join-Path $projDir "worldconfig.json") $stage   # v052-era: the Gun era world setting (Create World screen); must sit at the zip root
$icon = Join-Path $projDir "modicon.png"
if (Test-Path $icon) { Copy-Item $icon $stage }
Copy-Item (Join-Path $outDir "ModernArsenal.dll") $stage
if ($IncludePdb) {
    $pdb = Join-Path $outDir "ModernArsenal.pdb"
    if (Test-Path $pdb) { Copy-Item $pdb $stage }
}
$assets = Join-Path $projDir "assets"
if (Test-Path $assets) { Copy-Item $assets (Join-Path $stage "assets") -Recurse }
# Licence + credits ship at the zip root (never inside assets/*/sounds: VS decodes every file there as Ogg).
foreach ($f in @((Join-Path $projDir "CREDITS-SOUNDS.md"), (Join-Path $root "LICENSE"), (Join-Path $root "LICENSE-CONTENT"))) {
    if (Test-Path $f) { Copy-Item $f $stage }
}
# Guard: anything but .ogg under a sounds folder breaks VS's async sound loader for the whole mod.
$badSound = Get-ChildItem (Join-Path $stage "assets") -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\sounds\\' -and $_.Extension -ne '.ogg' }
if ($badSound) { throw "Non-.ogg files under a sounds folder (VS would try to decode them): $($badSound.FullName -join ', ')" }

$zipPath = Join-Path $distDir "${modid}_$version.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

# Use ZipArchive directly so entry names use forward slashes (Compress-Archive in PS 5.1 writes backslashes).
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $stageFull = (Resolve-Path $stage).Path.TrimEnd('\')
    Get-ChildItem $stageFull -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($stageFull.Length + 1).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal)
    }
}
finally { $zip.Dispose() }
Remove-Item $stage -Recurse -Force

$sizeKb = [math]::Round((Get-Item $zipPath).Length / 1KB)
Write-Host "Packaged $zipPath ($sizeKb KB)"

if ($Install) {
    $modsDir = Join-Path $env:APPDATA "VintagestoryData\Mods"
    New-Item -ItemType Directory -Path $modsDir -Force | Out-Null
    Get-ChildItem $modsDir -Filter "${modid}_*.zip" -ErrorAction SilentlyContinue | Remove-Item -Force
    Copy-Item $zipPath $modsDir
    Write-Host "Installed to $modsDir"
}

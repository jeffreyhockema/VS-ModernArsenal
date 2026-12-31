<#
.SYNOPSIS
  One command for the whole Modern Arsenal release pipeline: generators (dependency order) -> validators -> unit tests -> Release build + zip -> boot test.
  Stops at the first failing step (named in the output) and exits 1; prints a PASS/FAIL table at the end.

.DESCRIPTION
  Generator order (each step needs the ones above it; see docs/DEVELOPMENT.md):
    [-Textures]  texgen gen, texgen gen-v06g (the palette tiles: FIRST, the model generators colour their detail atlases from them)
    [-Models]    modelgen gen-a, gen-b, misc, rack, bayonet, gen-v06g, arms, dummy, gore chunks   (shapes; slow-ish, art territory; gen-b and misc also build the v0.6 M79, M203 and 40 mm shapes)
    [-Textures]  texgen-misc, ammo-types, killmarker, rust, camo, meteoric, arms, fxgen, gore decals/flecks   (PNGs; slow; rust and camo read the models' detail atlases)
    [-Sounds]    gore sounds, bullet flight sounds, bayonet sounds, soundsrc/process.js (only if the downloads exist), soundgen/gen-hearing (distant shots, ear ring), then loudness --apply
                 (every sound encoder runs bitexact, so a re-run without recipe changes leaves the files byte-identical)
    always:      gen-feedback -> gore gen-targets -> gore gen-partmaps -> v06g-viewmodel-seed --write -> v06g-mech-clips
                 -> tppose gen --write -> derive-transforms --write -> derive-anchors --write -> ballistics-data -> gen-v06-bayonet
                 -> gen.js (items, recipes, lang, guide, merge-transforms; also runs gen-v06-launchers) -> gen-rusted -> gen-v07-bridge (corroded rounds) -> gen-showcase
                 -> gen-v06-audio -> gen-v06-holster -> gen-v06-tripod -> gen-simpleammo
                 -> gen-guide (second pass: now sees the rusted items) -> gen-v06-smallwins -> gen-v06-feedback -> merge-lang
    validators:  validate-json, validate-refs (+ z-fight), arms-zfight (posed FP arms), validate-completeness, lang-coverage, check-guide-links, loudness --check
    then:        dotnet test tests/ModernArsenal.Tests, build.ps1 (Release, zip), boot-test.ps1 (fails on errors>0), changelog excerpt, zip path/size.

  The generators REWRITE item JSON and config files: do not run them while art batches or other workstreams are mid-edit.
  Use -Check (read-only verification of the current tree) or -DryRun (just print the plan) instead.

.PARAMETER Check
  Read-only: skips every generator that writes (only the five staleness checks run: merge-lang, gen-partmaps, v06g-viewmodel-seed, v06g-mech-clips, README tables), then validators, tests, build and boot test.
.PARAMETER DryRun
  Prints the steps that would run (with the switches given) and exits 0. Runs nothing.
.PARAMETER SkipGen
  Skip all generators (same as -Check but also skips the five staleness checks).
.PARAMETER Models / Textures / Sounds
  Also run the slow or download-dependent asset generators (off by default).
.PARAMETER SkipTests / SkipBoot
  Skip the unit tests / the headless-server boot test.
.PARAMETER Install
  Pass -Install to build.ps1 (copies the zip into the user's Mods folder; removes older modernarsenal zips there). Not done unless asked.
.PARAMETER ExtraMods
  Passed to boot-test.ps1 (-ExtraMods): zips or a folder of zips to load next to ours (compatibility matrix).
#>
param(
    [switch]$Check,
    [switch]$DryRun,
    [switch]$SkipGen,
    [switch]$Models,
    [switch]$Textures,
    [switch]$Sounds,
    [switch]$SkipTests,
    [switch]$SkipBoot,
    [switch]$Install,
    [string[]]$ExtraMods = @(),
    [string]$VintageStoryPath = "G:\Games\Vintagestory"
)
$ErrorActionPreference = "Stop"
$root   = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$dotnet = "C:\Program Files\dotnet\dotnet.exe"
$node   = "node"
$tools  = Join-Path $root "tools"

$steps = New-Object System.Collections.Generic.List[object]
function Add-Step([string]$Name, [string]$Kind, [scriptblock]$Run) { $script:steps.Add([pscustomobject]@{ Name = $Name; Kind = $Kind; Run = $Run; Result = "-"; Secs = 0 }) }
function Node-Step([string]$Name, [string]$Kind, [string]$Script, [string[]]$StepArgs = @()) {   # not $Args: that is an automatic variable, and the arguments were silently dropped
    $sb = [scriptblock]::Create("& `$script:node '$(Join-Path $script:root $Script)' $($StepArgs -join ' ')")
    Add-Step $Name $Kind $sb
}

# ------------------------------------------------------------------ generators
if (-not $SkipGen) {
    if ($Check) {
        # read-only staleness checks only
        Node-Step "check: lang merge is current (merge-lang --check)" "check" "tools/datagen/merge-lang.js" @("--check")
        Node-Step "check: gore part maps valid (gen-partmaps --check)" "check" "tools/gore/gen-partmaps.js" @("--check")
        # v06p-integration: the v0.6 gun pack's first-person data must be current before derive-transforms reads guns.<id>.sight
        Node-Step "check: gun pack view-model seed is current (v06g-viewmodel-seed --check)" "check" "tools/shapepreview/v06g-viewmodel-seed.js" @("--check")
        Node-Step "check: gun pack action clips are current (v06g-mech-clips --check)" "check" "tools/shapepreview/v06g-mech-clips.js" @("--check")
        # review-2026-12: the README tables go stale when loads or handloading data change
        Node-Step "check: README tables are current (gen-readme-tables --check)" "check" "tools/docs/gen-readme-tables.js" @("--check")
    } else {
        if ($Textures) {
            # v06p-integration: the palette tiles come FIRST: every model generator (gen-a, gen-b, misc, gen-v06g) reads textures/item/gun/mat/*.png
            # to colour its detail atlases, so with the tiles after the models a palette change needed a second full run to settle
            Node-Step "gen textures: palettes/GUI/bench (texgen/gen)" "gen" "tools/texgen/gen.js"
            Node-Step "gen textures: v0.6 gun pack palette tiles (texgen/gen-v06g)" "gen" "tools/texgen/gen-v06g.js"   # v06g-gunpack: before the models, rust and camo
        }
        if ($Models) {
            Node-Step "gen models: gun shapes A (modelgen/gen-a)" "gen" "tools/modelgen/gen-a.js"
            Node-Step "gen models: gun shapes B (modelgen/gen-b)" "gen" "tools/modelgen/gen-b.js"
            Node-Step "gen models: misc shapes (modelgen-misc)" "gen" "tools/modelgen-misc.js"
            Node-Step "gen models: v07 corroded ammo shapes (modelgen/gen-v07-bridge; reads the standard ammo shapes of misc)" "gen" "tools/modelgen/gen-v07-bridge.js"   # v07-bridge
            Node-Step "gen models: gun rack (modelgen-rack)" "gen" "tools/modelgen-rack.js"
            Node-Step "gen models: bayonets (modelgen-bayonet)" "gen" "tools/modelgen-bayonet.js"   # v06-bayonet
            # v06g-gunpack: the 1915+ gun pack shapes (8 guns + detail atlases + mount points); needs its palette tiles from texgen/gen-v06g (above) only for the PNGs
            Node-Step "gen models: v0.6 gun pack (modelgen/gen-v06g)" "gen" "tools/modelgen/gen-v06g.js"
            Node-Step "gen models: fitted extended magazines (modelgen/gen-extmags; reads the gun shapes)" "gen" "tools/modelgen/gen-extmags.js"   # v0.700
            Node-Step "gen models: first-person arms (modelgen/gen-arms)" "gen" "tools/modelgen/gen-arms.js"
            Node-Step "gen models: target dummy (testmenu/gen-dummy)" "gen" "tools/testmenu/gen-dummy.js"
            Node-Step "gen models: gore chunks (gore/gen-chunks)" "gen" "tools/gore/gen-chunks.js"
        }
        if ($Textures) {
            # (palette tiles: above, before the models.) The rest reads the models' detail atlases (rust, camo), so it runs after them.
            Node-Step "gen textures: misc + icon (texgen-misc)" "gen" "tools/texgen-misc.js"
            Node-Step "gen textures: ammo tips, hulls, worn cases (texgen/ammo-types; reads texgen-misc output)" "gen" "tools/texgen/ammo-types.js"
            Node-Step "gen textures: v07 corroded ammo textures (texgen/gen-v07-bridge; reads texgen-misc and ammo-types output)" "gen" "tools/texgen/gen-v07-bridge.js"   # v07-bridge
            Node-Step "gen textures: kill marker (texgen/gen-killmarker)" "gen" "tools/texgen/gen-killmarker.js"
            Node-Step "gen textures: rust variants (texgen/rust)" "gen" "tools/texgen/rust.js"
            Node-Step "gen textures: camo finishes (texgen/camo)" "gen" "tools/texgen/camo.js"
            Node-Step "gen textures: meteoric iron look (texgen/meteoric)" "gen" "tools/texgen/meteoric.js"   # v053-meteoric: reads the detail atlases and the gun recipes
            Node-Step "gen textures: arms (texgen/arms)" "gen" "tools/texgen/arms.js"
            Node-Step "gen textures: muzzle flash (shapepreview/fxgen)" "gen" "tools/shapepreview/fxgen.js"
            Node-Step "gen textures: gore decal atlas (gore/gen-decals)" "gen" "tools/gore/gen-decals.js"
            Node-Step "gen textures: gore flecks (gore/gen-flecks)" "gen" "tools/gore/gen-flecks.js"
        }
        if ($Sounds) {
            Node-Step "gen sounds: gore sounds (gore/gen-sounds)" "gen" "tools/gore/gen-sounds.js"
            Node-Step "gen sounds: bullet crack, whiz, ricochet (ballistics/gen-sounds)" "gen" "tools/ballistics/gen-sounds.js"
            Node-Step "gen sounds: bayonet swish, stab, break (ballistics/gen-bayonet-sounds)" "gen" "tools/ballistics/gen-bayonet-sounds.js"   # v06-bayonet
            Node-Step "gen sounds: brass by surface, close impact snap (ballistics/gen-underfire-sounds)" "gen" "tools/ballistics/gen-underfire-sounds.js"   # v052-underfire
            Node-Step "gen sounds: bipod click-thunk (ballistics/gen-heavy-sounds)" "gen" "tools/ballistics/gen-heavy-sounds.js"   # v052-heavy
            $dl = $env:SOUNDDL
            if ($dl -and (Test-Path $dl)) {
                Node-Step "gen sounds: sourced recordings (soundsrc/process.js)" "gen" "tools/soundsrc/process.js" @("--docs")
                Add-Step "gen sounds: drop stale loudness originals (re-built masters)" "gen" { Remove-Item (Join-Path $script:tools "soundsrc\loudness-orig") -Recurse -Force -ErrorAction SilentlyContinue }
            } else {
                Add-Step "gen sounds: soundsrc/process.js SKIPPED (set SOUNDDL to the downloads, see tools/soundsrc/fetch.sh)" "gen" { Write-Host "  (downloads not available: keeping the shipped masters)" }
            }
            Node-Step "gen sounds: distant gunshots + ear ring (soundgen/gen-hearing)" "gen" "tools/soundgen/gen-hearing.js"   # v06-audio: before the loudness pass
            Node-Step "gen sounds: terrain echoes (soundgen/gen-world)" "gen" "tools/soundgen/gen-world.js"   # v052-world: before the loudness pass
            Node-Step "gen sounds: loudness pass (soundsrc/loudness --apply)" "gen" "tools/soundsrc/loudness.js" @("--apply")
        }
        # always: data generators, in dependency order
        Node-Step "gen: ConfigLib patch + feedback lang (datagen/gen-feedback)" "gen" "tools/datagen/gen-feedback.js"
        Node-Step "gen: gore targets (gore/gen-targets)" "gen" "tools/gore/gen-targets.js"
        Node-Step "gen: gore part maps (gore/gen-partmaps)" "gen" "tools/gore/gen-partmaps.js"
        # v06p-integration: the gun pack's view-model seed (sight, adsDist, poses) and action clips (parts, pivots, clips) write
        # config/viewmodel.json; derive-transforms reads guns.<id>.sight from it (ADS transforms), so they run before it. Before this
        # they were run by hand AFTER the release run and a sight change only reached the item transforms on the next run.
        Node-Step "gen: gun pack view-model seed (shapepreview/v06g-viewmodel-seed --write)" "gen" "tools/shapepreview/v06g-viewmodel-seed.js" @("--write")
        Node-Step "gen: gun pack action clips (shapepreview/v06g-mech-clips)" "gen" "tools/shapepreview/v06g-mech-clips.js"
        Node-Step "gen: third-person poses (tppose/gen-tppose --write)" "gen" "tools/tppose/gen-tppose.js" @("--write")
        Node-Step "gen: item transforms (shapepreview/derive-transforms --write)" "gen" "tools/shapepreview/derive-transforms.js" @("--write")
        Node-Step "gen: hand anchors (shapepreview/derive-anchors --write)" "gen" "tools/shapepreview/derive-anchors.js" @("--write")
        Node-Step "gen: ballistics loads.json (datagen/ballistics-data)" "gen" "tools/datagen/ballistics-data.js"
        Node-Step "gen: bayonet handbook page + lang (datagen/gen-v06-bayonet)" "gen" "tools/datagen/gen-v06-bayonet.js"   # v06-bayonet, before gen.js (it merges the lang file)
        Node-Step "gen: items/blocks/recipes/lang/guide + merge-transforms (datagen/gen)" "gen" "tools/datagen/gen.js"
        Node-Step "gen: rusted guns (datagen/gen-rusted)" "gen" "tools/datagen/gen-rusted.js"
        Node-Step "gen: v07 corroded rounds, pull-down recipes, handbook page 29 (datagen/gen-v07-bridge)" "gen" "tools/datagen/gen-v07-bridge.js"   # v07-bridge, after gen.js (reads ammo.json) and gen-rusted
        Node-Step "gen: finishes + gun rack (datagen/gen-showcase --merge-lang)" "gen" "tools/datagen/gen-showcase.js" @("--merge-lang")
        Node-Step "gen: hearing handbook page 26 (datagen/gen-v06-audio)" "gen" "tools/datagen/gen-v06-audio.js"   # v06-audio
        Node-Step "gen: v06 slings + holsters (datagen/gen-v06-holster --merge-lang)" "gen" "tools/datagen/gen-v06-holster.js" @("--merge-lang")   # v06-holster
        Node-Step "gen: Quivers and Sheaths soft-compat patch (datagen/gen-v052-compat)" "gen" "tools/datagen/gen-v052-compat.js"   # v052-compat, after gen.js (reads itemtypes/gun)
        Node-Step "gen: v06-tripod M192 tripod block, shapes, recipe, handbook 23 (datagen/gen-v06-tripod)" "gen" "tools/datagen/gen-v06-tripod.js"   # v06-tripod
        Node-Step "gen: v052-heavy machine gun page 30, lang keys (datagen/gen-v052-heavy)" "gen" "tools/datagen/gen-v052-heavy.js"   # v052-heavy
        Node-Step "gen: v053 Simple Ammo class rounds, recipes, traders, handbook page 33 (datagen/gen-simpleammo)" "gen" "tools/datagen/gen-simpleammo.js"   # v053-simpleammo, after gen.js, gen-v07-bridge and gen-v052-compat (reads ammo, casings, dies, traders)
        Node-Step "gen: guide + extraSections, second pass (datagen/gen-guide)" "gen" "tools/datagen/gen-guide.js"
        Node-Step "gen: v06 small wins: boss list + shots-to-kill page 27 (datagen/gen-v06-smallwins)" "gen" "tools/datagen/gen-v06-smallwins.js"   # v06-smallwins
        Node-Step "gen: v06 feedback handbook page (datagen/gen-v06-feedback)" "gen" "tools/datagen/gen-v06-feedback.js"   # v06-feedback
        Node-Step "gen: v0.6 gun pack hunting guide, handbook page 21 (datagen/gen-v06g-guide)" "gen" "tools/datagen/gen-v06g-guide.js"   # v06g-gunpack
        Node-Step "gen: lang merge (datagen/merge-lang)" "gen" "tools/datagen/merge-lang.js"
    }
}

# ------------------------------------------------------------------ validators
Node-Step "validate: JSON (merge/validate-json)" "validate" "tools/merge/validate-json.js"
Node-Step "validate: references + z-fight (merge/validate-refs)" "validate" "tools/merge/validate-refs.js"
Node-Step "validate: posed first-person arms z-fight, every gun (shapepreview/arms-zfight)" "validate" "tools/shapepreview/arms-zfight.js"   # v060-handflicker
Node-Step "validate: completeness (merge/validate-completeness)" "validate" "tools/merge/validate-completeness.js"
if (Test-Path (Join-Path $root "tools/lang/lang-coverage.js")) { Node-Step "validate: translations (lang/lang-coverage)" "validate" "tools/lang/lang-coverage.js" }
if (Test-Path (Join-Path $root "tools/lang/check-guide-links.js")) { Node-Step "validate: handbook links (lang/check-guide-links)" "validate" "tools/lang/check-guide-links.js" }
Node-Step "validate: ballistics solver vs published data (datagen/test-ballistics)" "validate" "tools/datagen/test-ballistics.js"
Node-Step "validate: sound loudness ladder (soundsrc/loudness --check)" "validate" "tools/soundsrc/loudness.js" @("--check")

# ------------------------------------------------------------------ tests, build, boot
if (-not $SkipTests) {
    Add-Step "tests: dotnet test tests/ModernArsenal.Tests" "test" {
        & $script:dotnet test (Join-Path $script:root "tests\ModernArsenal.Tests") --nologo -v minimal -p:VintageStoryPath=$script:VintageStoryPath
    }
}
Add-Step "build: Release build + zip (build.ps1)" "build" {
    $a = @{ VintageStoryPath = $script:VintageStoryPath }
    if ($script:Install) { $a.Install = $true }
    & (Join-Path $script:root "build.ps1") @a
    if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) { throw "build.ps1 exit $LASTEXITCODE" }
    $global:LASTEXITCODE = 0
}
if (-not $SkipBoot) {
    Add-Step "boot: headless server boot test (merge/boot-test, fails on errors>0)" "boot" {
        $a = @{ FailOnError = $true; Game = $script:VintageStoryPath }
        if ($script:ExtraMods.Count) { $a.ExtraMods = $script:ExtraMods }
        & (Join-Path $script:tools "merge\boot-test.ps1") @a
    }
}
Add-Step "package: zip path, size and changelog excerpt" "package" {
    $modinfo = Get-Content (Join-Path $script:root "ModernArsenal\modinfo.json") -Raw | ConvertFrom-Json
    $zip = Join-Path $script:root "dist\$($modinfo.modid)_$($modinfo.version).zip"
    if (-not (Test-Path $zip)) { throw "zip not found: $zip" }
    $f = Get-Item $zip
    Write-Host ("  zip: {0}  ({1:N0} KB, version {2})" -f $f.FullName, ($f.Length / 1KB), $modinfo.version)
    $cl = Join-Path $script:root "CHANGELOG.md"
    if (Test-Path $cl) {
        $lines = Get-Content $cl
        $start = ($lines | Select-String -Pattern '^## ' | Select-Object -First 1).LineNumber
        if ($start) {
            $end = ($lines | Select-String -Pattern '^## ' | Select-Object -Skip 1 -First 1).LineNumber
            if (-not $end) { $end = $lines.Count + 1 }
            Write-Host "  --- CHANGELOG excerpt ---"
            $lines[($start - 1)..([math]::Min($end - 2, $start + 28))] | ForEach-Object { Write-Host "  $_" }
        }
    }
}

# ------------------------------------------------------------------ run
$mode = if ($DryRun) { "DRY RUN" } elseif ($Check) { "CHECK (read-only)" } else { "FULL" }
Write-Host "Modern Arsenal release pipeline [$mode] - $($steps.Count) steps"
if ($DryRun) {
    $i = 0; foreach ($s in $steps) { $i++; Write-Host ("  {0,2}. [{1,-8}] {2}" -f $i, $s.Kind, $s.Name) }
    Write-Host "Dry run only: nothing was executed."
    exit 0
}

Push-Location $root
$failed = $null; $i = 0; $t0 = Get-Date
try {
    foreach ($s in $steps) {
        $i++
        Write-Host ""
        Write-Host ("==== [{0}/{1}] {2}" -f $i, $steps.Count, $s.Name) -ForegroundColor Cyan
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $global:LASTEXITCODE = 0
        try {
            & $s.Run
            $code = $global:LASTEXITCODE
            if ($null -ne $code -and $code -ne 0) { throw "exit code $code" }
            $s.Result = "PASS"
        } catch {
            $s.Result = "FAIL"
            Write-Host "  -> $($_.Exception.Message)" -ForegroundColor Red
        }
        $s.Secs = [math]::Round($sw.Elapsed.TotalSeconds, 1)
        if ($s.Result -eq "FAIL") { $failed = $s; break }
    }
} finally { Pop-Location }

Write-Host ""
Write-Host "================ summary ($mode) ================"
foreach ($s in $steps) {
    $color = switch ($s.Result) { "PASS" { "Green" } "FAIL" { "Red" } default { "DarkGray" } }
    $res = if ($s.Result -eq "-") { "skip" } else { $s.Result }
    Write-Host ("  {0,-5} {1,6}s  {2}" -f $res, $s.Secs, $s.Name) -ForegroundColor $color
}
$total = [math]::Round(((Get-Date) - $t0).TotalSeconds)
if ($failed) {
    Write-Host ""
    Write-Host "RELEASE PIPELINE FAILED at step: $($failed.Name)  (${total}s)" -ForegroundColor Red
    exit 1
}
Write-Host ""
Write-Host "RELEASE PIPELINE PASSED (${total}s)" -ForegroundColor Green
exit 0

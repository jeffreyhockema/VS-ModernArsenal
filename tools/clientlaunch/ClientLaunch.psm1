<#
Shared launcher helper for every script that starts a Vintage Story client (AutoShot, the multiplayer test, the sweeps, the ModDB shots).
It mirrors the Real World client rig (VS Real World/tools/clientrig/rig.py, docs/VEGETATION.md "Building and testing"), so a test run never
takes the screen, the keyboard or the mouse from the user:

  * Enter-ClientLocks / Exit-ClientLocks: three mkdir locks, each with an `owner` file "<windows pid> <token>" (rig-locked.sh format):
      %LOCALAPPDATA%\realworld-rig-lane1.lock  (Real World's lane 1: MA and Real World runs never overlap on screen)
      %LOCALAPPDATA%\vs-client.lock            (shared with Backrooms and other projects)
      %TEMP%\ma-autoshot.lock                  (MA's own)
    A held lock is waited for. A lock is cleared only when its owner pid is dead (taken by rename, so of several waiters one wins), never
    otherwise: a lock with an owner in another format (or a live pid) is left alone. Re-entrant through $env:MA_CLIENTLOCK_OWNER, so a
    wrapper script that holds the locks over a server + client run can call run.ps1, which then does not take them again.
  * Wait-NoForeignClient: waits while a Vintagestory.exe that this run did not start (the user's own game, say) is running.
  * Invoke-ClientRun: remembers the foreground window, starts the client, waits for "in world" in the AutoShot log, then moves the window
    off-screen with SWP_NOSIZE|SWP_NOZORDER|SWP_NOACTIVATE and hands focus back to the remembered window (or the shell). Never minimizes,
    never restores a minimized window, and only ever stops the process it started (by pid), on timeout.
#>
Set-StrictMode -Version 2.0

if (-not ('MaWin' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MaWin {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    public static uint ThreadOf(IntPtr h) { uint p; return GetWindowThreadProcessId(h, out p); }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    // the visible top-level window of a process with the longest title (the game window), or zero
    public static IntPtr MainWindow(uint pid) {
        IntPtr best = IntPtr.Zero; int bestLen = -1;
        EnumWindows(delegate (IntPtr h, IntPtr l) {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) { int n = GetWindowTextLength(h); if (n > bestLen) { bestLen = n; best = h; } }
            return true;
        }, IntPtr.Zero);
        return best;
    }
}
'@
}

$script:LockSpecs = @(
    @{ Name = 'realworld-rig-lane1'; Path = (Join-Path $env:LOCALAPPDATA 'realworld-rig-lane1.lock') },
    @{ Name = 'vs-client';           Path = (Join-Path $env:LOCALAPPDATA 'vs-client.lock') },
    @{ Name = 'ma-autoshot';         Path = (Join-Path $env:TEMP 'ma-autoshot.lock') }
)
$script:Taken = @()      # lock paths this process took (and releases)
$script:MyOwner = $null

function Write-CL([string]$msg) { Write-Host ((Get-Date -Format 'HH:mm:ss') + ' [clientlaunch] ' + $msg) }

function Read-Owner([string]$lock) {
    try { return ([IO.File]::ReadAllText((Join-Path $lock 'owner'))).Trim() } catch { return $null }
}

function Test-PidAlive([int]$p) { return [bool](Get-Process -Id $p -ErrorAction SilentlyContinue) }

# One lock: wait for it, clear it only when its owner pid is dead.
function Enter-OneLock([string]$path, [string]$name, [string]$owner, [int]$MaxWaitMinutes) {
    $end = (Get-Date).AddMinutes($MaxWaitMinutes); $announced = $false
    while ($true) {
        try {
            New-Item -ItemType Directory $path -ErrorAction Stop | Out-Null
            [IO.File]::WriteAllText((Join-Path $path 'owner'), $owner + "`n", (New-Object Text.UTF8Encoding($false)))
            return
        } catch {
            if (-not (Test-Path $path)) { Start-Sleep -Milliseconds 200; continue }   # (a race with a release: try again)
        }
        $held = Read-Owner $path
        $stale = $false
        if ($held -and $held -match '^(\d+)(\s|$)') { $stale = -not (Test-PidAlive ([int]$Matches[1])) }
        elseif (-not $held) {
            # no owner file: a lock being made (mkdir done, owner not yet written) or a leftover; only a leftover older than 2 minutes is stale
            try { $stale = ((Get-Date) - (Get-Item $path).CreationTime).TotalMinutes -gt 2 } catch { $stale = $false }
        }
        if ($stale) {
            # take it by renaming it (of several waiters only one rename succeeds), then check that what was renamed is the lock judged stale
            $tomb = "$path.stale.$PID"
            try { Move-Item $path $tomb -ErrorAction Stop } catch { continue }
            $now = Read-Owner $tomb
            if ($now -eq $held) { Remove-Item $tomb -Recurse -Force -ErrorAction SilentlyContinue; Write-CL "cleared a stale $name lock (owner '$held' is gone)" }
            else { try { Move-Item $tomb $path -ErrorAction Stop } catch { Remove-Item $tomb -Recurse -Force -ErrorAction SilentlyContinue } }
            continue
        }
        if (-not $announced) { Write-CL ("waiting for the $name lock ($path), held by '" + $held + "'"); $announced = $true }
        if ((Get-Date) -gt $end) { throw "the $name lock ($path) is still held by '$held' after $MaxWaitMinutes minutes; not breaking it" }
        Start-Sleep -Seconds 5
    }
}

function Enter-ClientLocks {
    <# Takes all three locks (in a fixed order, the Real World rig's: lane, then vs-client, then ours). Returns $true when this call took
       them (and Exit-ClientLocks must release them), $false when an enclosing script already holds them. #>
    param([string]$Label = 'Modern Arsenal', [int]$MaxWaitMinutes = 180)
    $inherited = $env:MA_CLIENTLOCK_OWNER
    if ($inherited) {
        $all = $true
        foreach ($s in $script:LockSpecs) { if ((Read-Owner $s.Path) -ne $inherited) { $all = $false } }
        if ($all) { return $false }
    }
    $script:MyOwner = "$PID " + [guid]::NewGuid().ToString('N')
    $script:Taken = @()
    try {
        foreach ($s in $script:LockSpecs) {
            Enter-OneLock $s.Path $s.Name $script:MyOwner $MaxWaitMinutes
            $script:Taken += $s.Path
        }
    } catch { Exit-ClientLocks; throw }
    $env:MA_CLIENTLOCK_OWNER = $script:MyOwner
    Write-CL "client locks taken ($Label): $($script:MyOwner)"
    return $true
}

function Exit-ClientLocks {
    # releases only locks that are still this run's (the owner file says so)
    foreach ($p in @($script:Taken)) {
        if ($script:MyOwner -and (Read-Owner $p) -eq $script:MyOwner) { Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($script:Taken.Count -gt 0) {
        Write-CL 'client locks released'
        if ($env:MA_CLIENTLOCK_OWNER -eq $script:MyOwner) { Remove-Item Env:\MA_CLIENTLOCK_OWNER -ErrorAction SilentlyContinue }
        Remove-Item (Get-OwnRegistry) -Force -ErrorAction SilentlyContinue
    }
    $script:Taken = @()
}

# ---- the clients this run started (several may run in one locked session: the multiplayer test starts two)
function Get-OwnRegistry {
    $tok = if ($env:MA_CLIENTLOCK_OWNER) { $env:MA_CLIENTLOCK_OWNER } elseif ($script:MyOwner) { $script:MyOwner } else { 'none' }
    $h = [BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($tok))).Replace('-', '').Substring(0, 12)
    return (Join-Path $env:TEMP "ma-own-clients-$h.txt")
}
function Get-OwnClientPids { $f = Get-OwnRegistry; if (Test-Path $f) { return @(Get-Content $f | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ }) } return @() }

function Wait-NoForeignClient {
    <# Waits while a Vintagestory.exe that this run did not start is up (the user's own game, or anything else): the client is
       single-instance by default and a game of the user's must never be disturbed. #>
    param([int]$MaxWaitMinutes = 30)
    $end = (Get-Date).AddMinutes($MaxWaitMinutes); $said = $false
    while ($true) {
        $own = Get-OwnClientPids
        $foreign = @(Get-Process -Name 'Vintagestory' -ErrorAction SilentlyContinue | Where-Object { $own -notcontains $_.Id })
        if ($foreign.Count -eq 0) { return }
        if (-not $said) { Write-CL ('waiting for another Vintage Story client to close (left alone): pid ' + (($foreign | ForEach-Object { $_.Id }) -join ', ')); $said = $true }
        if ((Get-Date) -gt $end) { throw "another Vintage Story client kept running for $MaxWaitMinutes minutes (left alone); not starting" }
        Start-Sleep -Seconds 5
    }
}

# ---- settings
function Initialize-ClientSettings {
    <# Merges the test settings into a SCRATCH copy of clientsettings.json (prep-settings.js: plain window gameWindowMode 0, 1920x1080,
       multipleInstances, every sound level 0, pauseGameOnLostFocus false; unrelated keys stay). Refuses the user's own data folder. #>
    param([Parameter(Mandatory)][string]$Settings, [Parameter(Mandatory)][string]$ModsDir)
    $real = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'VintagestoryData')).TrimEnd('\').ToLower()
    $dir = [IO.Path]::GetFullPath((Split-Path $Settings -Parent)).TrimEnd('\').ToLower()
    if ($dir -eq $real) { throw 'refusing to touch the real VintagestoryData folder' }
    node (Join-Path $PSScriptRoot '..\shapepreview\autoshot\prep-settings.js') $Settings $ModsDir
    if ($LASTEXITCODE -ne 0) { throw 'prep-settings failed' }
}

# ---- windows
function Get-ForegroundInfo { $h = [MaWin]::GetForegroundWindow(); return $h }

function Restore-UserForeground {
    <# Hands the focus from the client window back to $RestoreTo (or the shell window), only while the client is the foreground window (a
       window the user has since activated is never touched). SetForegroundWindow from a background process is often refused (the
       foreground lock), so the second try attaches this thread's input to the client's thread for the call, which Windows allows; no
       input is sent and nothing is moved. True when the client no longer has the focus. #>
    param([IntPtr]$Hwnd, [IntPtr]$RestoreTo = [IntPtr]::Zero)
    if ($Hwnd -eq [IntPtr]::Zero -or [MaWin]::GetForegroundWindow() -ne $Hwnd) { return $true }
    $targets = @(); if ($RestoreTo -ne [IntPtr]::Zero) { $targets += $RestoreTo }; $targets += [MaWin]::GetShellWindow()
    foreach ($t in $targets) {
        [void][MaWin]::SetForegroundWindow($t)
        if ([MaWin]::GetForegroundWindow() -ne $Hwnd) { return $true }
        $me = [MaWin]::GetCurrentThreadId(); $them = [MaWin]::ThreadOf($Hwnd)
        if ($them -ne 0 -and [MaWin]::AttachThreadInput($me, $them, $true)) {
            try { [void][MaWin]::SetForegroundWindow($t) } finally { [void][MaWin]::AttachThreadInput($me, $them, $false) }
        }
        if ([MaWin]::GetForegroundWindow() -ne $Hwnd) { return $true }
    }
    return $false
}

function Move-ClientOffscreen {
    <# Only after the world is in (a move during the loading screen crashed a client). SWP_NOACTIVATE, then the focus goes back to $RestoreTo
       (or the shell window). A minimized window is left alone (never restored: it would pop up). True when it is off-screen, not
       minimized and without focus. #>
    param([int]$ProcessId, [IntPtr]$RestoreTo = [IntPtr]::Zero, [int]$TimeoutSeconds = 20)
    $SWP = 0x1 -bor 0x4 -bor 0x10   # NOSIZE | NOZORDER | NOACTIVATE
    $end = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $end) {
        $hwnd = [MaWin]::MainWindow([uint32]$ProcessId)
        if ($hwnd -ne [IntPtr]::Zero) {
            if ([MaWin]::IsIconic($hwnd)) { Write-CL 'the client window is minimized: not restoring it (it would pop up on screen)'; return $false }
            $vx = [MaWin]::GetSystemMetrics(76)   # SM_XVIRTUALSCREEN
            $x = [Math]::Min(-4000, $vx - 2000)
            [void][MaWin]::SetWindowPos($hwnd, [IntPtr]::Zero, $x, 200, 0, 0, [uint32]$SWP)
            [void](Restore-UserForeground -Hwnd $hwnd -RestoreTo $RestoreTo)
            Start-Sleep -Milliseconds 500
            $r = New-Object MaWin+RECT; [void][MaWin]::GetWindowRect($hwnd, [ref]$r)
            $fg = [MaWin]::GetForegroundWindow()
            Write-CL ("window moved off-screen: hwnd $hwnd rect L$($r.Left) T$($r.Top) R$($r.Right) B$($r.Bottom); foreground now $fg (client has focus: $($fg -eq $hwnd))")
            return (($r.Right -lt $vx) -and -not [MaWin]::IsIconic($hwnd) -and ($fg -ne $hwnd))
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Save-ClientWindowImage {
    <# PrintWindow capture of a client window, also off-screen (PW_RENDERFULLCONTENT = 2: the DWM copy of the window, OpenGL content
       included). Never activates, moves or restores the window. Saves the client area as PNG; returns $true when the image is not all
       black (an all-black grab means the driver gave DWM no copy). #>
    param([Parameter(Mandatory)][IntPtr]$Hwnd, [Parameter(Mandatory)][string]$Path)
    Add-Type -AssemblyName System.Drawing
    [void][MaWin]::SetProcessDPIAware()   # physical pixels (a scaled desktop otherwise gives a shrunken, misaligned grab)
    $r = New-Object MaWin+RECT
    if (-not [MaWin]::GetWindowRect($Hwnd, [ref]$r)) { return $false }
    $c = New-Object MaWin+RECT; [void][MaWin]::GetClientRect($Hwnd, [ref]$c)
    $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
    if ($w -le 0 -or $h -le 0) { return $false }
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $hdc = $g.GetHdc()
        try { $ok = [MaWin]::PrintWindow($Hwnd, $hdc, 2) } finally { $g.ReleaseHdc($hdc) }
        if (-not $ok) { return $false }
        # the client area inside the window rectangle (title bar and borders around it)
        $pt = New-Object MaWin+POINT; [void][MaWin]::ClientToScreen($Hwnd, [ref]$pt)
        $bx = [Math]::Max(0, $pt.X - $r.Left); $by = [Math]::Max(0, $pt.Y - $r.Top)
        $cw = [Math]::Min($c.Right, $w - $bx); $ch = [Math]::Min($c.Bottom, $h - $by)
        $crop = $bmp.Clone((New-Object System.Drawing.Rectangle $bx, $by, $cw, $ch), $bmp.PixelFormat)
        try {
            New-Item -ItemType Directory -Force (Split-Path $Path -Parent) | Out-Null
            $crop.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
            $lit = $false
            for ($i = 1; $i -lt 16 -and -not $lit; $i++) { $px = $crop.GetPixel([int]($cw * $i / 16), [int]($ch * (($i * 7) % 16) / 16)); if (($px.R + $px.G + $px.B) -gt 30) { $lit = $true } }
            return $lit
        } finally { $crop.Dispose() }
    } finally { $g.Dispose(); $bmp.Dispose() }
}

function Test-LogHas([string]$file, [string]$pattern) {
    if (-not $file -or -not (Test-Path $file)) { return $false }
    try {
        $fs = [IO.File]::Open($file, 'Open', 'Read', 'ReadWrite'); $sr = New-Object IO.StreamReader($fs)
        try { return ($sr.ReadToEnd() -match $pattern) } finally { $sr.Dispose(); $fs.Dispose() }
    } catch { return $false }
}

function Invoke-ClientRun {
    <# Starts the client and waits for it to quit. WorldInLog = the AutoShot log (a stale one is deleted first); "in world" in it is the signal
       that the level has loaded. Returns the process (exited, or stopped on timeout). #>
    param(
        [Parameter(Mandatory)][string]$Exe,
        [Parameter(Mandatory)][string[]]$ArgumentList,
        [Parameter(Mandatory)][string]$WorkingDirectory,
        [string]$WorldInLog,
        [string]$WorldInPattern = 'in world;',
        [int]$TimeoutMinutes = 60,
        [int]$SettleSeconds = 6,
        [scriptblock]$OnPoll   # called after the off-screen move on every poll (every 2 s) with the process and its window: e.g. PrintWindow captures
    )
    $fore = [MaWin]::GetForegroundWindow()
    Write-CL "foreground window before launch: $fore"
    Wait-NoForeignClient
    if ($WorldInLog) { Remove-Item $WorldInLog -Force -ErrorAction SilentlyContinue }   # a previous run's log must never pass for this run's world-in
    $p = Start-Process -FilePath $Exe -ArgumentList $ArgumentList -PassThru -WorkingDirectory $WorkingDirectory
    Add-Content -Path (Get-OwnRegistry) -Value $p.Id
    Write-Host ("Started Vintage Story pid " + $p.Id)
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    $moved = $false; $early = $false; $winSeen = $null; $activations = 0; $lastRect = $null; $hwnd = [IntPtr]::Zero
    try {
        while (-not $p.HasExited -and (Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            if ($p.HasExited) { break }
            if (-not $moved) {
                # v0.600 fix2: hand the focus back as soon as the window exists (the launch activates it), not only after the world is in:
                # a client that has the focus when the world loads grabs the mouse (the user's cursor is captured by the off-screen game),
                # and when it loses the focus later the game frees it by warping the real cursor to the window centre, off-screen.
                # Only the focus changes here; the window is moved after world-in as before.
                if (-not $early) {
                    # once, when the client takes the focus (within 20 s of its window appearing)
                    $h0 = [MaWin]::MainWindow([uint32]$p.Id)
                    if ($h0 -ne [IntPtr]::Zero) {
                        if (-not $winSeen) { $winSeen = Get-Date }
                        if ([MaWin]::GetForegroundWindow() -eq $h0) { $back = Restore-UserForeground -Hwnd $h0 -RestoreTo $fore; Write-CL ("focus handed back during loading: " + $back); $early = $true }
                        elseif (((Get-Date) - $winSeen).TotalSeconds -gt 20) { $early = $true }
                    }
                }
                if ($WorldInLog -and (Test-LogHas $WorldInLog $WorldInPattern)) {
                    Write-CL 'the client is in the world'
                    Start-Sleep -Seconds $SettleSeconds
                    $ok = Move-ClientOffscreen -ProcessId $p.Id -RestoreTo $fore
                    if (-not $ok) { Write-CL 'WARNING: the window could not be confirmed off-screen, not minimized and without focus' }
                    $moved = $true; $hwnd = [MaWin]::MainWindow([uint32]$p.Id)
                }
            } elseif ($hwnd -ne [IntPtr]::Zero) {
                # after the move: watch that the client is never activated, and keep the last window rectangle for the record
                if ([MaWin]::GetForegroundWindow() -eq $hwnd) { $activations++ }
                $r = New-Object MaWin+RECT
                if ([MaWin]::GetWindowRect($hwnd, [ref]$r)) { $lastRect = "L$($r.Left) T$($r.Top) R$($r.Right) B$($r.Bottom)" }
                if ($OnPoll) { try { & $OnPoll $p $hwnd } catch { Write-CL ("OnPoll failed: " + $_) } }
            }
        }
        if (-not $p.HasExited) {
            Write-Host "Timeout: stopping our own instance (pid $($p.Id))."
            Stop-Process -Id $p.Id -Force
        }
        if ($moved) { Write-CL "after the move: client in the foreground at $activations of the polls; last window rect $lastRect; foreground now $([MaWin]::GetForegroundWindow()) (before launch: $fore)" }
        else { Write-CL 'the client quit (or timed out) before "in world" was seen: the window was never moved' }
    } finally {
        if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }   # Ctrl-C / error: only the client this run started
    }
    return $p
}

Export-ModuleMember -Function Enter-ClientLocks, Exit-ClientLocks, Wait-NoForeignClient, Initialize-ClientSettings, Move-ClientOffscreen, Invoke-ClientRun, Save-ClientWindowImage

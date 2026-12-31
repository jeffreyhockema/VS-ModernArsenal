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
    From the launch until the client exits a focus guard looks every 250 ms and, whenever a client window is in front, hands the focus
    straight back to the user's window (Restore-UserForeground; when this launcher is refused, a freshly started helper process does it,
    see FocusHelperSource). It never activates the client and sends no input.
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
# v0.600 focusfix: the focus hand-back's own calls, with the Win32 error of each step for the log (a separate type: a session that loaded
# an older MaWin keeps working)
if (-not ('MaFocus' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MaFocus {
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    public static uint ProcessOf(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
    public static uint ThreadOf(IntPtr h) { uint p; return GetWindowThreadProcessId(h, out p); }
    public static int LastError() { return Marshal.GetLastWin32Error(); }
    [StructLayout(LayoutKind.Sequential)] struct LII { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LII p);
    // milliseconds since the user's last keyboard or mouse input (for the log: user input revokes a process's right to set the foreground)
    public static long IdleMs() { var l = new LII(); l.cbSize = 8; if (!GetLastInputInfo(ref l)) return -1; return (long)(uint)((uint)Environment.TickCount - l.dwTime); }
}
'@
}

# The focus hand-back helper: a tiny windowless program, started fresh for a hand-back that this (older) launcher process was refused.
# Windows lets a process set the foreground window only in its first ~30 s (measured here: LockSetForegroundWindow, which takes the same
# right, succeeds up to 30 s after the process starts and fails from 35 s on, the user idle all the while; this machine's
# ForegroundLockTimeout is "never", so nothing else grants it). So the client, just started, can take the focus when its window shows,
# while a launcher that started earlier (the build runs in it, ~40 s) may not hand it back, not even with its input attached to the
# client's thread. A process started at that moment may. Arguments: <client pid> <user window>; it acts only while a window of the
# client pid is in front. Exit code: 0/1/2 = handed to the user's window by set/attach/switch, 10/11/12 = to the shell window,
# 3 = the client was not in front, 9 = refused.
$script:FocusHelperSource = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
static class MaFocusHelper {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool altTab);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
    static bool Away(uint client, int ms) {
        for (int i = 0; i * 20 < ms; i++) { if (Pid(GetForegroundWindow()) != client) return true; Thread.Sleep(20); }
        return Pid(GetForegroundWindow()) != client;
    }
    static int Main(string[] a) {
        uint client = uint.Parse(a[0]); IntPtr user = new IntPtr(long.Parse(a[1]));
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || Pid(fg) != client) return 3;
        List<IntPtr> targets = new List<IntPtr>();
        if (user != IntPtr.Zero && IsWindow(user) && IsWindowVisible(user) && !IsIconic(user) && Pid(user) != client) targets.Add(user);
        IntPtr shell = GetShellWindow(); if (shell != IntPtr.Zero) targets.Add(shell);
        foreach (IntPtr t in targets) {
            int k = t == shell ? 10 : 0;
            SetForegroundWindow(t);
            if (Away(client, 150)) return k;
            uint dummy; uint me = GetCurrentThreadId(), them = GetWindowThreadProcessId(fg, out dummy);
            if (them != 0 && AttachThreadInput(me, them, true)) { try { SetForegroundWindow(t); } finally { AttachThreadInput(me, them, false); } }
            if (Away(client, 150)) return k + 1;
            SwitchToThisWindow(t, true);
            if (Away(client, 300)) return k + 2;
        }
        return 9;
    }
}
'@
$script:FocusHelperExe = $null

function Get-FocusHelper {
    # compiled once into %TEMP% (keyed by the source's hash); $null when it cannot be built
    if ($script:FocusHelperExe -and (Test-Path $script:FocusHelperExe)) { return $script:FocusHelperExe }
    $h = [BitConverter]::ToString([Security.Cryptography.SHA1]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($script:FocusHelperSource))).Replace('-', '').Substring(0, 10)
    $exe = Join-Path $env:TEMP "ma-focushelper-$h.exe"
    if (-not (Test-Path $exe)) {
        $tmp = Join-Path $env:TEMP ("ma-focushelper-$h." + $PID + ".exe")
        try {
            Add-Type -TypeDefinition $script:FocusHelperSource -OutputAssembly $tmp -OutputType WindowsApplication -ErrorAction Stop
            Move-Item $tmp $exe -Force -ErrorAction Stop
        } catch {
            Remove-Item $tmp -Force -ErrorAction SilentlyContinue
            if (-not (Test-Path $exe)) { Write-CL ("WARNING: the focus helper could not be built: " + $_); return $null }
        }
    }
    $script:FocusHelperExe = $exe
    return $exe
}

function Invoke-FocusHelper {
    # starts the helper (no window) and returns @{ Ok; How } from its exit code
    param([uint32]$ClientPid, [IntPtr]$UserWindow)
    $exe = Get-FocusHelper
    if (-not $exe) { return @{ Ok = $false; How = 'helper unavailable' } }
    $psi = New-Object Diagnostics.ProcessStartInfo $exe, ("$ClientPid " + $UserWindow.ToInt64())
    $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    try {
        $hp = [Diagnostics.Process]::Start($psi)
        if (-not $hp.WaitForExit(3000)) { try { $hp.Kill() } catch {}; return @{ Ok = $false; How = 'helper timed out' } }
        $c = $hp.ExitCode
    } catch { return @{ Ok = $false; How = ('helper failed to start: ' + $_.Exception.Message) } }
    switch ($c) {
        0 { return @{ Ok = $true; How = 'helper set->user' } }
        1 { return @{ Ok = $true; How = 'helper attach->user' } }
        2 { return @{ Ok = $true; How = 'helper switch->user' } }
        10 { return @{ Ok = $true; How = 'helper set->shell' } }
        11 { return @{ Ok = $true; How = 'helper attach->shell' } }
        12 { return @{ Ok = $true; How = 'helper switch->shell' } }
        3 { return @{ Ok = $true; How = 'helper: the client was no longer in front' } }
        default { return @{ Ok = $false; How = "helper refused (exit $c)" } }
    }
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
    $end = (Get-Date).AddMinutes($MaxWaitMinutes); $announced = $false; $mine = "$path.new.$PID"
    while ($true) {
        try {
            # v0.700: made complete beside the lock and moved into place: the move fails when the lock exists. New-Item only checks first, so two
            # waiters that polled at the same moment could both "make" the lock (2026-12-25: two runs held half of the locks each).
            New-Item -ItemType Directory -Force $mine -ErrorAction Stop | Out-Null
            [IO.File]::WriteAllText((Join-Path $mine 'owner'), $owner + "`n", (New-Object Text.UTF8Encoding($false)))
            [IO.Directory]::Move($mine, $path)
            return
        } catch {
            Remove-Item $mine -Recurse -Force -ErrorAction SilentlyContinue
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
            else { try { [IO.Directory]::Move($tomb, $path) } catch { Remove-Item $tomb -Recurse -Force -ErrorAction SilentlyContinue } }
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

function Wait-ForegroundNot([IntPtr]$Hwnd, [int]$Ms) {
    # the switch is asynchronous when the new foreground window belongs to another thread: look for up to $Ms
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { if ([MaFocus]::GetForegroundWindow() -ne $Hwnd) { return $true }; Start-Sleep -Milliseconds 20 } while ($sw.ElapsedMilliseconds -lt $Ms)
    return ([MaFocus]::GetForegroundWindow() -ne $Hwnd)
}

function Restore-UserForeground {
    <# Hands the focus from the client window $Hwnd back to $RestoreTo (or the shell window), only while the client is the foreground window
       (a window the user has since activated is never touched). Never activates the client and sends no input. Three ways, in order:
         set     SetForegroundWindow(target). Refused once this process is older than ~30 s (see FocusHelperSource), as is
                 every other way below; Invoke-FocusGuard then uses the helper.
         attach  this thread's input attached to the client's thread for the call (the canonical way to act as the foreground queue).
         switch  SwitchToThisWindow(target, altTab) (the Alt+Tab path). Never on a minimized
                 target: it would restore it.
       Returns @{ Ok; How; Detail } (Detail: each failed step with its Win32 error). #>
    param([IntPtr]$Hwnd, [IntPtr]$RestoreTo = [IntPtr]::Zero)
    if ($Hwnd -eq [IntPtr]::Zero -or [MaFocus]::GetForegroundWindow() -ne $Hwnd) { return @{ Ok = $true; How = 'none needed'; Detail = '' } }
    $targets = @()
    if ($RestoreTo -ne [IntPtr]::Zero -and $RestoreTo -ne $Hwnd -and [MaFocus]::IsWindow($RestoreTo) -and [MaFocus]::IsWindowVisible($RestoreTo) -and -not [MaWin]::IsIconic($RestoreTo)) { $targets += $RestoreTo }
    $shell = [MaWin]::GetShellWindow(); if ($shell -ne [IntPtr]::Zero) { $targets += $shell }
    $notes = @()
    foreach ($t in $targets) {
        $tn = if ($t -eq $shell) { 'shell' } else { 'user' }
        $r = [MaFocus]::SetForegroundWindow($t); $e = [MaFocus]::LastError()
        if (Wait-ForegroundNot $Hwnd 150) { return @{ Ok = $true; How = "set->$tn"; Detail = ($notes -join ' ') } }
        $notes += "set->${tn}:$r/$e"
        $me = [MaWin]::GetCurrentThreadId(); $them = [MaFocus]::ThreadOf($Hwnd)
        $a = $false; $ae = 0; $r2 = $false; $e2 = 0
        if ($them -ne 0 -and $them -ne $me) {
            $a = [MaFocus]::AttachThreadInput($me, $them, $true); $ae = [MaFocus]::LastError()
            if ($a) { try { $r2 = [MaFocus]::SetForegroundWindow($t); $e2 = [MaFocus]::LastError() } finally { [void][MaFocus]::AttachThreadInput($me, $them, $false) } }
        }
        if (Wait-ForegroundNot $Hwnd 150) { return @{ Ok = $true; How = "attach->$tn"; Detail = ($notes -join ' ') } }
        $notes += "attach->${tn}:$a/$ae,set $r2/$e2"
        [MaFocus]::SwitchToThisWindow($t, $true)
        if (Wait-ForegroundNot $Hwnd 300) { return @{ Ok = $true; How = "switch->$tn"; Detail = ($notes -join ' ') } }
        $notes += "switch->${tn}"
    }
    return @{ Ok = $false; How = 'failed'; Detail = ($notes -join ' ') }
}

function New-FocusGuard {
    <# State for Invoke-FocusGuard: the client's pid and the user's window to hand the focus back to (kept current: whatever non-client
       window is in front at a poll becomes the target, so a window the user switched to meanwhile is the one that gets it back). #>
    param([int]$ProcessId, [IntPtr]$UserWindow = [IntPtr]::Zero)
    return @{ Pid = [uint32]$ProcessId; User = $UserWindow; Steals = 0; Back = 0; Fails = 0; InFront = $false; Since = $null; LongestMs = 0
              Hows = @{}; LastWarn = [datetime]::MinValue; FrontPolls = 0; LastHelper = [datetime]::MinValue; Helpers = 0; InProcRefused = $false
              LauncherStart = (Get-Process -Id $PID).StartTime }
}

function Invoke-FocusGuard {
    <# One poll: if any window of the client process is the foreground window, hand the focus straight back (Restore-UserForeground). Runs
       from the launch until the client exits (every 100 ms in the client's first 40 s, then 250 ms): the client takes the focus when its
       window first shows, if it still may; later only the system can give it the focus (when the window in front closes, say). Logs each hand-back with how it worked and how long the client had the focus. #>
    param([hashtable]$G)
    $fg = [MaFocus]::GetForegroundWindow()
    if ($fg -eq [IntPtr]::Zero) { return }
    if ([MaFocus]::ProcessOf($fg) -ne $G.Pid) {
        if ($G.InFront) { $G.InFront = $false }   # (the user, or the system, moved the focus on)
        $G.User = $fg; return
    }
    $G.FrontPolls++
    if (-not $G.InFront) { $G.InFront = $true; $G.Since = Get-Date; $G.Steals++ }
    # once this launcher has been refused, it stays refused (its right to set the foreground does not come back): straight to the helper
    # a launcher older than ~20 s has (nearly) lost its right to set the foreground: straight to the helper, no refused tries first
    if ($G.InProcRefused -or ((Get-Date) - $G.LauncherStart).TotalSeconds -ge 20) { $res = @{ Ok = $false; How = "failed"; Detail = "launcher too old or refused before" } }
    else { $res = Restore-UserForeground -Hwnd $fg -RestoreTo $G.User; if (-not $res.Ok) { $G.InProcRefused = $true } }
    if (-not $res.Ok -and ((Get-Date) - $G.LastHelper).TotalMilliseconds -ge 900) {
        # refused here: hand it back from a freshly started process (at most about once a second)
        $G.LastHelper = Get-Date; $G.Helpers++
        $hr = Invoke-FocusHelper -ClientPid $G.Pid -UserWindow $G.User
        $res = @{ Ok = $hr.Ok; How = $hr.How; Detail = ($res.Detail + '; ' + $hr.How + "; user idle $([int]([MaFocus]::IdleMs() / 1000)) s, launcher started $([int]((Get-Date) - (Get-Process -Id $PID).StartTime).TotalSeconds) s ago") }
    }
    if ($res.Ok) {
        $ms = [int]((Get-Date) - $G.Since).TotalMilliseconds
        if ($ms -gt $G.LongestMs) { $G.LongestMs = $ms }
        $G.Back++; if ($G.Hows.ContainsKey($res.How)) { $G.Hows[$res.How]++ } else { $G.Hows[$res.How] = 1 }
        $G.InFront = $false
        $d = if ($res.Detail) { " (refused first: $($res.Detail))" } else { '' }
        Write-CL ("focus taken by the client (#$($G.Steals), window $fg), handed back via $($res.How) after $ms ms$d")
    } else {
        $G.Fails++
        if (((Get-Date) - $G.LastWarn).TotalSeconds -ge 10) {
            $G.LastWarn = Get-Date
            Write-CL ("WARNING: the client has the focus (window $fg, $([int]((Get-Date) - $G.Since).TotalSeconds) s) and every hand-back was refused: $($res.Detail); retrying every poll")
        }
    }
}

function Get-FocusGuardSummary([hashtable]$G) {
    $hows = ($G.Hows.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name) x$($_.Value)" }) -join ', '
    if (-not $hows) { $hows = '-' }
    $open = if ($G.InFront) { "; STILL IN FRONT for $([int]((Get-Date) - $G.Since).TotalSeconds) s" } else { '' }
    return "focus guard: the client took the focus $($G.Steals) time(s), handed back $($G.Back) ($hows), longest $($G.LongestMs) ms, refused polls $($G.Fails), helper starts $($G.Helpers)$open"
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
    $moved = $false; $lastRect = $null; $hwnd = [IntPtr]::Zero; $nextSlow = (Get-Date).AddSeconds(2); $frontAfterMove = 0
    # v0.600 focusfix: the focus guard runs from the launch until the client exits, every 250 ms, and hands the focus straight back
    # whenever any client window has it (before: one try during loading and one after the move, so a refused try left the client in
    # front for minutes). A client that has the focus when the world loads grabs the mouse, and on focus loss the game frees it by
    # warping the real cursor to its window centre; the window itself is still only moved after world-in.
    $guard = New-FocusGuard -ProcessId $p.Id -UserWindow $fore
    try {
        while (-not $p.HasExited -and (Get-Date) -lt $deadline) {
            # 100 ms while the client may still take the focus by itself (its own right lasts ~30 s from its start), then 250 ms
            $fast = ((Get-Date) - $p.StartTime).TotalSeconds -lt 40
            Start-Sleep -Milliseconds $(if ($fast) { 100 } else { 250 })
            if ($p.HasExited) { break }
            Invoke-FocusGuard $guard
            if ((Get-Date) -lt $nextSlow) { continue }   # the rest every 2 s, as before
            $nextSlow = (Get-Date).AddSeconds(2)
            if (-not $moved) {
                if ($WorldInLog -and (Test-LogHas $WorldInLog $WorldInPattern)) {
                    Write-CL 'the client is in the world'
                    $settleEnd = (Get-Date).AddSeconds($SettleSeconds)
                    while ((Get-Date) -lt $settleEnd -and -not $p.HasExited) { Start-Sleep -Milliseconds 250; Invoke-FocusGuard $guard }
                    $ok = Move-ClientOffscreen -ProcessId $p.Id -RestoreTo $guard.User
                    if (-not $ok) { Write-CL 'WARNING: the window could not be confirmed off-screen, not minimized and without focus (the focus guard keeps handing it back)' }
                    $moved = $true; $hwnd = [MaWin]::MainWindow([uint32]$p.Id)
                }
            } elseif ($hwnd -ne [IntPtr]::Zero) {
                # after the move: count the polls with the client in front, and keep the last window rectangle for the record
                if ([MaFocus]::ProcessOf([MaFocus]::GetForegroundWindow()) -eq [uint32]$p.Id) { $frontAfterMove++ }
                $r = New-Object MaWin+RECT
                if ([MaWin]::GetWindowRect($hwnd, [ref]$r)) { $lastRect = "L$($r.Left) T$($r.Top) R$($r.Right) B$($r.Bottom)" }
                if ($OnPoll) { try { & $OnPoll $p $hwnd } catch { Write-CL ("OnPoll failed: " + $_) } }
            }
        }
        if (-not $p.HasExited) {
            Write-Host "Timeout: stopping our own instance (pid $($p.Id))."
            Stop-Process -Id $p.Id -Force
        }
        if ($moved) { Write-CL "after the move: client in the foreground at $frontAfterMove of the 2 s polls; last window rect $lastRect; foreground now $([MaWin]::GetForegroundWindow()) (before launch: $fore)" }
        else { Write-CL 'the client quit (or timed out) before "in world" was seen: the window was never moved' }
        Write-CL (Get-FocusGuardSummary $guard)
    } finally {
        if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }   # Ctrl-C / error: only the client this run started
    }
    return $p
}

Export-ModuleMember -Function Enter-ClientLocks, Exit-ClientLocks, Wait-NoForeignClient, Initialize-ClientSettings, Move-ClientOffscreen, Invoke-ClientRun, Save-ClientWindowImage

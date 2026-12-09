<#
.SYNOPSIS
    Starts a Unity player with the Debug Bridge in a window that never takes focus and sits off screen.

.DESCRIPTION
    The game is launched minimized without activation, then moved outside the visible desktop and restored
    there, still without activation. Rendering continues (Run In Background), the user's mouse, keyboard
    and focus are never touched. Waits until the bridge answers /ping and prints its answer.

.EXAMPLE
    ./Start-BridgeGame.ps1 -Exe D:\builds\bridge\Game.exe
    curl "http://127.0.0.1:17777/screenshot?scale=0.5"
#>
param(
    [Parameter(Mandatory = $true)] [string] $Exe,
    [int] $Port = 17777,
    [int] $Width = 1920,
    [int] $Height = 1080,
    [string] $LogFile,
    [switch] $Sound,
    [switch] $Visible,
    [int] $TimeoutSeconds = 90,
    [string[]] $ExtraArgs = @()
)

$ErrorActionPreference = 'Stop'

if (-not ('BridgeWin32' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class BridgeWin32 {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO {
        public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
        public int dwX; public int dwY; public int dwXSize; public int dwYSize;
        public int dwXCountChars; public int dwYCountChars; public int dwFillAttribute;
        public int dwFlags; public short wShowWindow; public short cbReserved2;
        public IntPtr lpReserved2; public IntPtr hStdInput; public IntPtr hStdOutput; public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess; public IntPtr hThread; public int dwProcessId; public int dwThreadId; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPLACEMENT {
        public int length; public int flags; public int showCmd;
        public POINT ptMinPosition; public POINT ptMaxPosition; public RECT rcNormalPosition;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, int flags,
        IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT wp);
    [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT wp);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);

    const int STARTF_USESHOWWINDOW = 1;
    const short SW_SHOWMINNOACTIVE = 7;
    public const int SW_SHOWNOACTIVATE = 4;

    public static int Start(string exe, string args, string dir, bool visible) {
        var si = new STARTUPINFO();
        si.cb = Marshal.SizeOf(si);
        if (!visible) { si.dwFlags = STARTF_USESHOWWINDOW; si.wShowWindow = SW_SHOWMINNOACTIVE; }
        PROCESS_INFORMATION pi;
        var cmd = new StringBuilder("\"" + exe + "\" " + args);
        if (!CreateProcess(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, dir, ref si, out pi))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
        return pi.dwProcessId;
    }

    public static IntPtr FindUnityWindow(int pid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            int wpid; GetWindowThreadProcessId(h, out wpid);
            if (wpid != pid || !IsWindowVisible(h)) return true;
            var sb = new StringBuilder(256); GetClassName(h, sb, sb.Capacity);
            if (sb.ToString() == "UnityWndClass") { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // Restores the window at a position left of the whole virtual desktop, without activating it.
    public static void MoveOffscreen(IntPtr hWnd) {
        var wp = new WINDOWPLACEMENT();
        wp.length = Marshal.SizeOf(wp);
        GetWindowPlacement(hWnd, ref wp);
        int w = wp.rcNormalPosition.Right - wp.rcNormalPosition.Left;
        int h = wp.rcNormalPosition.Bottom - wp.rcNormalPosition.Top;
        int virtualLeft = GetSystemMetrics(76); // SM_XVIRTUALSCREEN
        int left = virtualLeft - w - 200;
        wp.rcNormalPosition.Left = left; wp.rcNormalPosition.Right = left + w;
        wp.rcNormalPosition.Top = 0; wp.rcNormalPosition.Bottom = h;
        wp.showCmd = SW_SHOWNOACTIVATE;
        wp.flags = 0;
        SetWindowPlacement(hWnd, ref wp);
    }
}
'@
}

$exePath = (Resolve-Path $Exe).Path
$argList = @('-debugbridge', '-debugbridge-port', $Port, '-screen-fullscreen', '0', '-screen-width', $Width, '-screen-height', $Height)
if ($Sound) { $argList += '-debugbridge-sound' }
if ($LogFile) { $argList += @('-logFile', "`"$LogFile`"") }
$argList += $ExtraArgs

$gamePid = [BridgeWin32]::Start($exePath, ($argList -join ' '), (Split-Path $exePath), [bool]$Visible)

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$moved = $Visible.IsPresent
$ping = $null
while ((Get-Date) -lt $deadline) {
    if (-not (Get-Process -Id $gamePid -ErrorAction SilentlyContinue)) { throw "the game exited during startup (pid $gamePid)" }
    if (-not $moved) {
        $hwnd = [BridgeWin32]::FindUnityWindow($gamePid)
        if ($hwnd -ne [IntPtr]::Zero) { [BridgeWin32]::MoveOffscreen($hwnd); $moved = $true }
    }
    try {
        $ping = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/ping" -TimeoutSec 2
        if ($moved) { break }
    } catch { }
    Start-Sleep -Milliseconds 300
}

if (-not $ping) { throw "the bridge did not answer on port $Port within $TimeoutSeconds s (pid $gamePid)" }
[pscustomobject]@{ Pid = $gamePid; Port = $Port; Url = "http://127.0.0.1:$Port/"; Screen = "$($ping.width)x$($ping.height)"; Scenes = ($ping.scenes -join ', ') }

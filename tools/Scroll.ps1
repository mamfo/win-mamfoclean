param([int]$Notches = -12)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Wheel {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, int d, IntPtr e);
    public const uint WHEEL = 0x0800;
    public const uint MOVE = 0x0001;
}
"@

$proc = Get-Process -Name MamfoClean | Select-Object -First 1
$hwnd = $proc.MainWindowHandle

Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Wr {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

[Wr]::ShowWindow($hwnd, 9) | Out-Null
for ($i = 1; $i -le 5; $i++) {
    $fg = [Wr]::GetForegroundWindow()
    $fgT = if ($fg -ne [IntPtr]::Zero) { [Wr]::GetWindowThreadProcessId($fg, [IntPtr]::Zero) } else { 0 }
    $myT = [Wr]::GetCurrentThreadId()
    if ($fgT -ne 0) { [Wr]::AttachThreadInput($fgT, $myT, $true) | Out-Null }
    [Wr]::BringWindowToTop($hwnd) | Out-Null
    [Wr]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 400
    if ($fgT -ne 0) { [Wr]::AttachThreadInput($fgT, $myT, $false) | Out-Null }
    if ([Wr]::GetForegroundWindow() -eq $hwnd) { break }
    Start-Sleep -Milliseconds 400
}

$rect = New-Object Wr+RECT
[Wr]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
$cx = [int](($rect.Left + $rect.Right) / 2)
$cy = [int](($rect.Top + $rect.Bottom) / 2)
[Wheel]::SetCursorPos($cx, $cy) | Out-Null
Start-Sleep -Milliseconds 300

foreach ($n in 1..([Math]::Abs($Notches))) {
    [Wheel]::mouse_event([Wheel]::WHEEL, 0, 0, (120 * [Math]::Sign($Notches)), [IntPtr]::Zero)
    Start-Sleep -Milliseconds 150
}
Write-Output ("rolado {0} dentes em {1},{2}" -f $Notches, $cx, $cy)
Start-Sleep -Seconds 2

param(
    [Parameter(Mandatory = $true)][string]$ProcessName,
    [Parameter(Mandatory = $true)][string]$OutFile,
    [int]$WaitSeconds = 4,
    [int]$ProcessId = 0
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Win32b {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$proc = if ($ProcessId -gt 0) {
    Get-Process -Id $ProcessId -ErrorAction Stop
} else {
    Get-Process -Name $ProcessName -ErrorAction Stop | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
}
if (-not $proc) { throw "Janela nao encontrada para $ProcessName" }

$hwnd = $proc.MainWindowHandle
Write-Output ("hwnd={0} titulo='{1}'" -f $hwnd, $proc.MainWindowTitle)

[Win32b]::ShowWindow($hwnd, 9) | Out-Null   # SW_RESTORE

# Anexa a thread da janela ativa para conseguir roubar o foco
$fg = [Win32b]::GetForegroundWindow()
$fgThread = if ($fg -ne [IntPtr]::Zero) { [Win32b]::GetWindowThreadProcessId($fg, [IntPtr]::Zero) } else { 0 }
$myThread = [Win32b]::GetCurrentThreadId()
if ($fgThread -ne 0) { [Win32b]::AttachThreadInput($fgThread, $myThread, $true) | Out-Null }
[Win32b]::BringWindowToTop($hwnd) | Out-Null
[Win32b]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Milliseconds 500
if ($fgThread -ne 0) { [Win32b]::AttachThreadInput($fgThread, $myThread, $false) | Out-Null }

Start-Sleep -Seconds $WaitSeconds

$actual = [Win32b]::GetForegroundWindow()
Write-Output ("foreground agora = {0} (quer {1})" -f $actual, $hwnd)

$rect = New-Object Win32b+RECT
if (-not [Win32b]::GetWindowRect($hwnd, [ref]$rect)) { throw "GetWindowRect falhou" }

$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top
Write-Output ("rect = {0},{1} -> {2}x{3}" -f $rect.Left, $rect.Top, $width, $height)
if ($width -le 0 -or $height -le 0) { throw "Dimensoes invalidas: ${width}x${height}" }

$bmp = New-Object System.Drawing.Bitmap($width, $height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size($width, $height)))
$bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()

Write-Output ("Screenshot: {0} ({1}x{2})" -f $OutFile, $width, $height)

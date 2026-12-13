param(
    [Parameter(Mandatory = $true)][string]$ButtonName,
    [int]$WaitSeconds = 6,
    [int]$ProcessId = 0
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms

$proc = if ($ProcessId -gt 0) {
    Get-Process -Id $ProcessId -ErrorAction Stop
} else {
    Get-Process -Name MamfoClean | Select-Object -First 1
}
if (-not $proc) { throw "processo MamfoClean nao encontrado" }

Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Mouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
    public const uint LEFTDOWN = 0x02;
    public const uint LEFTUP = 0x04;
}
"@

if (-not $proc -or $proc.MainWindowHandle -eq [IntPtr]::Zero) { throw "janela principal nao encontrada" }

# Usa diretamente o handle da janela principal (mais fiel do que procurar por PID)
$win = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
if (-not $win) { throw "Janela nao encontrada" }
Write-Output ("janela: '{0}'" -f $win.Current.Name)

$nameCond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::NameProperty, $ButtonName)

$all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $nameCond)
if ($all.Count -eq 0) {
    Write-Output "elemento nao encontrado; botoes disponiveis:"
    $buttons = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Button)))
    foreach ($b in $buttons) { Write-Output ("  - '{0}' enabled={1}" -f $b.Current.Name, $b.Current.IsEnabled) }
    throw "elemento '$ButtonName' nao encontrado"
}

$target = $null
foreach ($c in $all) { if ($c.Current.IsEnabled) { $target = $c; break } }
if (-not $target) { throw "elemento '$ButtonName' existe mas esta desativado" }

# Coloca a janela em primeiro plano antes de interagir
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Foreground {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
}
"@
$hwnd = $proc.MainWindowHandle
[Foreground]::ShowWindow($hwnd, 9) | Out-Null

$ok = $false
for ($try = 1; $try -le 5; $try++) {
    $fg = [Foreground]::GetForegroundWindow()
    $fgThread = if ($fg -ne [IntPtr]::Zero) { [Foreground]::GetWindowThreadProcessId($fg, [IntPtr]::Zero) } else { 0 }
    $myThread = [Foreground]::GetCurrentThreadId()
    if ($fgThread -ne 0) { [Foreground]::AttachThreadInput($fgThread, $myThread, $true) | Out-Null }
    [Foreground]::BringWindowToTop($hwnd) | Out-Null
    [Foreground]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 400
    if ($fgThread -ne 0) { [Foreground]::AttachThreadInput($fgThread, $myThread, $false) | Out-Null }

    if ([Foreground]::GetForegroundWindow() -eq $hwnd) { $ok = $true; break }
    Start-Sleep -Milliseconds 500
}
if (-not $ok) { throw "nao consegui trazer a janela para primeiro plano" }
Write-Output "janela em primeiro plano"
Start-Sleep -Milliseconds 300

# 1) tenta invocar por padrao de automatizacao
$invoked = $false
try {
    $pat = $target.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pat.Invoke()
    $invoked = $true
    Write-Output "invocado via InvokePattern"
} catch { }

# 2) caso contrario, clica no centro do elemento
if (-not $invoked) {
    $r = $target.Current.BoundingRectangle
    $cx = [int]($r.X + $r.Width / 2)
    $cy = [int]($r.Y + $r.Height / 2)
    [Mouse]::SetCursorPos($cx, $cy) | Out-Null
    Start-Sleep -Milliseconds 300
    [Mouse]::mouse_event([Mouse]::LEFTDOWN, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [Mouse]::mouse_event([Mouse]::LEFTUP, 0, 0, 0, [IntPtr]::Zero)
    Write-Output ("clicado em {0},{1} (rect={2})" -f $cx, $cy, $r)
}

Write-Output "a aguardar..."
Start-Sleep -Seconds $WaitSeconds

$texts = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)))
Write-Output "---- textos ----"
foreach ($t in $texts) {
    $n = $t.Current.Name
    if ($n) { Write-Output $n }
}

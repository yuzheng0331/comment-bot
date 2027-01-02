Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public class WPost5 {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  public static IntPtr Find(IntPtr p) {
    IntPtr r = IntPtr.Zero;
    EnumChildWindows(p, (h, l) => { var sb = new StringBuilder(256); GetClassName(h, sb, 256); if (sb.ToString() == "Chrome_RenderWidgetHostHWND") { r = h; return false; } return true; }, IntPtr.Zero);
    return r;
  }
}
"@
$p = Get-Process msedge | Where-Object { $_.MainWindowTitle -like "*UIA-TEST*" } | Select-Object -First 1
if (-not $p) { Write-Output "no UIA-TEST"; exit 1 }
[void][WPost5]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 800
$win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
$ce = $null
foreach ($e in $all) { try { if ($e.Current.Name -like '*UIA可编辑区*') { $ce = $e } } catch {} }
if ($ce) { $ce.SetFocus(); Write-Output "ce focused" }
Start-Sleep -Milliseconds 500
$h = [WPost5]::Find($p.MainWindowHandle)
Write-Output ("render hwnd: " + $h)
if ($h -eq [IntPtr]::Zero) { exit 1 }

# switch to notepad
$np = Get-Process notepad -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if ($np) { [void][WPost5]::SetForegroundWindow($np.MainWindowHandle); Write-Output "switched to notepad" }
Start-Sleep -Milliseconds 800

foreach ($c in 'BG1'.ToCharArray()) {
  [void][WPost5]::PostMessage($h, 0x0102, [IntPtr][int]$c, [IntPtr]::Zero)
  Start-Sleep -Milliseconds 30
}
Write-Output "posted BG1 while notepad foreground"

# 保持 hwnd 存在：不退出前调用一下 SetFocus? 先看事件
Start-Sleep -Milliseconds 800

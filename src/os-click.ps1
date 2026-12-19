# OS 级真实鼠标点击：激活匹配窗口后，在给定屏幕坐标点击（逻辑像素）
# 用法: powershell -File src\os-click.ps1 -TitlePattern '\u6296\u97f3' -X 460 -Y 847
param( [string]$ProfileDir = 'profile-b', 
  [string]$TitlePattern = '\u6296\u97f3',
  [int]$X = 0,
  [int]$Y = 0,
  [switch]$NoActivate
)

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class OsClick {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static void Click(int x, int y) {
    SetCursorPos(x, y);
    System.Threading.Thread.Sleep(120);
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
    System.Threading.Thread.Sleep(70);
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
}
"@

if (-not $NoActivate) {
  $all = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
$p = $null
foreach ($c in $all) {
  $cl = (Get-CimInstance Win32_Process -Filter "ProcessId=$($c.Id)" -ErrorAction SilentlyContinue).CommandLine
  if ($cl -and $cl -like "*$ProfileDir*") { $p = $c; break }
}
if (-not $p) { $p = $all | Where-Object { $_.MainWindowTitle -match $WindowMatch } | Select-Object -First 1 }
  if (-not $p) { Write-Host "no window matching $TitlePattern"; exit 1 }
  [void][OsClick]::ShowWindow($p.MainWindowHandle, 9)
  [void][OsClick]::SetForegroundWindow($p.MainWindowHandle)
  Start-Sleep -Milliseconds 450
  $r = New-Object OsClick+RECT
  [void][OsClick]::GetWindowRect($p.MainWindowHandle, [ref]$r)
  Write-Host "window: $($p.MainWindowTitle.Substring(0, [Math]::Min(30, $p.MainWindowTitle.Length))) rect=$($r.Left),$($r.Top)-$($r.Right),$($r.Bottom)"
}

[OsClick]::Click($X, $Y)
Write-Host "clicked $X,$Y"

# 诊断：激活窗口后，前台句柄是不是它、光标位置、该坐标下的窗口
param( [string]$ProfileDir = 'profile-b', [int]$X = 460, [int]$Y = 847, [string]$TitlePattern = '\u6296\u97f3')
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Dg {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
}
"@
$p = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -match $TitlePattern } | Select-Object -First 1
if (-not $p) { Write-Host "no window"; exit 1 }
[void][Dg]::ShowWindow($p.MainWindowHandle, 9)
[void][Dg]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 600
$fg = [Dg]::GetForegroundWindow()
Write-Host "our=$($p.MainWindowHandle) fg=$fg same=$($fg -eq $p.MainWindowHandle)"
[void][Dg]::SetCursorPos($X, $Y)
Start-Sleep -Milliseconds 200
$pt = New-Object Dg+POINT
[void][Dg]::GetCursorPos([ref]$pt)
$w = [Dg]::WindowFromPoint($pt)
Write-Host "cursor=$($pt.X),$($pt.Y) atPoint=$w"

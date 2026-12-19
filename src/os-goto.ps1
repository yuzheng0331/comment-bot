# OS 级：激活指定 Chrome 窗口 → Ctrl+L → 粘贴 URL → 回车
param( [string]$ProfileDir = 'profile-b', 
  [Parameter(Mandatory=$true)][string]$Url,
  [string]$TitlePattern = '\u6296\u97f3'
)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class OsGoto {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  public static void Combo(byte mod, byte key) {
    keybd_event(mod, 0, 0, UIntPtr.Zero);
    keybd_event(key, 0, 0, UIntPtr.Zero);
    keybd_event(key, 0, 2, UIntPtr.Zero);
    keybd_event(mod, 0, 2, UIntPtr.Zero);
  }
  public static void Key(byte k) {
    keybd_event(k, 0, 0, UIntPtr.Zero);
    keybd_event(k, 0, 2, UIntPtr.Zero);
  }
}
"@
$all = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
$p = $null
foreach ($c in $all) {
  $cl = (Get-CimInstance Win32_Process -Filter "ProcessId=$($c.Id)" -ErrorAction SilentlyContinue).CommandLine
  if ($cl -and $cl -like "*$ProfileDir*") { $p = $c; break }
}
if (-not $p) { $p = $all | Where-Object { $_.MainWindowTitle -match $WindowMatch } | Select-Object -First 1 }
if (-not $p) { Write-Host "no window"; exit 1 }
[void][OsGoto]::ShowWindow($p.MainWindowHandle, 9)
[void][OsGoto]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 400
[OsGoto]::Combo(0x11, 0x4C)
Start-Sleep -Milliseconds 300
Set-Clipboard -Value $Url
Start-Sleep -Milliseconds 150
[OsGoto]::Combo(0x11, 0x56)
Start-Sleep -Milliseconds 250
[OsGoto]::Key(0x0D)
Start-Sleep -Seconds 6
Write-Host "navigated $Url"

# OS 级单键：-Key Backspace|Enter|Delete|Escape
param( [string]$ProfileDir = 'profile-b', [string]$Key = "Backspace", [string]$TitlePattern = '\u6296\u97f3')
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class OsKey1 {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  public static void Key(byte k) { keybd_event(k,0,0,UIntPtr.Zero); keybd_event(k,0,2,UIntPtr.Zero); }
}
"@
$p = Get-Process chrome,msedge -ErrorAction SilentlyContinue |
  Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -match $TitlePattern } | Select-Object -First 1
if (-not $p) { Write-Host "no window"; exit 1 }
[void][OsKey1]::ShowWindow($p.MainWindowHandle, 9)
[void][OsKey1]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 300
$vk = switch ($Key) {
  "Backspace" { 0x08 } "Enter" { 0x0D } "Delete" { 0x2E } "Escape" { 0x1B } "Tab" { 0x09 } default { 0x08 }
}
[OsKey1]::Key([byte]$vk)
Write-Host "key $Key"

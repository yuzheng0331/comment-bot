# OS 级：激活窗口 → 选中并清空输入框 → 粘贴文案 → 点「发送」按钮 → 记录时间
# 用法: powershell -File src\os-send.ps1 -Text "文案" -SendX 773 -SendY 847
param(
  [string]$Text = "",
  [int]$SendX = 773,
  [int]$SendY = 847,
  [int]$AfterSendMs = 900,
  [string]$TitlePattern = '\u6296\u97f3'
)

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class OsSend {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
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
  public static void Click(int x, int y) {
    SetCursorPos(x, y);
    System.Threading.Thread.Sleep(90);
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
    System.Threading.Thread.Sleep(60);
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
}
"@

$p = Get-Process chrome,msedge -ErrorAction SilentlyContinue |
  Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -match $TitlePattern } |
  Select-Object -First 1
if (-not $p) { Write-Host "no window"; exit 1 }
[void][OsSend]::ShowWindow($p.MainWindowHandle, 9)
[void][OsSend]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 500

[OsSend]::Combo(0x11, 0x41)   # Ctrl+A
Start-Sleep -Milliseconds 120
[OsSend]::Key(0x2E)           # Delete
Start-Sleep -Milliseconds 150

if ($Text) {
  Set-Clipboard -Value $Text
  Start-Sleep -Milliseconds 120
  [OsSend]::Combo(0x11, 0x56) # Ctrl+V
  Start-Sleep -Milliseconds 350
}

[OsSend]::Click($SendX, $SendY)
Start-Sleep -Milliseconds $AfterSendMs
Write-Host ("sent " + (Get-Date -Format 'HH:mm:ss') + " | " + $Text)

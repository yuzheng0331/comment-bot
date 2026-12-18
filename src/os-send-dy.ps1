# 抖音 OS 级发送（Win32 真实键鼠，无 CDP）
# 改进点：
#  1) 粘贴前 Ctrl+A + Delete 清空，避免残留叠加
#  2) 用 Enter 提交（不依赖"发送"按钮的位置——长评论折行后按钮会下移）
#  3) 提交后自检：Ctrl+A Ctrl+C 读回编辑框，和原文相同说明没提交成功，再按一次 Enter
#  4) 停止：出现 out\os-stop.txt 即退出（每轮检查）
# 用法: powershell -File src\os-send-dy.ps1 -File out\xxx.jsonl -Start 3 -Limit 50 -EveryMs 3500 -InputX 271 -InputY 808 -WindowMatch '\u6296\u97f3'
param(
  [string]$File,
  [int]$Limit = 0,
  [int]$Start = 0,
  [int]$EveryMs = 3500,
  [int]$InputX = 271,
  [int]$InputY = 808,
  [string]$WindowMatch = '\u6296\u97f3',
  [switch]$DryRun
)

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DySend {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static void Combo(byte mod, byte key) {
    keybd_event(mod,0,0,UIntPtr.Zero); keybd_event(key,0,0,UIntPtr.Zero);
    keybd_event(key,0,2,UIntPtr.Zero); keybd_event(mod,0,2,UIntPtr.Zero);
  }
  public static void Key(byte k) { keybd_event(k,0,0,UIntPtr.Zero); keybd_event(k,0,2,UIntPtr.Zero); }
  public static void Click(int x, int y) {
    SetCursorPos(x, y); System.Threading.Thread.Sleep(90);
    mouse_event(0x0002,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(60);
    mouse_event(0x0004,0,0,0,UIntPtr.Zero);
  }
}
"@

$ErrorActionPreference = "Stop"
if (-not $File) { throw "需要 -File" }

$texts = @()
foreach ($line in Get-Content $File -Encoding UTF8) {
  $s = $line.Trim()
  if (-not $s) { continue }
  if ($s.StartsWith("{")) { try { $s = ($s | ConvertFrom-Json).text } catch { } }
  $s = ($s -replace "\r?\n", " ").Trim()
  if ($s) { $texts += $s }
}
if ($Start -gt 0) { $texts = $texts[$Start..($texts.Count - 1)] }
if ($Limit -gt 0) { $texts = $texts | Select-Object -First $Limit }

$p = Get-Process chrome -ErrorAction SilentlyContinue |
  Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -match $WindowMatch } |
  Select-Object -First 1
if (-not $p) { throw "没找到窗口 ($WindowMatch)" }

$r = New-Object DySend+RECT
[void][DySend]::GetWindowRect($p.MainWindowHandle, [ref]$r)
Write-Host "窗口 rect=$($r.Left),$($r.Top)-$($r.Right),$($r.Bottom) size=$($r.Right-$r.Left)x$($r.Bottom-$r.Top)"

$stopFile = Join-Path (Get-Location) "out\os-stop.txt"
$logPath = "out\os-dy-run.log"
$sw = [Diagnostics.Stopwatch]::StartNew()
$sent = 0
$fail = 0

foreach ($t in $texts) {
  if (Test-Path $stopFile) { Write-Host "发现停止文件，退出（已发 $sent）"; break }

  [void][DySend]::ShowWindow($p.MainWindowHandle, 9)
  [void][DySend]::SetForegroundWindow($p.MainWindowHandle)
  Start-Sleep -Milliseconds 150

  # 点输入框（真实坐标 + 小抖动）
  [DySend]::Click($InputX + (Get-Random -Minimum -4 -Maximum 5), $InputY + (Get-Random -Minimum -3 -Maximum 4))
  Start-Sleep -Milliseconds 180

  # 清空残留
  [DySend]::Combo(0x11, 0x41)
  Start-Sleep -Milliseconds 80
  [DySend]::Key(0x2E)
  Start-Sleep -Milliseconds 80

  Set-Clipboard -Value $t
  Start-Sleep -Milliseconds 80
  [DySend]::Combo(0x11, 0x56)
  Start-Sleep -Milliseconds 320

  if ($DryRun) { Write-Host "[dry] $t"; continue }

  # Enter 提交
  [DySend]::Key(0x0D)
  Start-Sleep -Milliseconds 800

  # 自检：读回编辑框
  [DySend]::Combo(0x11, 0x41)
  Start-Sleep -Milliseconds 80
  [DySend]::Combo(0x11, 0x43)
  Start-Sleep -Milliseconds 200
  $back = (Get-Clipboard -Raw) -replace "\r?\n", " "
  if ($back -and $back.Trim() -eq $t.Trim()) {
    # 没清空 = 没提交成功，重试 Enter 一次
    [DySend]::Key(0x0D)
    Start-Sleep -Milliseconds 900
    [DySend]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 80; [DySend]::Combo(0x11, 0x43); Start-Sleep -Milliseconds 200
    $back2 = (Get-Clipboard -Raw) -replace "\r?\n", " "
    if ($back2 -and $back2.Trim() -eq $t.Trim()) {
      $fail++
      $line = "$(Get-Date -Format 'HH:mm:ss.fff') FAIL [$($sent+1)] $t"
      Add-Content -Path $logPath -Value $line -Encoding UTF8
      Write-Host $line
      continue
    }
  }

  $sent++
  $line = "$(Get-Date -Format 'HH:mm:ss.fff') OK [$sent] $t"
  Add-Content -Path $logPath -Value $line -Encoding UTF8
  Write-Host $line

  $g = $EveryMs * (0.55 + 0.9 * ([Random]::new()).NextDouble())
  Start-Sleep -Milliseconds ([int]$g)
}

Write-Host "完成：成功 $sent 条，失败 $fail 条，用时 $([int]$sw.Elapsed.TotalSeconds)s"

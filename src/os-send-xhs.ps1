# 小红书 前台 OS 级发送（Win32 真实键鼠，无 CDP）—— UIA 版
# 和 os-send-dy.ps1 的区别：
#   - 输入框/发送按钮都用 UI Automation 实时定位（不再需要 -Calibrate 校准坐标）
#   - 小红书 Enter 不提交，必须点「发送」按钮
# 用法: powershell -File src\os-send-xhs.ps1 -ProfileDir profile-d -File out\comments-xxx.jsonl -EveryMs 4000
param(
  [string]$File,
  [int]$Limit = 0,
  [int]$Start = 0,
  [int]$EveryMs = 4000,
  [string]$ProfileDir = 'profile-d',
  [string]$WindowMatch = '\u5c0f\u7ea2\u4e66',
  [switch]$DryRun
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DpiAw {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[void][DpiAw]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class XhsSend {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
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

# ---- 读文案 ----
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

# ---- 找窗口：按 --user-data-dir 里的 ProfileDir 匹配（避免和别的 Chrome 窗口重名）----
$all = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
$p = $null
foreach ($c in $all) {
  $cl = (Get-CimInstance Win32_Process -Filter "ProcessId=$($c.Id)" -ErrorAction SilentlyContinue).CommandLine
  if ($cl -and $cl -like "*$ProfileDir*") { $p = $c; break }
}
if (-not $p) { $p = $all | Where-Object { $_.MainWindowTitle -match $WindowMatch } | Select-Object -First 1 }
if (-not $p) { throw "没找到窗口（ProfileDir=$ProfileDir）" }
Write-Host "窗口: $($p.MainWindowTitle.Substring(0,[Math]::Min(40,$p.MainWindowTitle.Length)))"

# ---- UIA 定位 ----
function Get-Descendants($hwnd) {
  $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
  return $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
}

function Find-Input($hwnd) {
  # 小红书评论框是 contenteditable <p class="content-input">，UIA 里是一个**无名 Group**，
  # 里面有一个占位 Text「评论」。所以先找占位文字，再取它的父级（ControlViewWalker）矩形。
  try {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
    $els = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    foreach ($e in $els) {
      try {
        $ct = $e.Current.ControlType.ProgrammaticName
        if ($ct -ne 'ControlType.Text') { continue }
        $n = ($e.Current.Name + '').Trim()
        if ($n -ne '评论' -and $n -notmatch '说点什么|留下你的评论') { continue }
        $par = $walker.GetParent($e)
        if ($par -ne $null) {
          $r = $par.Current.BoundingRectangle
          if ($r.Width -gt 60 -and $r.Height -gt 20) {
            return @{ x = [int]($r.X + $r.Width/2); y = [int]($r.Y + $r.Height/2); w = [int]$r.Width }
          }
        }
      } catch { }
    }
    # 兜底：名字型
    foreach ($e in $els) {
      try {
        $ct = $e.Current.ControlType.ProgrammaticName
        $n = $e.Current.Name
        $r = $e.Current.BoundingRectangle
        if ($ct -match 'Edit|Document|ComboBox' -and $n -match '说点什么|留下你的评论' -and $r.Width -gt 80) {
          return @{ x = [int]($r.X + $r.Width/2); y = [int]($r.Y + $r.Height/2); w = [int]$r.Width }
        }
      } catch { }
    }
    return $null
  } catch { return $null }
}

function Find-SendBtn($hwnd) {
  try {
    $els = Get-Descendants $hwnd
    foreach ($e in $els) {
      $n = ($e.Current.Name + '') ; $ct = $e.Current.ControlType.ProgrammaticName
      $r = $e.Current.BoundingRectangle
      if ($ct -match 'Button' -and $n -match '^\s*发送\s*$' -and $r.Width -gt 20) {
        return @{ x = [int]($r.X + $r.Width/2); y = [int]($r.Y + $r.Height/2) }
      }
    }
    return $null
  } catch { return $null }
}

$stopFile = Join-Path (Get-Location) "out\os-stop.txt"
$logPath = "out\os-xhs-run.log"
$sent = 0
$fail = 0

foreach ($t in $texts) {
  if ([XhsSend]::GetAsyncKeyState(0x7B) -ne 0) { Write-Host "F12 停止（已发 $sent）"; break }
  if (Test-Path $stopFile) { Write-Host "发现停止文件，退出（已发 $sent）"; break }

  [void][XhsSend]::ShowWindow($p.MainWindowHandle, 9)
  [void][XhsSend]::SetForegroundWindow($p.MainWindowHandle)
  Start-Sleep -Milliseconds 150

  $inp = Find-Input $p.MainWindowHandle
  if (-not $inp) {
    Write-Host "[warn] 没找到评论输入框：请确认已打开笔记并展开评论区"
    Start-Sleep -Seconds 3
    $inp = Find-Input $p.MainWindowHandle
  }
  if (-not $inp) { Write-Host "[stop] 仍然没有输入框，退出"; break }

  # 点输入框 → 选中文案并复制 → 点发送（小红书的发送按钮只有输入文字后才可用）
  if (-not $DryRun) {
    # 先 Ctrl+A Delete 清掉上一条残留（小红书 contenteditable 会保留失败的文字）
    [XhsSend]::Click($inp.x, $inp.y)
    Start-Sleep -Milliseconds 150
    [XhsSend]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 60
    [XhsSend]::Key(0x2E); Start-Sleep -Milliseconds 60
  }

  Set-Clipboard -Value $t
  Start-Sleep -Milliseconds 80
  [XhsSend]::Combo(0x11, 0x56)   # Ctrl+V
  Start-Sleep -Milliseconds 400

  if ($DryRun) { Write-Host "[dry] $t"; continue }

  $btn = Find-SendBtn $p.MainWindowHandle
  if ($btn) {
    [XhsSend]::Click($btn.x, $btn.y)
    Start-Sleep -Milliseconds 900
    $sent++
    $line = "$(Get-Date -Format 'HH:mm:ss.fff') OK [$sent] $t"
    Add-Content -Path $logPath -Value $line -Encoding UTF8
    Write-Host $line
  } else {
    # 找不到「发送」按钮就退回 Enter（部分版本可用）
    [XhsSend]::Key(0x0D)
    Start-Sleep -Milliseconds 300
    [XhsSend]::Key(0x0D)
    Start-Sleep -Milliseconds 900
    $sent++
    $line = "$(Get-Date -Format 'HH:mm:ss.fff') OK? [$sent] $t"
    Add-Content -Path $logPath -Value $line -Encoding UTF8
    Write-Host $line
  }

  $g = $EveryMs * (0.55 + 0.9 * ([Random]::new()).NextDouble())
  Start-Sleep -Milliseconds ([int]$g)
}

Write-Host "完成：发出 $sent 条，失败 $fail 条"

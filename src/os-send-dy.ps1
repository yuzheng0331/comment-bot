# 抖音 OS 级发送（Win32 真实键鼠，无 CDP）——拟人节奏版
#  1) 鼠标从窗口外移入（弧线路径、缓入缓出、带抖动），再点击输入框
#  2) 每条只有两个按键动作：Ctrl+V 粘贴、Enter 提交（不再每条 Ctrl+A/Delete/读回校验）
#  3) 每 -VerifyEvery 条抽样读回一次，确认没有堆积；发现没清空才补 Enter / 清空
#  4) 停止：出现 out\os-stop.txt 即退出
# 用法: powershell -File src\os-send-dy.ps1 -File out\xxx.jsonl -Start 3 -Limit 50 -EveryMs 3500 -InputX 271 -InputY 808 -WindowMatch '\u6296\u97f3'
param( [string]$ProfileDir = 'profile-b', 
  [string]$File,
  [int]$Limit = 0,
  [int]$Start = 0,
  [int]$EveryMs = 3500,
  [int]$InputX = 271,
  [int]$InputY = 808,
  [string]$WindowMatch = '\u6296\u97f3',
  [int]$VerifyEvery = 20,
  [switch]$DryRun
)

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DySend2 {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, int d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

  static Random rnd = new Random();
  public static void Combo(byte mod, byte key) {
    keybd_event(mod,0,0,UIntPtr.Zero); keybd_event(key,0,0,UIntPtr.Zero);
    keybd_event(key,0,2,UIntPtr.Zero); keybd_event(mod,0,2,UIntPtr.Zero);
  }
  public static void Key(byte k) { keybd_event(k,0,0,UIntPtr.Zero); keybd_event(k,0,2,UIntPtr.Zero); }

  // 从当前位置沿弧线移到目标（缓入缓出 + 抖动），而不是一步到位的瞬移
  public static void MoveHuman(int tx, int ty) {
    POINT p; GetCursorPos(out p);
    int sx = p.X, sy = p.Y;
    double dx = tx - sx, dy = ty - sy;
    double dist = Math.Sqrt(dx * dx + dy * dy);
    if (dist < 4) { SetCursorPos(tx, ty); return; }
    double nx = -dy / dist, ny = dx / dist;
    double curve = dist * (0.05 + rnd.NextDouble() * 0.15) * (rnd.NextDouble() < 0.5 ? -1 : 1);
    double cx = (sx + tx) / 2.0 + nx * curve, cy = (sy + ty) / 2.0 + ny * curve;
    int steps = (int)Math.Max(12, Math.Min(60, dist / 12));
    for (int i = 1; i <= steps; i++) {
      double t = (double)i / steps;
      double e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
      double x = (1 - e) * (1 - e) * sx + 2 * (1 - e) * e * cx + e * e * tx;
      double y = (1 - e) * (1 - e) * sy + 2 * (1 - e) * e * cy + e * e * ty;
      x += (rnd.NextDouble() - 0.5) * 1.5;
      y += (rnd.NextDouble() - 0.5) * 1.5;
      SetCursorPos((int)Math.Round(x), (int)Math.Round(y));
      System.Threading.Thread.Sleep(rnd.Next(8, 22));
    }
    System.Threading.Thread.Sleep(rnd.Next(60, 180));
    SetCursorPos(tx, ty);
    System.Threading.Thread.Sleep(rnd.Next(30, 90));
  }

  public static void Click(int x, int y) {
    MoveHuman(x, y);
    System.Threading.Thread.Sleep(rnd.Next(30, 90));
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
    System.Threading.Thread.Sleep(rnd.Next(40, 110));
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
}
"@

$ErrorActionPreference = "Stop"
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

function Get-InputCenter($hwnd) {
  # 找抖音评论输入框：① 老版 ComboBox ② 新版 comment-input-inner-container ③ 占位文字取父级
  # 只返回落在窗口内的点（输入框被挤出可视区时不乱点）
  try {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
    $wr = New-Object DySend2+RECT
    [void][DySend2]::GetWindowRect($hwnd, [ref]$wr)
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $cands = New-Object System.Collections.ArrayList
    foreach ($e in $all) {
      try {
        $ct = $e.Current.ControlType
        if ($ct -ne $null -and $ct.ProgrammaticName -eq 'ControlType.ComboBox') { [void]$cands.Add($e); continue }
        $cls = "" + $e.Current.ClassName
        if ($cls -like '*comment-input*') { [void]$cands.Add($e); continue }
        $nm = "" + $e.Current.Name
        if ($nm -match '^(留下你的精彩评论|说点什么|留下你的评论)') {
          $par = $walker.GetParent($e)
          if ($par -ne $null) { [void]$cands.Add($par) }
          continue
        }
      } catch { }
    }
    foreach ($e in $cands) {
      try {
        $r = $e.Current.BoundingRectangle
        if ($r.Width -le 50 -or $r.Height -le 10) { continue }
        $cx = $r.X + $r.Width/2; $cy = $r.Y + $r.Height/2
        $inside = ($cx -gt $wr.Left + 2 -and $cx -lt $wr.Right - 2 -and $cy -gt $wr.Top + 2 -and $cy -lt $wr.Bottom - 2)
        if (-not $inside) {
          try {
            $sp = $null
            if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern, [ref]$sp)) {
              $sp.ScrollIntoView()
              Start-Sleep -Milliseconds 300
              $r = $e.Current.BoundingRectangle
              $cx = $r.X + $r.Width/2; $cy = $r.Y + $r.Height/2
              $inside = ($cx -gt $wr.Left + 2 -and $cx -lt $wr.Right - 2 -and $cy -gt $wr.Top + 2 -and $cy -lt $wr.Bottom - 2)
            }
          } catch { }
        }
        if ($inside) { return @{ x = [int]$cx; y = [int]$cy; w = [int]$r.Width } }
      } catch { }
    }
  } catch { }
  return $null
}

function Scroll-CommentPanel($hwnd) {
  # 坐标判定失败后在右侧评论面板上滚轮往下滚几格（再把输入框滚回可视区）
  try {
    $wr = New-Object DySend2+RECT
    [void][DySend2]::GetWindowRect($hwnd, [ref]$wr)
    $sx = [int]($wr.Left + ($wr.Right - $wr.Left) * 0.85)
    $sy = [int]($wr.Top + ($wr.Bottom - $wr.Top) * 0.6)
    [void][DySend2]::SetCursorPos($sx, $sy)
    Start-Sleep -Milliseconds 120
    for ($i = 0; $i -lt 8; $i++) {
      [DySend2]::mouse_event(0x0800, 0, 0, -480, [UIntPtr]::Zero)
      Start-Sleep -Milliseconds 120
    }
    Start-Sleep -Milliseconds 400
  } catch { }
}

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class KeyState {
  [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
}
"@
function Test-StopKey() {
  # F12 停止
  return ([KeyState]::GetAsyncKeyState(0x7B) -ne 0)
}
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

$all = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
$p = $null
foreach ($c in $all) {
  $cl = (Get-CimInstance Win32_Process -Filter "ProcessId=$($c.Id)" -ErrorAction SilentlyContinue).CommandLine
  if ($cl -and $cl -like "*$ProfileDir*") { $p = $c; break }
}
if (-not $p) { $p = $all | Where-Object { $_.MainWindowTitle -match $WindowMatch } | Select-Object -First 1 }
if (-not $p) { throw "没找到窗口 ($WindowMatch)" }

$r = New-Object DySend2+RECT
[void][DySend2]::GetWindowRect($p.MainWindowHandle, [ref]$r)
Write-Host "窗口 rect=$($r.Left),$($r.Top)-$($r.Right),$($r.Bottom) size=$($r.Right-$r.Left)x$($r.Bottom-$r.Top)"

$stopFile = Join-Path (Get-Location) "out\os-stop.txt"
$logPath = "out\os-dy-run.log"
$sw = [Diagnostics.Stopwatch]::StartNew()
$sent = 0
$fail = 0
$sinceVerify = 0

foreach ($t in $texts) {
  if (Test-StopKey) { Write-Host "F12 停止（已发 $sent）"; break }
  if (Test-Path $stopFile) { Write-Host "发现停止文件，退出（已发 $sent）"; break }

  if ($doVerify) {
    $doVerify = $false
    $sinceVerify = 0
    [DySend2]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 80
    [DySend2]::Combo(0x11, 0x43); Start-Sleep -Milliseconds 200
    $back = (Get-Clipboard -Raw) -replace "\r?\n", " "
    if ($back -and $back.Trim().Length -gt 0) {
      Write-Host "[verify] 编辑框非空（$($back.Length) 字），补按 Enter 并清空"
      [DySend2]::Key(0x0D); Start-Sleep -Milliseconds 700
      [DySend2]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 80; [DySend2]::Key(0x2E); Start-Sleep -Milliseconds 80
    } else {
      Write-Host "[verify] 编辑框为空，正常"
    }
  }

  [void][DySend2]::ShowWindow($p.MainWindowHandle, 9)
  [void][DySend2]::SetForegroundWindow($p.MainWindowHandle)
  Start-Sleep -Milliseconds 150

  # 先把指针移到窗口外（窗体下方外侧），再移进来点击——像人从别处把鼠标移进来
  $parkX = [int]($r.Left + ($r.Right - $r.Left) * (0.3 + [Random]::new().NextDouble() * 0.4))
  $parkY = [int]($r.Bottom + 20 + [Random]::new().NextDouble() * 40)
  [void][DySend2]::SetCursorPos($parkX, $parkY)
  Start-Sleep -Milliseconds (Get-Random -Minimum 120 -Maximum 320)

  $pt = Get-InputCenter $p.MainWindowHandle
  if (-not $pt) {
    Write-Host "[warn] 输入框不在窗口内或没找到（长文可能把面板挤下去了）——滚轮滚回评论面板再试"
    Scroll-CommentPanel $p.MainWindowHandle
    Start-Sleep -Milliseconds 800
    $pt = Get-InputCenter $p.MainWindowHandle
  }
  if (-not $pt) {
    Write-Host "[warn] 仍然没找到：请确认评论区已展开（图文要先点右侧 评论(N)）"
    Start-Sleep -Seconds 2
    $pt = Get-InputCenter $p.MainWindowHandle
  }
  if (-not $pt) { Write-Host "[stop] 仍然没有可点击的输入框，退出（不乱点窗口外）"; break }
  $cx = $pt.x; $cy = $pt.y
  [DySend2]::Click($cx + (Get-Random -Minimum -4 -Maximum 5), $cy + (Get-Random -Minimum -3 -Maximum 4))
  Start-Sleep -Milliseconds (Get-Random -Minimum 140 -Maximum 320)

  Set-Clipboard -Value $t
  Start-Sleep -Milliseconds (Get-Random -Minimum 60 -Maximum 160)
  [DySend2]::Combo(0x11, 0x56)   # Ctrl+V
  Start-Sleep -Milliseconds (Get-Random -Minimum 180 -Maximum 420)

  if ($DryRun) { Write-Host "[dry] $t"; continue }

  # 中文输入法会吞掉第一次 Enter（确认候选词），所以要按两次
  [DySend2]::Key(0x0D)
  Start-Sleep -Milliseconds (Get-Random -Minimum 150 -Maximum 300)
  [DySend2]::Key(0x0D)
  Start-Sleep -Milliseconds (Get-Random -Minimum 600 -Maximum 1100)

  $sent++
  $sinceVerify++
  $line = "$(Get-Date -Format 'HH:mm:ss.fff') OK [$sent] $t"
  Add-Content -Path $logPath -Value $line -Encoding UTF8
  Write-Host $line

  # 抽样校验：留到下一轮开头再做（刚按完 Enter 页面还没清空，立刻读会误判）
  $doVerify = ($VerifyEvery -gt 0 -and $sinceVerify -ge $VerifyEvery)
  if ($false) {
    $sinceVerify = 0
    [DySend2]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 80
    [DySend2]::Combo(0x11, 0x43); Start-Sleep -Milliseconds 200
    $back = (Get-Clipboard -Raw) -replace "\r?\n", " "
    if ($back -and $back.Trim().Length -gt 0) {
      Write-Host "[verify] 编辑框非空（$($back.Length) 字），补按 Enter 并清空"
      [DySend2]::Key(0x0D); Start-Sleep -Milliseconds 700
      [DySend2]::Combo(0x11, 0x41); Start-Sleep -Milliseconds 80; [DySend2]::Key(0x2E); Start-Sleep -Milliseconds 80
    } else {
      Write-Host "[verify] 编辑框为空，正常"
    }
  }

  # 节奏：指数型抖动（同一条均值，单条随机）
  $g = $EveryMs * (0.55 + 0.9 * ([Random]::new()).NextDouble())
  Start-Sleep -Milliseconds ([int]$g)
}

Write-Host "完成：发出 $sent 条，失败 $fail 条，用时 $([int]$sw.Elapsed.TotalSeconds)s"

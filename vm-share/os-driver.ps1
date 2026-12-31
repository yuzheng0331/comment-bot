# 普通 Chrome 窗口 + 真实键鼠（无调试端口、无扩展、无 CDP）
#
# 用法：
#   1) 校准（只需一次，窗口位置/缩放下）：
#      powershell -File src\os-driver.ps1 -Calibrate -Coords out\os-coords.json
#      提示时把鼠标移到「评论输入框」上按回车，再移到「发送」按钮上按回车。
#   2) 发送：
#      powershell -File src\os-driver.ps1 -Coords out\os-coords.json -File out\manual60-zw-doubao.txt
#      可选：-ObserverCdp http://127.0.0.1:9335 -ObserverUrl <完整地址> -ObserverVia <短链> -ObsEvery 10
#
# 行为：剪贴板 ← 文案 → 点输入框 → Ctrl+V → 点「发送」→ 等页面响应。不打字、不加随机停顿。

param(
  [switch]$Calibrate,
  [string]$Coords = "out\os-coords.json",
  [string]$File,
  [int]$Limit = 0,
  [int]$Start = 0,
  [string]$WindowMatch = "",
  [string]$ObserverCdp = "",
  [string]$ObserverUrl = "",
  [string]$ObserverVia = "",
  [int]$ObsEvery = 10,
  [int]$AfterPasteMs = 250,
  [int]$AfterSendMs = 700,
  [int]$EveryMs = 3500,
  [int]$TotalSec = 0
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class Os {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);

  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

  static Random rnd = new Random();

  // 像人的鼠标：从当前位置走一条带弧度的路径过去（缓入缓出），带轻微抖动，
  // 而不是 SetCursorPos 一步跳到目标——一步跳没有中间的 mousemove 事件。
  public static void MoveHuman(int tx, int ty) {
    POINT p;
    GetCursorPos(out p);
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
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); // left down
    System.Threading.Thread.Sleep(rnd.Next(40, 110));
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); // left up
  }

  public static void KeyCombo(byte modifier, byte key) {
    keybd_event(modifier, 0, 0, UIntPtr.Zero);
    keybd_event(key, 0, 0, UIntPtr.Zero);
    keybd_event(key, 0, 2, UIntPtr.Zero);
    keybd_event(modifier, 0, 2, UIntPtr.Zero);
  }
}
"@

function Activate-Window([string]$match) {
  $cands = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
  if ($match) {
    $cands = $cands | Where-Object { $_.MainWindowTitle -match $match }
  }
  $p = $cands | Select-Object -First 1
  if (-not $p) { throw "没找到 Chrome 窗口（WindowMatch=$match）" }
  # 只在最小化时还原：ShowWindow(9) 对最大化窗口会把它变回普通大小，坐标全错
  if ([Os]::IsIconic($p.MainWindowHandle)) { [void][Os]::ShowWindow($p.MainWindowHandle, 9) }
  [void][Os]::SetForegroundWindow($p.MainWindowHandle)
  Start-Sleep -Milliseconds 400
  return $p
}

# ---------- 校准 ----------
if ($Calibrate) {
  $obj = [ordered]@{}
  foreach ($name in @("input", "send")) {
    $label = if ($name -eq "input") { "评论输入框" } else { "「发送」按钮" }
    Write-Host "把鼠标移到 [$label] 上，然后按回车..."
    [void][Console]::ReadLine()
    $pt = New-Object Os+POINT
    [void][Os]::GetCursorPos([ref]$pt)
    $obj[$name] = @{ x = $pt.X; y = $pt.Y }
    Write-Host "  → $($pt.X),$($pt.Y)"
  }
  # 找到一个包含输入框坐标的 Chrome 窗口，记下它的矩形（运行时要比对）
  $rx = $obj["input"].x; $ry = $obj["input"].y
  foreach ($cp in (Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 })) {
    $rect = New-Object Os+RECT
    if ([Os]::GetWindowRect($cp.MainWindowHandle, [ref]$rect)) {
      if ($rx -ge $rect.Left -and $rx -le $rect.Right -and $ry -ge $rect.Top -and $ry -le $rect.Bottom) {
        $obj["window"] = @{ left = $rect.Left; top = $rect.Top; right = $rect.Right; bottom = $rect.Bottom; title = $cp.MainWindowTitle }
        break
      }
    }
  }
  $dir = Split-Path -Parent $Coords
  if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
  ($obj | ConvertTo-Json -Depth 4) | Set-Content -Path $Coords -Encoding UTF8
  Write-Host "已写入 $Coords"
  exit 0
}

if (-not (Test-Path $Coords)) { throw "没有坐标文件 $Coords，先跑 -Calibrate" }
$cfg = Get-Content $Coords -Raw -Encoding UTF8 | ConvertFrom-Json
$inX = [int]$cfg.input.x; $inY = [int]$cfg.input.y
$sendX = [int]$cfg.send.x; $sendY = [int]$cfg.send.y

if (-not $File) { throw "需要 -File <每行一条的 txt 或 jsonl>" }

$texts = @()
foreach ($line in Get-Content $File -Encoding UTF8) {
  $s = $line.Trim()
  if (-not $s) { continue }
  if ($s.StartsWith("{")) {
    try { $s = ($s | ConvertFrom-Json).text } catch { }
  }
  # 文案里的换行折叠成空格：否则一条评论会拆成几条碎片发出去
  $s = ($s -replace "\r?\n", " ").Trim()
  if ($s) { $texts += $s }
}
if ($Start -gt 0) { $texts = $texts[$Start..($texts.Count - 1)] }
if ($Limit -gt 0) { $texts = $texts | Select-Object -First $Limit }

$sw = [Diagnostics.Stopwatch]::StartNew()
$outDir = Join-Path $PSScriptRoot "out"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$logPath = Join-Path $outDir "os-run.log"
$runId = Get-Date -Format "yyyyMMdd-HHmmss"
$sent = 0

$win = Activate-Window $WindowMatch
Write-Host "窗口: $($win.MainWindowTitle)"

if ($cfg.window) {
  $r = New-Object Os+RECT
  [void][Os]::GetWindowRect($win.MainWindowHandle, [ref]$r)
  $d = [Math]::Max([Math]::Abs($r.Left - $cfg.window.left), [Math]::Abs($r.Top - $cfg.window.top))
  $d = [Math]::Max($d, [Math]::Max([Math]::Abs($r.Right - $cfg.window.right), [Math]::Abs($r.Bottom - $cfg.window.bottom)))
  if ($d -gt 4) {
    throw "窗口位置/大小和校准时不一致（差 ${d}px），坐标会错。请恢复窗口后重跑，或重新 -Calibrate。"
  }
}

if ($ObserverCdp) {
  $obsArgs = @("src\verify.js", "--url", $ObserverUrl, "--cdp", $ObserverCdp)
  if ($ObserverVia) { $obsArgs += @("--via", $ObserverVia) }
  $before = (& node @obsArgs 2>&1 | Select-String 'count=(\d+)').Matches.Groups[1].Value
  Write-Host "[observer] 开跑前: $before"
}

foreach ($t in $texts) {
  $sent++
  [void][Os]::SetForegroundWindow($win.MainWindowHandle)
  Start-Sleep -Milliseconds 120
  Set-Clipboard -Value $t
  # 点击落点加一点随机偏移：真人不会每次都点同一个像素
  [Os]::Click($inX + (Get-Random -Minimum -5 -Maximum 6), $inY + (Get-Random -Minimum -3 -Maximum 4))
  Start-Sleep -Milliseconds 150
  [Os]::KeyCombo(0x11, 0x56)   # Ctrl+V
  Start-Sleep -Milliseconds $AfterPasteMs
  [Os]::Click($sendX + (Get-Random -Minimum -4 -Maximum 5), $sendY + (Get-Random -Minimum -3 -Maximum 4))
  Start-Sleep -Milliseconds $AfterSendMs
  $line = "$(Get-Date -Format 'HH:mm:ss.fff') [$sent/$($texts.Count)] $t"
  Add-Content -Path $logPath -Value $line -Encoding UTF8
  Write-Host $line
  # 节奏：-TotalSec 给定时按“总时长预算”排日程，每条间隔带抖动
  # （平均值固定、单条随机），90 条 360 秒即 4 秒/条。
  if ($sent -lt $texts.Count) {
    if ($TotalSec -gt 0) {
      $remaining = $TotalSec - $sw.Elapsed.TotalSeconds
      $left = $texts.Count - $sent
      $avg = [Math]::Max($remaining / $left, 0.2)
      $gap = $avg * (0.55 + 0.9 * [Random]::new().NextDouble())
      if ($gap -gt $avg * 1.9) { $gap = $avg * 1.9 }
      if ($gap -lt 0.3) { $gap = 0.3 }
      Start-Sleep -Milliseconds ([int]($gap * 1000))
    } elseif ($EveryMs -gt 0) {
      $g = $EveryMs * (0.55 + 0.9 * ([Random]::new()).NextDouble())
      Start-Sleep -Milliseconds ([int]$g)
    }
  }

  if ($ObserverCdp -and $ObsEvery -gt 0 -and ($sent % $ObsEvery) -eq 0) {
    $obsArgs = @("src\verify.js", "--url", $ObserverUrl, "--cdp", $ObserverCdp)
    if ($ObserverVia) { $obsArgs += @("--via", $ObserverVia) }
    $out = & node @obsArgs 2>&1
    $m = [regex]::Match(($out -join " "), 'count=(\d+)')
    Write-Host ("[observer] 第 $sent 条后: " + $(if ($m.Success) { $m.Groups[1].Value } else { "null" }) + " 条")
  }
}

Write-Host "完成：发出 $sent 条，日志 $logPath"

# PC web 版 xhs-task：关注 + 点赞 + 收藏（带 unless 语义），最后截图
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$outDir = "D:\comment-bot\out"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$proc = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*小红书*" } | Select-Object -First 1
if (-not $proc) { Write-Output "no Edge xiaohongshu window"; exit 1 }
$win = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
Write-Output ("window: " + $win.Current.Name)

function ChildFold($el) {
  $w = [System.Windows.Automation.TreeWalker]::ControlViewWalker
  $out = @()
  $c = $w.GetFirstChild($el)
  while ($c) { $out += $c; $c = $w.GetNextSibling($c) }
  return $out
}

$condAll = [System.Windows.Automation.Condition]::TrueCondition
$all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condAll)
$collect = $null; $follow = $null; $like = $null
foreach ($e in $all) {
  try {
    $cls = $e.Current.ClassName
    if ($cls -eq 'collect-wrapper' -and -not $collect) { $collect = $e }
    if ($cls -match 'follow-button' -and -not $follow) { $follow = $e }
  } catch {}
}
if (-not $collect) { Write-Output "collect-wrapper not found (note page?)"; exit 2 }

# like-wrapper 与 collect-wrapper 同级
$parent = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($collect)
foreach ($c in (ChildFold $parent)) {
  try { if ($c.Current.ClassName -match 'like-wrapper') { $like = $c } } catch {}
}

function Get-CountText($el) {
  if (-not $el) { return $null }
  $t = $el.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)))
  if ($t) { return $t.Current.Name } else { return $null }
}

Write-Output "--- 状态（动作前）---"
if ($follow) { Write-Output ("follow button: name=" + $follow.Current.Name) } else { Write-Output "follow: not found" }
Write-Output ("like class='" + $like.Current.ClassName + "' count='" + (Get-CountText $like) + "'")
Write-Output ("collect class='" + $collect.Current.ClassName + "' count='" + (Get-CountText $collect) + "'")

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$shot = Join-Path $outDir ("uia-like-$stamp.png")
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Write-Output ("screenshot(before): " + $shot)

# ---------- 动作 ----------
$result = [ordered]@{ window = $win.Current.Name; time = (Get-Date -Format o); follow_before = $null; follow_after = $null; like_before = $null; like_after = $null; collect_before = $null; collect_after = $null; screenshot_before = $shot }

$result.follow_before = if ($follow) { $follow.Current.Name } else { $null }
if ($follow -and $follow.Current.Name -eq '关注') {
  try { $follow.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Write-Output "follow: invoked" } catch { Write-Output ("follow invoke err: " + $_.Exception.Message) }
  Start-Sleep -Milliseconds 1200
  $result.follow_after = $follow.Current.Name
} else { Write-Output ("follow: skipped (name='" + $result.follow_before + "')") }

$result.like_before = Get-CountText $like
try { $like.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Write-Output "like: invoked" } catch { Write-Output ("like invoke err: " + $_.Exception.Message) }
Start-Sleep -Milliseconds 1200
$result.like_after = Get-CountText $like

$result.collect_before = Get-CountText $collect
try { $collect.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Write-Output "collect: invoked" } catch { Write-Output ("collect invoke err: " + $_.Exception.Message) }
Start-Sleep -Milliseconds 1200
$result.collect_after = Get-CountText $collect

$stamp2 = Get-Date -Format 'yyyyMMdd-HHmmss'
$shot2 = Join-Path $outDir ("uia-like-after-$stamp2.png")
$bmp2 = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g2 = [System.Drawing.Graphics]::FromImage($bmp2)
$g2.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$bmp2.Save($shot2, [System.Drawing.Imaging.ImageFormat]::Png)
$g2.Dispose(); $bmp2.Dispose()
$result.screenshot_after = $shot2

$json = $result | ConvertTo-Json -Depth 4
Write-Output $json
$json | Set-Content (Join-Path $outDir ("uia-xhs-task-" + $stamp2 + ".json")) -Encoding UTF8

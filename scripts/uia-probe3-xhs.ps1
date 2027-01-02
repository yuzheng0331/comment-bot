# 探测点赞/收藏/关注元素支持哪些 UIA pattern
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($w in $all) { try { if ($w.Current.Name -like "*小红书*") { $win = $w; break } } catch { } }
if (-not $win) {
  $p = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*小红书*" } | Select-Object -First 1
  if ($p) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
}
if (-not $win) { Write-Output "window not found"; exit 1 }

function Show-Patterns($el, $label) {
  if (-not $el) { Write-Output "$label : not found"; return }
  $pats = @()
  try { foreach ($p in $el.GetSupportedPatterns()) { $pats += $p.ProgrammaticName -replace 'PatternIdentifiers\.', '' } } catch { }
  $r = $el.Current.BoundingRectangle
  Write-Output ("{0} : type={1} name='{2}' enabled={3} rect={4},{5},{6}x{7} patterns={8}" -f $label, ($el.Current.ControlType.ProgrammaticName -replace 'ControlType\.',''), $el.Current.Name, $el.Current.IsEnabled, [int]$r.X, [int]$r.Y, [int]$r.Width, [int]$r.Height, ($pats -join ','))
}

# 关注按钮
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, "关注")
$follow = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
Show-Patterns $follow "关注按钮"

# collect-wrapper
$cw = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, "collect-wrapper")
$collect = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cw)
Show-Patterns $collect "收藏 wrapper"

# like-wrapper 第一个
$lw = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, "like-wrapper like-active")
$like = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $lw)
Show-Patterns $like "点赞 wrapper(第一个)"

# 笔记顶部可能有另一个点赞按钮：找 note-page-collect-board-guide 的父级、以及所有含 note 的 class
$allEls = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
$hits = @()
foreach ($e in $allEls) { try { if ($e.Current.ClassName -match 'note-page|like-wrapper|collect') { $hits += ($e.Current.ClassName + " | " + $e.Current.ControlType.ProgrammaticName) } } catch {} }
$hits | Sort-Object -Unique | Select-Object -First 20 | ForEach-Object { Write-Output $_ }

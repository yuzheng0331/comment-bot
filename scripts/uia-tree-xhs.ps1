# UIA 树形导出（带缩进），定位笔记级 赞/收藏/关注 和 自己的头像
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$p = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*小红书*" } | Select-Object -First 1
if ($p) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
if (-not $win) { Write-Output "Edge window not found"; exit 1 }
Write-Output ("window: " + $win.Current.Name)

$sb = New-Object System.Text.StringBuilder
$walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker

function Walk($el, [int]$depth) {
  if ($depth -gt 30) { return }
  try {
    $ct = $el.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
    $n = $el.Current.Name
    $cls = $el.Current.ClassName
    $line = ("{0}{1} name='{2}' class='{3}'" -f ('  ' * $depth), $ct, ($n -replace "`n", ' ').Trim(), $cls)
    [void]$sb.AppendLine($line)
    $child = $walker.GetFirstChild($el)
    while ($child -ne $null) {
      Walk $child ($depth + 1)
      $child = $walker.GetNextSibling($child)
    }
  } catch { }
}

Walk $win 0
$sb.ToString() | Set-Content -Path "D:\comment-bot\out\uia-tree.txt" -Encoding UTF8
Write-Output ("tree lines: " + ($sb.ToString() -split "`n").Count)

$t = $sb.ToString()
foreach ($k in '说点什么', '收藏', '关注', 'like-wrapper', 'collect-wrapper', 'avatar', 'content-input', '发送') {
  Write-Output ("--- " + $k + " ---")
  ($t -split "`n") | Where-Object { $_ -like "*$k*" } | Select-Object -First 6
}

# 只读 UIA 探测：把当前小红书页面的控件树列出来（不点击任何东西）
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($w in $all) {
  try { if ($w.Current.Name -like "*小红书*") { $win = $w; break } } catch { }
}
if (-not $win) {
  $p = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*小红书*" } | Select-Object -First 1
  if ($p) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
}
if (-not $win) { Write-Output "window not found"; exit 1 }
Write-Output ("window: " + $win.Current.Name)

$out = @()
$els = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($e in $els) {
  try {
    $n = $e.Current.Name
    if (-not $n) { continue }
    $ct = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
    $out += ("{0}`t{1}" -f $ct, $n)
  } catch { }
}
$out | Set-Content -Path "D:\comment-bot\out\uia-probe.txt" -Encoding UTF8
Write-Output ("elements: " + $out.Count)
Write-Output ("saved to out\uia-probe.txt")
# 只看名字里带 赞/收藏/关注/评论 的
$hits = $out | Where-Object { $_ -match '赞|收藏|关注|评论' }
Write-Output "--- 命中 ---"
$hits | Select-Object -First 40 | ForEach-Object { Write-Output $_ }

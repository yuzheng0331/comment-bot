# 只读 UIA 深度探测：输出 ControlType / Name / AutomationId / ClassName / HelpText / IsEnabled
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

$out = @()
$els = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($e in $els) {
  try {
    $ct = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
    $n = $e.Current.Name
    $aid = $e.Current.AutomationId
    $cls = $e.Current.ClassName
    $ht = $e.Current.HelpText
    $out += ("{0}`t{1}`t{2}`t{3}`t{4}" -f $ct, ($n -replace "`t",' '), $aid, $cls, ($ht -replace "`t",' '))
  } catch { }
}
$out | Set-Content -Path "D:\comment-bot\out\uia-probe2.txt" -Encoding UTF8
Write-Output ("elements: " + $out.Count)
$byType = $out | ForEach-Object { ($_ -split "`t")[0] } | Group-Object | Sort-Object Count -Descending
$byType | ForEach-Object { Write-Output ("{0,3}  {1}" -f $_.Count, $_.Name) }
# 找没名字的按钮/可点击物
Write-Output "--- 无名 Button/Image/Hyperlink 前 30 ---"
$out | Where-Object { $_ -match '^(Button|Image|Hyperlink)\t\t' } | Select-Object -First 30 | ForEach-Object { Write-Output $_ }
Write-Output "--- class 含 like/collect 的 ---"
$out | Where-Object { $_ -match 'like|collect|follow|note' } | Select-Object -First 30 | ForEach-Object { Write-Output $_ }

# UIA 事件测试：在虚拟机里运行，需要 Edge 开着 http://172.21.144.1:8000/uia-test.html
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($w in $all) {
  try {
    if ($w.Current.Name -like "*UIA-TEST*") { $win = $w; break }
  } catch { }
}
if (-not $win) {
  # 退路：按 Edge 进程的主窗口句柄拿 AutomationElement
  $p = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*UIA-TEST*" } | Select-Object -First 1
  if ($p) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
}
if (-not $win) { Write-Output "window UIA-TEST not found"; exit 1 }
Write-Output ("window: " + $win.Current.Name)

function Find-ByName([string]$name) {
  $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
  return $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

# 1) InvokePattern on button
$btn = Find-ByName "UIA按钮"
if ($btn) {
  try {
    $p = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $p.Invoke()
    Write-Output "InvokePattern: invoked"
  } catch { Write-Output ("InvokePattern err: " + $_.Exception.Message) }
} else { Write-Output "button not found" }

Start-Sleep -Milliseconds 400

# 2) ValuePattern on input
$inp = Find-ByName "UIA输入框"
if ($inp) {
  try {
    $p = $inp.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $p.SetValue("uia-set-value-123")
    Write-Output "ValuePattern.SetValue: done"
  } catch { Write-Output ("ValuePattern err: " + $_.Exception.Message) }
} else { Write-Output "input not found" }

Start-Sleep -Milliseconds 400

# 3) contenteditable: try ValuePattern then SetFocus
$ce = Find-ByName "UIA可编辑区"
if ($ce) {
  try {
    $p = $ce.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $p.SetValue("uia-ce-456")
    Write-Output "contenteditable ValuePattern.SetValue: done"
  } catch { Write-Output ("contenteditable ValuePattern err: " + $_.Exception.Message) }
  try { $ce.SetFocus(); Write-Output "contenteditable SetFocus: done" } catch { Write-Output ("SetFocus err: " + $_.Exception.Message) }
} else { Write-Output "contenteditable not found" }

Write-Output "done - results are POSTed to host 8001 /report"

# 第二轮 UIA 测试：列出按钮/输入控件，试 InvokePattern，并把结果 POST 回 host
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($w in $all) { try { if ($w.Current.Name -like "*UIA-TEST*") { $win = $w; break } } catch {} }
if (-not $win) {
  $p = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*UIA-TEST*" } | Select-Object -First 1
  if ($p) { $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle) }
}
if (-not $win) { Write-Output "window UIA-TEST not found"; exit 1 }

$result = [ordered]@{ buttons = @(); edits = @(); invoked = $false; invoke_er = $null }

$condBtn = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$btns = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condBtn)
$list = @()
foreach ($b in $btns) { $list += $b.Current.Name }
$result.buttons = $list

$condEdit = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
$eds = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condEdit)
$elist = @()
foreach ($e in $eds) { $elist += ($e.Current.Name + "|" + $e.Current.ValuePatternIsSupported) }
$result.edits = $elist

# 找到叫 UIA按钮 / 含“UIA”的按钮就 Invoke
$target = $null
foreach ($b in $btns) { if ($b.Current.Name -like "*UIA*" -or $b.Current.Name -like "*按钮*") { $target = $b; break } }
if ($target) {
  try {
    $ip = $target.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $ip.Invoke()
    $result.invoked = $true
  } catch { $result.invoke_er = $_.Exception.Message }
} else { $result.invoke_er = "no matching button" }

$json = $result | ConvertTo-Json -Depth 4
Write-Output $json
try {
  Invoke-WebRequest -Uri "http://172.21.144.1:8001/report" -Method Post -Body $json -ContentType "application/json" -TimeoutSec 5 | Out-Null
} catch { Write-Output ("post err: " + $_.Exception.Message) }

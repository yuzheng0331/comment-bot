param([string]$ProfileDir = "profile-b")
# XHS login state by UIA: prints LOGGED_IN / NOT_LOGGED_IN / NO_WINDOW
# (keep this file ASCII-only: Chinese literals are built from char codes)
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
try {
  $p = $null
  $all = Get-Process chrome,msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
  foreach ($c in $all) {
    $cl = (Get-CimInstance Win32_Process -Filter "ProcessId=$($c.Id)" -ErrorAction SilentlyContinue).CommandLine
    if ($cl -and $cl -like "*$ProfileDir*") { $p = $c; break }
  }
  if (-not $p) { Write-Output "NO_WINDOW"; exit }
  $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
  $els = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
  $loginText = ([string][char]0x767B) + ([string][char]0x5F55)
  $loginBtn = $false
  foreach ($e in $els) {
    $ct = $e.Current.ControlType
    if ($ct -eq $null) { continue }
    if ($ct.ProgrammaticName -eq 'ControlType.Button' -and $e.Current.Name -eq $loginText) { $loginBtn = $true; break }
  }
  if ($loginBtn) { Write-Output "NOT_LOGGED_IN" } else { Write-Output "LOGGED_IN" }
} catch {
  Write-Output "ERROR"
}

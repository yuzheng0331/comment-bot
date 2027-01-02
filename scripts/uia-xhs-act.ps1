# PC 小红书 web 的 UIA 互动（关注/点赞/收藏）
# 改进：动作后轮询计数最多 6 秒；账本记已做过的动作；每次重新抓树
# 用法： powershell -File scripts\uia-xhs-act.ps1 -Action status|follow|like|collect
param([string]$Action = "status")

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$ledgerPath = "D:\comment-bot\out\uia-ledger.json"

function Get-XhsWindow {
  $proc = Get-Process msedge -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*小红书*" } | Select-Object -First 1
  if (-not $proc) { throw "no Edge xiaohongshu window" }
  return [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
}

function Get-State {
  $win = Get-XhsWindow
  $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
  $collect = $null; $follow = $null; $addr = $null
  foreach ($e in $all) {
    try {
      $cl = $e.Current.ClassName
      if ($cl -eq 'collect-wrapper' -and -not $collect) { $collect = $e }
      if ($cl -match 'follow-button' -and -not $follow) { $follow = $e }
      if ($e.Current.Name -eq '地址和搜索栏' -and -not $addr) { $addr = $e }
    } catch {}
  }
  $like = $null
  if ($collect) {
    $parent = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($collect)
    $c = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetFirstChild($parent)
    while ($c) {
      try { if ($c.Current.ClassName -match 'like-wrapper') { $like = $c } } catch {}
      $c = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetNextSibling($c)
    }
  }
  function CountOf($el) {
    if (-not $el) { return $null }
    $cond = New-Object System.Windows.Automation.PropertyCondition(
      [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
      [System.Windows.Automation.ControlType]::Text)
    $t = $el.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($t) { return $t.Current.Name } else { return $null }
  }
  $url = ""
  if ($addr) {
    try { $url = $addr.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } catch {}
  }
  $noteId = if ($url -match 'explore/([0-9a-f]{16,})') { $Matches[1] } else { "" }
  return [pscustomobject]@{
    Window = $win; Follow = $follow; Like = $like; Collect = $collect
    FollowName = $(if ($follow) { $follow.Current.Name } else { $null })
    LikeCount = (CountOf $like)
    CollectCount = (CountOf $collect)
    Url = $url; NoteId = $noteId
  }
}

function Invoke-El($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }

function Wait-Change([string]$which, [int]$before, [int]$timeoutMs) {
  $deadline = (Get-Date).AddMilliseconds($timeoutMs)
  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 400
    $s = Get-State
    $v = if ($which -eq "like") { [int]$s.LikeCount } else { [int]$s.CollectCount }
    if ($v -ne $before) { return $s }
  }
  return (Get-State)
}

function Load-Ledger {
  if (Test-Path $ledgerPath) { try { return (Get-Content $ledgerPath -Raw -Encoding UTF8 | ConvertFrom-Json) } catch { } }
  return $null
}
function Save-Ledger($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $ledgerPath -Encoding UTF8 }

$s = Get-State
Write-Output ("window: " + $s.Window.Current.Name)
Write-Output ("noteId: " + $s.NoteId)
Write-Output ("follow=" + $s.FollowName + "  like=" + $s.LikeCount + "  collect=" + $s.CollectCount)

if ($Action -eq "status" -or -not $s.NoteId) { exit 0 }

$led = Load-Ledger
$key = $s.NoteId
if (-not $led) { $led = [pscustomobject]@{} }
if (-not ($led.PSObject.Properties.Name -contains $s.NoteId)) {
  $led | Add-Member -NotePropertyName $key -NotePropertyValue ([pscustomobject]@{ follow=$false; like=$false; collect=$false })
}
$entry = $led.$key

if ($Action -eq "follow") {
  if ($s.FollowName -eq '关注') {
    Invoke-El $s.Follow; Start-Sleep -Milliseconds 800
    $s2 = Get-State
    Write-Output ("after: follow=" + $s2.FollowName)
    if ($s2.FollowName -ne '关注') { $entry.follow = $true }
  } else { Write-Output ("skip follow: " + $s.FollowName); $entry.follow = $true }
}

if ($Action -eq "like") {
  if ($entry.like) { Write-Output "skip like (ledger)"; exit 0 }
  $before = [int]$s.LikeCount
  Invoke-El $s.Like
  $s2 = Wait-Change "like" $before 6000
  $after = [int]$s2.LikeCount
  Write-Output ("like count " + $before + " -> " + $after)
  if ($after -gt $before) { $entry.like = $true; Write-Output "like: done" }
  elseif ($after -lt $before) { Write-Output "like: was already liked (toggled off) - restoring"; Invoke-El $s2.Like; Start-Sleep -Milliseconds 1500; $s3 = Get-State; $entry.like = $true; Write-Output ("restored, like=" + $s3.LikeCount) }
  else { Write-Output "like: no change after 6s" }
}

if ($Action -eq "collect") {
  if ($entry.collect) { Write-Output "skip collect (ledger)"; exit 0 }
  $before = [int]$s.CollectCount
  Invoke-El $s.Collect
  $s2 = Wait-Change "collect" $before 6000
  $after = [int]$s2.CollectCount
  Write-Output ("collect count " + $before + " -> " + $after)
  if ($after -gt $before) { $entry.collect = $true; Write-Output "collect: done" }
  elseif ($after -lt $before) { Write-Output "collect: was already collected (toggled off) - restoring"; Invoke-El $s2.Collect; Start-Sleep -Milliseconds 1500; $s3 = Get-State; $entry.collect = $true; Write-Output ("restored, collect=" + $s3.CollectCount) }
  else { Write-Output "collect: no change after 6s" }
}

Save-Ledger $led

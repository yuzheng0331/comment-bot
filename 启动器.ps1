# 评论助手 · 图形启动器
# 用法： powershell -STA -ExecutionPolicy Bypass -File D:\comment-bot\启动器.ps1
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$ROOT = "D:\comment-bot"
Set-Location $ROOT

$form = New-Object System.Windows.Forms.Form
$form.Text = "评论助手 · 抖音 / 小红书"
$form.Size = New-Object System.Drawing.Size(900, 640)
$form.StartPosition = "CenterScreen"
$form.Font = New-Object System.Drawing.Font("Microsoft YaHei", 9)

function New-Label($text, $x, $y) {
  $l = New-Object System.Windows.Forms.Label
  $l.Text = $text; $l.Location = New-Object System.Drawing.Point($x, $y); $l.AutoSize = $true
  $form.Controls.Add($l); return $l
}

# ---- 平台 ----
New-Label "平台" 20 20 | Out-Null
$cbPlatform = New-Object System.Windows.Forms.ComboBox
$cbPlatform.Location = New-Object System.Drawing.Point(20, 42)
$cbPlatform.Size = New-Object System.Drawing.Size(140, 26)
$cbPlatform.DropDownStyle = "DropDownList"
[void]$cbPlatform.Items.AddRange(@("抖音", "小红书"))
$cbPlatform.SelectedIndex = 0
$form.Controls.Add($cbPlatform)

# ---- 模式 ----
New-Label "模式" 180 20 | Out-Null
$cbMode = New-Object System.Windows.Forms.ComboBox
$cbMode.Location = New-Object System.Drawing.Point(180, 42)
$cbMode.Size = New-Object System.Drawing.Size(220, 26)
$cbMode.DropDownStyle = "DropDownList"
[void]$cbMode.Items.AddRange(@("后台 CDP（快，可多开）", "前台 OS 级键鼠（拟人，推荐）"))
$cbMode.SelectedIndex = 1
$form.Controls.Add($cbMode)

# ---- 账号 ----
New-Label "账号（profile 目录）" 420 20 | Out-Null
$cbProfile = New-Object System.Windows.Forms.ComboBox
$cbProfile.Location = New-Object System.Drawing.Point(420, 42)
$cbProfile.Size = New-Object System.Drawing.Size(180, 26)
$cbProfile.DropDownStyle = "DropDownList"
Get-ChildItem $ROOT -Directory -Filter "profile*" | ForEach-Object { [void]$cbProfile.Items.Add($_.Name) }
$idx = $cbProfile.Items.IndexOf("profile-b"); if ($idx -ge 0) { $cbProfile.SelectedIndex = $idx } elseif ($cbProfile.Items.Count) { $cbProfile.SelectedIndex = 0 }
$form.Controls.Add($cbProfile)

# ---- 端口（后台/观察者用） ----
New-Label "端口（后台 CDP 用）" 620 20 | Out-Null
$tbPort = New-Object System.Windows.Forms.TextBox
$tbPort.Location = New-Object System.Drawing.Point(620, 42)
$tbPort.Size = New-Object System.Drawing.Size(100, 26)
$tbPort.Text = "9333"
$form.Controls.Add($tbPort)

# ---- 链接 ----
New-Label "视频 / 笔记链接（短链或完整地址）" 20 80 | Out-Null
$tbUrl = New-Object System.Windows.Forms.TextBox
$tbUrl.Location = New-Object System.Drawing.Point(20, 102)
$tbUrl.Size = New-Object System.Drawing.Size(840, 26)
$form.Controls.Add($tbUrl)

# ---- 文案文件 ----
New-Label "文案文件（jsonl / txt）" 20 140 | Out-Null
$tbFile = New-Object System.Windows.Forms.TextBox
$tbFile.Location = New-Object System.Drawing.Point(20, 162)
$tbFile.Size = New-Object System.Drawing.Size(740, 26)
$btnBrowse = New-Object System.Windows.Forms.Button
$btnBrowse.Text = "浏览..."; $btnBrowse.Location = New-Object System.Drawing.Point(770, 160); $btnBrowse.Size = New-Object System.Drawing.Size(90, 28)
$btnBrowse.Add_Click({
  $dlg = New-Object System.Windows.Forms.OpenFileDialog
  $dlg.InitialDirectory = "$ROOT\out"
  $dlg.Filter = "文本文件 (*.jsonl;*.txt)|*.jsonl;*.txt|所有文件 (*.*)|*.*"
  if ($dlg.ShowDialog() -eq "OK") { $tbFile.Text = $dlg.FileName }
})
$form.Controls.Add($tbFile); $form.Controls.Add($btnBrowse)

# ---- 条数 / 节奏 ----
New-Label "条数（0=全部）" 20 200 | Out-Null
$numCount = New-Object System.Windows.Forms.NumericUpDown
$numCount.Location = New-Object System.Drawing.Point(20, 222)
$numCount.Size = New-Object System.Drawing.Size(100, 26)
$numCount.Maximum = 100000; $numCount.Value = 50
$form.Controls.Add($numCount)

New-Label "前台节奏（毫秒/条）" 180 200 | Out-Null
$numEvery = New-Object System.Windows.Forms.NumericUpDown
$numEvery.Location = New-Object System.Drawing.Point(180, 222)
$numEvery.Size = New-Object System.Drawing.Size(100, 26)
$numEvery.Minimum = 500; $numEvery.Maximum = 600000; $numEvery.Value = 2800; $numEvery.Increment = 200
$form.Controls.Add($numEvery)

New-Label "后台节奏（秒/条）" 320 200 | Out-Null
$numMean = New-Object System.Windows.Forms.NumericUpDown
$numMean.Location = New-Object System.Drawing.Point(320, 222)
$numMean.Size = New-Object System.Drawing.Size(100, 26)
$numMean.Minimum = 1; $numMean.Maximum = 600; $numMean.Value = 10
$form.Controls.Add($numMean)

# ---- 按钮 ----
$btnStart = New-Object System.Windows.Forms.Button
$btnStart.Text = "开始"; $btnStart.Location = New-Object System.Drawing.Point(520, 218); $btnStart.Size = New-Object System.Drawing.Size(100, 32)
$btnStop = New-Object System.Windows.Forms.Button
$btnStop.Text = "停止（F12）"; $btnStop.Location = New-Object System.Drawing.Point(630, 218); $btnStop.Size = New-Object System.Drawing.Size(110, 32)
$btnStop.Enabled = $false
$btnDoc = New-Object System.Windows.Forms.Button
$btnDoc.Text = "交接文档"
$btnDoc.Location = New-Object System.Drawing.Point(750, 218); $btnDoc.Size = New-Object System.Drawing.Size(110, 32)
$btnDoc.Add_Click({ Start-Process notepad.exe -ArgumentList "$ROOT\docs\HANDOVER.md" })
$form.Controls.Add($btnStart); $form.Controls.Add($btnStop); $form.Controls.Add($btnDoc)

# ---- 日志 ----
$tbLog = New-Object System.Windows.Forms.TextBox
$tbLog.Location = New-Object System.Drawing.Point(20, 270)
$tbLog.Size = New-Object System.Drawing.Size(840, 320)
$tbLog.Multiline = $true; $tbLog.ReadOnly = $true; $tbLog.ScrollBars = "Vertical"
$tbLog.Font = New-Object System.Drawing.Font("Consolas", 9)
$form.Controls.Add($tbLog)

$script:proc = $null
$script:logPath = "$ROOT\out\launcher.log"

function Add-Log($s) {
  $tbLog.AppendText("$s`r`n")
}

function Update-Log {
  if ($script:logPath -and (Test-Path $script:logPath)) {
    try {
      $tail = Get-Content $script:logPath -Encoding UTF8 -Tail 30 -ErrorAction SilentlyContinue
      if ($tail) { $tbLog.Text = ($tail -join "`r`n") }
      $tbLog.SelectionStart = $tbLog.TextLength
      $tbLog.ScrollToCaret()
    } catch {}
  }
}

$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 1500
$timer.Add_Tick({ Update-Log })
$timer.Start()

$btnStart.Add_Click({
  if ($script:proc -and -not $script:proc.HasExited) { Add-Log "已在运行中"; return }
  $platform = if ($cbPlatform.SelectedIndex -eq 0) { "douyin" } else { "xhs" }
  $front = ($cbMode.SelectedIndex -eq 1)
  $profile = $cbProfile.SelectedItem
  $url = $tbUrl.Text.Trim()
  $file = $tbFile.Text.Trim()
  $count = [int]$numCount.Value
  $port = $tbPort.Text.Trim()
  if (-not $url -and $front) { } elseif (-not $url) { Add-Log "请先填视频链接"; return }
  if (-not $file) { Add-Log "请先选文案文件"; return }

  Remove-Item "$ROOT\out\os-stop.txt" -ErrorAction SilentlyContinue
  $script:logPath = "$ROOT\out\launcher.log"
  if (Test-Path $script:logPath) { Remove-Item $script:logPath -ErrorAction SilentlyContinue }

  if ($front) {
    if ($platform -eq "xhs") {
      $inner = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$ROOT\src\os-driver.ps1`" -Coords `"$ROOT\out\os-coords.json`" -File `"$file`""
      Add-Log "小红书前台模式需要先校准坐标： powershell -File src\os-driver.ps1 -Calibrate"
    } else {
      $inner = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$ROOT\src\os-send-dy.ps1`" -ProfileDir $profile -File `"$file`" -EveryMs $([int]$numEvery.Value) -VerifyEvery 0"
      if ($count -gt 0) { $inner += " -Limit $count" }
      Add-Log "启动：前台 OS 级 · $profile"
      Add-Log "（这个 profile 的 Chrome 窗口要在最前面，并已打开评论区）"
    }
  } else {
    $inner = "node src\send.js --platform $platform --url `"$url`" --port $port --profile `"$ROOT\$profile`" --file `"$file`" --type-mode keys --burst on --mean-sec $([int]$numMean.Value) --send"
    if ($count -gt 0) { $inner += " --limit $count" }
    Add-Log "启动：后台 CDP · $profile · 端口 $port"
  }

  $cmd = "Set-Location '$ROOT'; & " + $inner + " *> '$script:logPath'"
  $script:proc = Start-Process powershell -ArgumentList @("-NoProfile","-ExecutionPolicy","Bypass","-Command",$cmd) -PassThru -WindowStyle Minimized
  $btnStart.Enabled = $false
  $btnStop.Enabled = $true
})

$btnStop.Add_Click({
  New-Item -ItemType File -Path "$ROOT\out\os-stop.txt" -Force | Out-Null
  if ($script:proc -and -not $script:proc.HasExited) {
    try { $script:proc.Kill() } catch {}
  }
  Add-Log "已停止（也按了 F12 的话效果相同）"
  $btnStart.Enabled = $true
  $btnStop.Enabled = $false
})

$form.Add_FormClosing({
  if ($script:proc -and -not $script:proc.HasExited) {
    New-Item -ItemType File -Path "$ROOT\out\os-stop.txt" -Force | Out-Null
    try { $script:proc.Kill() } catch {}
  }
})

Add-Log "评论助手就绪。步骤：选平台/模式/账号 → 粘链接 → 选文案文件 → 填条数 → 开始。"
Add-Log "前台 OS 模式前请确认：该 profile 的 Chrome 窗口已打开、已点开评论面板、窗口在最前面。"
Add-Log "更多说明：docs\HANDOVER.md"

[void]$form.ShowDialog()

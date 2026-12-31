# 小红书多 profile 管理（同机多账号实验）
#
#   powershell -File src\xhs-profile.ps1 -Count 8       # 启动 profile-xhs-01..08（9401..9408）
#   powershell -File src\xhs-profile.ps1 -Start 3       # 只启第 3 个
#   powershell -File src\xhs-profile.ps1 -List          # 看哪些在跑
#   powershell -File src\xhs-profile.ps1 -Stop 3        # 关掉第 3 个
#
# 每个 profile 是独立的 Chrome 用户目录（独立 cookie / 登录态），
# 端口 = 9400 + n，目录 = D:\comment-bot\profile-xhs-NN

param(
  [int]$Count = 0,
  [int]$Start = 0,
  [int]$Stop = 0,
  [switch]$List
)

$Chrome = "C:\Program Files\Google\Chrome\Application\chrome.exe"
$Root = "D:\comment-bot"

function PortUp([int]$port) {
  try {
    $r = Invoke-WebRequest -Uri "http://127.0.0.1:$port/json/version" -TimeoutSec 2 -UseBasicParsing
    return $r.StatusCode -eq 200
  } catch { return $false }
}

function Start-One([int]$n) {
  $name = "profile-xhs-{0:d2}" -f $n
  $dir = Join-Path $Root $name
  $port = 9400 + $n
  if (PortUp $port) { Write-Host "[$name] 已在运行（端口 $port）"; return }
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $args = "--user-data-dir=`"$dir`" --remote-debugging-port=$port --no-first-run --no-default-browser-check https://www.xiaohongshu.com/explore"
  $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "`"$Chrome`" $args" }
  if ($r.ReturnValue -eq 0) {
    Write-Host "[$name] 启动中 pid=$($r.ProcessId) 端口 $port"
  } else {
    Write-Host "[$name] 启动失败 returnValue=$($r.ReturnValue)"
  }
}

if ($List) {
  Get-ChildItem $Root -Directory -Filter "profile-xhs-*" | Sort-Object Name | ForEach-Object {
    $n = [int]($_.Name -replace "profile-xhs-", "")
    $port = 9400 + $n
    Write-Host ("{0}  端口 {1}  {2}" -f $_.Name, $port, $(if (PortUp $port) { "运行中" } else { "未运行" }))
  }
  exit 0
}

if ($Stop -gt 0) {
  $name = "profile-xhs-{0:d2}" -f $Stop
  Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" |
    Where-Object { $_.CommandLine -like "*--user-data-dir=*$name*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  Write-Host "[$name] 已停止"
  exit 0
}

if ($Start -gt 0) { Start-One $Start; exit 0 }

if ($Count -gt 0) {
  for ($i = 1; $i -le $Count; $i++) { Start-One $i }
  Write-Host "已发起 $Count 个，等 14 秒后可以跑 -List 或 status"
  exit 0
}

Write-Host "用法：-Count N（启 N 个）/ -Start N / -Stop N / -List"

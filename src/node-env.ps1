# Node.js 环境检查 / 便携安装（不需要管理员权限）
# 用法：
#   powershell -File src\node-env.ps1              # 只检查，打印路径
#   powershell -File src\node-env.ps1 -Install     # 没装就下载便携版到 tools\node
param([switch]$Install)

$ErrorActionPreference = "Stop"
$ROOT = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $ROOT "tools"
$nodeDir = Join-Path $tools "node"

function Find-Node {
  # 1) tools\node 下（便携版，优先）
  if (Test-Path $nodeDir) {
    $exe = Get-ChildItem $nodeDir -Recurse -Filter "node.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($exe) { return $exe.FullName }
  }
  # 2) PATH 里
  $cmd = Get-Command node -ErrorAction SilentlyContinue
  if ($cmd) { return $cmd.Source }
  # 3) 常见安装位置
  foreach ($p in @("C:\Program Files\nodejs\node.exe", "$env:LOCALAPPDATA\Programs\nodejs\node.exe")) {
    if (Test-Path $p) { return $p }
  }
  return $null
}

$found = Find-Node
if ($found) {
  $ver = & $found --version 2>$null
  Write-Host "NODE_FOUND $found $ver"
  exit 0
}

if (-not $Install) {
  Write-Host "NODE_MISSING"
  exit 1
}

Write-Host "未找到 Node.js，开始下载便携版…（约 30MB，需联网）"
New-Item -ItemType Directory -Force -Path $tools | Out-Null

# 取 LTS 版本号
$index = Invoke-RestMethod -Uri "https://nodejs.org/dist/index.json" -UseBasicParsing -TimeoutSec 60
$lts = $index | Where-Object { $_.lts -and $_.files -contains "win-x64-zip" } | Select-Object -First 1
if (-not $lts) { Write-Host "取版本列表失败"; exit 2 }

$ver = $lts.version
$zip = "node-$ver-win-x64.zip"
$url = "https://nodejs.org/dist/$ver/$zip"
Write-Host "下载 $url"

$zipPath = Join-Path $tools $zip
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -Uri $url -OutFile $zipPath -UseBasicParsing -TimeoutSec 600

Write-Host "解压到 $nodeDir"
if (Test-Path $nodeDir) { Remove-Item -Recurse -Force $nodeDir }
Expand-Archive -Path $zipPath -DestinationPath $nodeDir -Force
Remove-Item $zipPath -Force -ErrorAction SilentlyContinue

$exe = Get-ChildItem $nodeDir -Recurse -Filter "node.exe" | Select-Object -First 1
if (-not $exe) { Write-Host "解压后没找到 node.exe"; exit 3 }
$v = & $exe.FullName --version
Write-Host "NODE_INSTALLED $($exe.FullName) $v"

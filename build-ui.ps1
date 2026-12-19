# 重新编译界面 exe（改了 src\ui\MainForm2.cs 之后跑这个）
# 说明：用 .NET Framework 自带的 csc.exe，不需要装任何 SDK
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { Write-Host "找不到 csc.exe"; exit 1 }

Push-Location $root
& $csc /target:winexe /win32icon:"$root\src\ui\app.ico" /out:"$root\启动器.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /nologo src\ui\MainForm2.cs
$code = $LASTEXITCODE
Pop-Location
if ($code -eq 0) { Write-Host "已生成 $root\启动器.exe" } else { Write-Host "编译失败，退出码 $code" }

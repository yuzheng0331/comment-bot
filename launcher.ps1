# 评论助手 · 图形启动器（免 exe 版）
# 智能应用控制（Smart App Control）开着、下载的 exe 会被拦时用这个。
# 用法：双击 启动器.cmd，或  powershell -STA -ExecutionPolicy Bypass -File 启动器.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$env:COMMENT_BOT_ROOT = $root

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$srcPath = Join-Path $root 'src\ui\MainForm2.cs'
if (-not (Test-Path $srcPath)) { throw "找不到 $srcPath" }
$src = [IO.File]::ReadAllText($srcPath, [Text.Encoding]::UTF8)

# 在内存里编译同一份界面 C#（不产出 exe，不经过 SAC 的二进制拦截）
if (-not ('CommentBotUI.MainForm' -as [type])) {
  Add-Type -TypeDefinition $src -Language CSharp -ReferencedAssemblies System.Windows.Forms, System.Drawing, System
}

$m = [CommentBotUI.MainForm].GetMethod('Main', [Reflection.BindingFlags]'NonPublic,Static')
if ($null -eq $m) { throw 'Main not found' }
$m.Invoke($null, @())

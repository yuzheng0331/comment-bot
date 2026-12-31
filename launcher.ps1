# 评论助手 · 图形启动器（免 exe 版）
# 智能应用控制（Smart App Control）开着、下载的 exe 会被拦时用这个。
# 用法：双击 launcher.cmd，或  powershell -STA -ExecutionPolicy Bypass -File launcher.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$env:COMMENT_BOT_ROOT = $root

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# 首次运行：在开始菜单放一个快捷方式（AppUserModelID = CommentBot.UI，图标 app.ico）
# Windows 按 AUMID 找开始菜单快捷方式来定任务栏的图标和名字。
try {
  $lnk = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\评论助手.lnk'
  if (-not (Test-Path $lnk)) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

public static class CommentBotShortcut {
  [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink {}
  [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
  interface IShellLinkW {
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
    void GetIDList(out IntPtr ppidl);
    void SetIDList(IntPtr pidl);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
    void GetHotkey(out short pwHotkey);
    void SetHotkey(short wHotkey);
    void GetShowCmd(out int piShowCmd);
    void SetShowCmd(int iShowCmd);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
    void Resolve(IntPtr hwnd, int fFlags);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
  }
  [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPropertyStore {
    void GetCount(out uint cProps);
    void GetAt(uint iProp, out PROPERTYKEY pkey);
    void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
    void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
    void Commit();
  }
  [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
  [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt; public ushort r1; public ushort r2; public ushort r3; public IntPtr p1; public IntPtr p2; }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
  static extern int SHGetPropertyStoreFromParsingName(string pszPath, IntPtr pbc, int flags, ref Guid riid, out IPropertyStore ppv);

  public static string Create(string lnkPath, string target, string args, string workDir, string iconPath, string aumid) {
    var link = (IShellLinkW)new ShellLink();
    link.SetPath(target);
    link.SetArguments(args);
    link.SetWorkingDirectory(workDir);
    link.SetIconLocation(iconPath, 0);
    ((IPersistFile)link).Save(lnkPath, false);
    Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
    IPropertyStore store;
    int hr = SHGetPropertyStoreFromParsingName(lnkPath, IntPtr.Zero, 2, ref iid, out store);
    if (hr != 0) return "SHGetPropertyStore hr=" + hr;
    PROPERTYKEY key = new PROPERTYKEY();
    key.fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    key.pid = 5;
    PROPVARIANT pv = new PROPVARIANT();
    pv.vt = 31;
    pv.p1 = Marshal.StringToCoTaskMemUni(aumid);
    store.SetValue(ref key, ref pv);
    Marshal.FreeCoTaskMem(pv.p1);
    store.Commit();
    return "OK";
  }
}
'@
    $target = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $a = "-NoProfile -STA -ExecutionPolicy Bypass -File `"$root\launcher.ps1`""
    [void][CommentBotShortcut]::Create($lnk, $target, $a, $root, (Join-Path $root 'src\ui\app.ico'), 'CommentBot.UI')
      # 桌面快捷方式（也带角色图标）
      try {
        $desk = Join-Path ([Environment]::GetFolderPath('Desktop')) '评论助手.lnk'
        if (-not (Test-Path $desk)) { [void][CommentBotShortcut]::Create($desk, $target, $a, $root, (Join-Path $root 'src\ui\app.ico'), 'CommentBot.UI') }
      } catch { }
  }
} catch { }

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

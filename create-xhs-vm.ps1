# Create a Hyper-V VM for the Xiaohongshu browser work, all files on D:.
# Run as Administrator:  powershell -ExecutionPolicy Bypass -File D:\comment-bot\create-xhs-vm.ps1

$ErrorActionPreference = "Stop"
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  Write-Host "Need Administrator. Right-click PowerShell -> Run as administrator, then rerun."
  exit 1
}

$vmName = "XHS-Win11"
$base   = "D:\Hyper-V\VMs\$vmName"
$vhdx   = "$base\disk.vhdx"
$iso    = "D:\iso\Windows11_zh-cn.iso"

if (-not (Test-Path $iso)) { throw "ISO not found: $iso" }
if (Get-VM -Name $vmName -ErrorAction SilentlyContinue) { throw "VM $vmName already exists" }

New-Item -ItemType Directory -Force -Path $base | Out-Null

# 80 GB dynamic disk (Win11 needs >= 64 GB)
New-VM -Name $vmName -MemoryStartupBytes 6GB -NewVHDPath $vhdx -NewVHDSizeBytes 80GB -Generation 2 -Path $base | Out-Null
Set-VM -Name $vmName -StaticMemory -ProcessorCount 2

# second-gen UEFI + vTPM (Win11 checks)
Set-VMKeyProtector -VMName $vmName -NewLocalKeyProtector
Enable-VMTPM -VMName $vmName
Set-VM -Name $vmName -EnableSecureBoot On

# attach ISO and boot from it
Add-VMDvdDrive -VMName $vmName -Path $iso
$dvd = Get-VMDvdDrive -VMName $vmName
Set-VMFirmware -VMName $vmName -FirstBootDevice $dvd

# network
Get-VMSwitch | Select-Object Name, SwitchType | Format-Table -AutoSize
$sw = (Get-VMSwitch | Where-Object { $_.SwitchType -eq "Internal" -or $_.Name -eq "Default Switch" } | Select-Object -First 1)
if ($sw) { Connect-VMNetworkAdapter -VMName $vmName -SwitchName $sw.Name; Write-Host "network: $($sw.Name)" }
else { Write-Host "no usable VM switch found - create one in Hyper-V Manager" }

Write-Host "VM created: $vmName"
Write-Host "Start:   Start-VM -Name $vmName"
Write-Host "Console: vmconnect localhost $vmName"

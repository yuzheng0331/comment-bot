$vm = "XHS-Win11"
$iso = "D:\iso\Windows11_zh-cn.iso"
Start-Transcript -Path "D:\comment-bot\out\vm-fix.log" -Force
try {
  $dvd = Get-VMDvdDrive -VMName $vm -ErrorAction SilentlyContinue
  Write-Host ("dvd before: " + ($dvd | ForEach-Object { $_.Path }) -join ",")
  if ($dvd) {
    Set-VMDvdDrive -VMName $vm -Path $iso -ErrorAction Stop
  } else {
    Add-VMDvdDrive -VMName $vm -Path $iso -ErrorAction Stop
  }
  $dvd = Get-VMDvdDrive -VMName $vm
  Write-Host ("dvd now: " + $dvd.Path)

  # clear and rebuild boot order: DVD first, then disk, then network
  $disk = Get-VMHardDiskDrive -VMName $vm
  $net  = Get-VMNetworkAdapter -VMName $vm | Select-Object -First 1
  $order = @($dvd, $disk) + @($net | Where-Object { $_ })
  Set-VMFirmware -VMName $vm -BootOrder $order -ErrorAction Stop
  # DVD 开机已插入：确保它作为第一启动
  Set-VMFirmware -VMName $vm -FirstBootDevice $dvd -ErrorAction Stop

  $fw = Get-VMFirmware -VMName $vm
  Write-Host "boot order:"
  $fw.BootOrder | ForEach-Object { Write-Host ("  " + $_.BootType + "  " + $_.Device) }
  Write-Host ("secureboot: " + $fw.SecureBoot)

  if ((Get-VM -Name $vm).State -eq "Running") { Stop-VM -Name $vm -Force -ErrorAction Stop; Start-Sleep -Seconds 3 }
  Start-VM -Name $vm -ErrorAction Stop
  Write-Host ("state: " + (Get-VM -Name $vm).State)
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

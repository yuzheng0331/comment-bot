$vm = "XHS-Win11"
Start-Transcript -Path "D:\comment-bot\out\vm-sb.log" -Force
try {
  if ((Get-VM -Name $vm).State -eq "Running") { Stop-VM -Name $vm -Force -ErrorAction Stop; Start-Sleep -Seconds 3 }
  Set-VMFirmware -VMName $vm -EnableSecureBoot Off -ErrorAction Stop
  $fw = Get-VMFirmware -VMName $vm
  Write-Host ("secureboot: " + $fw.SecureBoot)
  Start-VM -Name $vm -ErrorAction Stop
  Write-Host ("state: " + (Get-VM -Name $vm).State)
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript
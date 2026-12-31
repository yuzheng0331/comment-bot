$vm = "XHS-Win11"
Start-Transcript -Path "D:\comment-bot\out\vm-net.log" -Force
try {
  Get-VMSwitch | Format-Table Name, SwitchType -AutoSize | Out-String | Write-Host
  $sw = Get-VMSwitch | Where-Object { $_.SwitchType -eq "Internal" -or $_.Name -like "Default*" } | Select-Object -First 1
  if (-not $sw) { $sw = Get-VMSwitch | Select-Object -First 1 }
  if (-not $sw) { throw "no virtual switch" }
  $nic = Get-VMNetworkAdapter -VMName $vm | Select-Object -First 1
  Connect-VMNetworkAdapter -VMName $vm -SwitchName $sw.Name -ErrorAction Stop
  Write-Host ("connected to: " + $sw.Name)
  Get-VMNetworkAdapter -VMName $vm | Select-Object Name, SwitchName, Status | Format-Table -AutoSize | Out-String | Write-Host
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

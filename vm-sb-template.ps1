$vm = "XHS-Win11"
Start-Transcript -Path "D:\comment-bot\out\vm-sb2.log" -Force
try {
  if ((Get-VM -Name $vm).State -eq "Running") { Stop-VM -Name $vm -Force -ErrorAction Stop; Start-Sleep -Seconds 3 }
  $templates = Get-VMFirmware -VMName $vm | Select-Object -ExpandProperty SecureBootTemplateId
  Write-Host "current template id: $templates"
  Set-VMFirmware -VMName $vm -EnableSecureBoot On -SecureBootTemplate "Microsoft UEFI Certificate Authority" -ErrorAction Stop
  $fw = Get-VMFirmware -VMName $vm
  Write-Host ("secureboot: " + $fw.SecureBoot + "  template: " + $fw.SecureBootTemplate)
  Start-VM -Name $vm -ErrorAction Stop
  Write-Host ("state: " + (Get-VM -Name $vm).State)
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

$vm = "XHS-Win11"
Start-Transcript -Path "D:\comment-bot\out\vm-copy3.log" -Force
try {
  $all = Get-VMIntegrationService -VMName $vm
  $all | Select-Object Name, Enabled, PrimaryStatusDescription | Format-Table -AutoSize | Out-String | Write-Host
  $svc = $all | Where-Object { $_.Name -match "来宾|Guest" }
  if ($svc) {
    foreach ($s in $svc) { Write-Host ("candidate: " + $s.Name + " enabled=" + $s.Enabled) }
    $target = $svc | Where-Object { $_.Name -match "来宾|Guest" }
    if (-not $target.Enabled) { Enable-VMIntegrationService -VMName $vm -Name $target.Name -ErrorAction Stop }
    Write-Host ("enabled: " + $target.Name)
  } else { Write-Host "no guest-like service found" }

  Copy-VMFile -VMName $vm -SourcePath "D:\comment-bot\src\os-driver.ps1" -DestinationPath "C:\xhs\os-driver.ps1" -CreateFullPath -FileSource Host -ErrorAction Stop
  Write-Host "copied os-driver"
  Copy-VMFile -VMName $vm -SourcePath "D:\comment-bot\out\manual90-zw.txt" -DestinationPath "C:\xhs\manual90-zw.txt" -CreateFullPath -FileSource Host -ErrorAction Stop
  Write-Host "copied txt"
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

Start-Transcript -Path "D:\comment-bot\out\fw-share.log" -Force
try {
  $r = Get-NetFirewallRule -DisplayName "xhs-vm-share-8000" -ErrorAction SilentlyContinue
  if (-not $r) {
    New-NetFirewallRule -DisplayName "xhs-vm-share-8000" -Direction Inbound -Protocol TCP -LocalPort 8000 -Action Allow -Profile Any | Out-Null
    Write-Host "rule added"
  } else { Write-Host "rule exists" }
  Get-NetFirewallRule -DisplayName "xhs-vm-share-8000" | Select-Object DisplayName, Enabled, Direction, Action | Format-Table -AutoSize | Out-String | Write-Host
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

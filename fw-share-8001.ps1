$r = Get-NetFirewallRule -DisplayName "xhs-vm-share-8001" -ErrorAction SilentlyContinue
if (-not $r) {
  New-NetFirewallRule -DisplayName "xhs-vm-share-8001" -Direction Inbound -Protocol TCP -LocalPort 8001 -Action Allow -Profile Any | Out-Null
  Write-Host "rule 8001 added"
} else { Write-Host "rule 8001 exists" }

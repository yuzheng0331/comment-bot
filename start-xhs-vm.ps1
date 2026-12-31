$vm = "XHS-Win11"
Start-Transcript -Path "D:\comment-bot\out\vm-start.log" -Force
try {
  $os = Get-CimInstance Win32_OperatingSystem
  Write-Host ("free GB: " + [math]::Round($os.FreePhysicalMemory/1MB,1))
  Set-VM -Name $vm -MemoryStartupBytes 4GB -StaticMemory -ErrorAction Stop
  $v = Get-VM -Name $vm -ErrorAction Stop
  if ($v.State -ne "Running") { Start-VM -Name $vm -ErrorAction Stop }
  Start-Sleep -Seconds 3
  $v = Get-VM -Name $vm
  Write-Host "state: $($v.State)"
  Start-Process vmconnect.exe -ArgumentList "localhost", $vm
  Write-Host "vmconnect opened"
} catch {
  Write-Host "ERROR: $($_.Exception.Message)"
}
Stop-Transcript

param(
  [string]$Url = "https://xhslink.cn/o/4CvrYjaxmwW",
  [string]$File = "out\comments-20261206-020934.jsonl",
  [int]$Chunk = 25,
  [int]$MaxRounds = 12,
  [int]$Port = 9334
)

for ($i = 1; $i -le $MaxRounds; $i++) {
  Write-Output "=== round $i ==="
  $out = node src\send.js --platform xhs --cdp "http://127.0.0.1:$Port" --url $Url --file $File --limit $Chunk --mean-sec 30 --long-sec 60 --send 2>&1
  $out | Select-Object -Last 2
  $submitted = @($out | Select-String 'submitted|已提交').Count
  Write-Output "round $i submitted: $submitted"

  $dry = node src\send.js --platform xhs --cdp "http://127.0.0.1:$Port" --url $Url --file $File --dry-run 2>&1
  $line = ($dry | Select-String '将发') | Select-Object -First 1
  Write-Output ("left: " + $line)
  if ($line -match '将发 0') { Write-Output 'all done'; break }
  Start-Sleep -Seconds 5
}

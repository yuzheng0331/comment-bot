@echo off
cd /d D:\comment-bot
echo === Step 1: calibrate (open the note in Edge, comments visible) ===
powershell -NoProfile -ExecutionPolicy Bypass -File src\os-driver.ps1 -Calibrate -Coords out\os-coords-xhsbot.json
echo === Step 2: send 3 test comments ===
powershell -NoProfile -ExecutionPolicy Bypass -File src\os-driver.ps1 -Coords out\os-coords-xhsbot.json -WindowMatch "Edge" -File out\manual90-zw.txt -Limit 3 -TotalSec 15
pause
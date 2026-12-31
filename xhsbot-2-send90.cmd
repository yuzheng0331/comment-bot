@echo off
cd /d D:\comment-bot
echo === send 90 comments (approx 6 min) ===
powershell -NoProfile -ExecutionPolicy Bypass -File src\os-driver.ps1 -Coords out\os-coords-xhsbot.json -WindowMatch "Edge" -File out\manual90-zw.txt -TotalSec 360
pause
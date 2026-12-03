@echo off
chcp 65001 >nul
cd /d "%~dp0brain"
echo Starting FarmGuard Stardew AI Companion Brain (port 8765)...
echo Keep this window open, then launch Stardew Valley via SMAPI!
echo.
python server.py
pause

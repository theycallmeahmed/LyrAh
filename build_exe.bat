@echo off
REM Build LyrAh.exe (one folder, no console window).
REM Put this file next to LyrAh.py and double-click it.
cd /d %~dp0
python -m pip install --upgrade pyinstaller pillow
python -m PyInstaller --noconfirm --clean --windowed --name LyrAh LyrAh.py
echo.
echo Done. Your app is at:  dist\LyrAh\LyrAh.exe
echo Keep the whole dist\LyrAh folder together - the .exe lives in it.
pause

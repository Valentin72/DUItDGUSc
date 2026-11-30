@echo off
cd /d "%~dp0"
start "DUItDGUSc Modbus Sim" cmd /c run_sim.bat
timeout /t 2 /nobreak >nul
start "DUItDGUSc Studio" cmd /c run_ui.bat
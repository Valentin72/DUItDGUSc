@echo off
cd /d "%~dp0"
start "UISeeker Sim" cmd /c run_sim.bat
timeout /t 2 /nobreak >nul
start "UISeeker UI" cmd /c run_ui.bat

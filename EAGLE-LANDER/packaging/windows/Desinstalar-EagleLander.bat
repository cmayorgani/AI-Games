@echo off
title Desinstalar Eagle Lander v1.0.0
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-windows.ps1" -Uninstall
pause

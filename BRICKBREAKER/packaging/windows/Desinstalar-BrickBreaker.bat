@echo off
title Desinstalar BrickBreaker v1.0.0
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-windows.ps1" -Uninstall
pause

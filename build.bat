@echo off
title Re:Zero Authorities - build
rem Double-click me. Builds the DLL against your RimWorld install and copies the mod into RimWorld\Mods.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
echo.
pause

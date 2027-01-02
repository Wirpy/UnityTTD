@echo off
rem Times the game with 1,000, 5,000 and 10,000 vehicles. See docs\SELFTEST.md.
powershell -ExecutionPolicy Bypass -File "%~dp0selftest.ps1" -Only vehicles
pause

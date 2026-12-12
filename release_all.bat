@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release_all.ps1" %*
exit /b %errorlevel%

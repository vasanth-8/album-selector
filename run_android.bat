@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run_android.ps1" %*
exit /b %errorlevel%

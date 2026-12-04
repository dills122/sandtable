@echo off
setlocal
cd /d "%~dp0app" || exit /b 1
set DOTNET_ENVIRONMENT=Development
set ASPNETCORE_ENVIRONMENT=Development
set DOTNET_CLI_TELEMETRY_OPTOUT=1
set SANDTABLE_PREVIEW_BROWSER=1
Cna.OrleansHost.exe --play
if errorlevel 1 pause

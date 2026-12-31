@echo off
setlocal
cd /d "%~dp0"
set "ENGINE=%~dp0..\..\GameTools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64"
if not exist "%ENGINE%.exe" (
    echo Missing engine: "%ENGINE%.exe"
    exit /b 1
)
if exist "%~dp0.gpt-test\dotnet10\dotnet.exe" (
    set "DOTNET_ROOT=%~dp0.gpt-test\dotnet10"
    set "DOTNET_ROOT_X64=%~dp0.gpt-test\dotnet10"
    set "PATH=%~dp0.gpt-test\dotnet10;%PATH%"
)
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
if /i "%~1"=="test" goto build
if /i "%~1"=="build" goto build
if /i "%~1"=="play" goto build
start "" "%ENGINE%.exe" --editor --path "%CD%"
exit /b %errorlevel%
:build
dotnet build Test.csproj -p:NuGetAudit=false -p:UseSharedCompilation=false
if errorlevel 1 exit /b 1
if /i "%~1"=="build" exit /b 0
if /i "%~1"=="test" (
    "%ENGINE%_console.exe" --headless --path "%CD%" res://Chapter/Crossing.tscn -- crossing-test
) else (
    start "" "%ENGINE%.exe" --path "%CD%"
)
exit /b %errorlevel%

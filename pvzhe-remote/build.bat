@echo off
rem Build helper: keeps artifacts on an ASCII-only path.
rem Usage: build.bat [debug^|release]
setlocal

if "%CARGO_TARGET_DIR%"=="" set "CARGO_TARGET_DIR=D:\rsbuild\pvzhe-remote-oss"

set "PROFILE=%~1"
if "%PROFILE%"=="" set "PROFILE=release"

cd /d "%~dp0"
cargo build --%PROFILE%
if errorlevel 1 exit /b 1

echo.
echo output: %CARGO_TARGET_DIR%\%PROFILE%\pvzhe-remote.exe

@echo off
rem ---------------------------------------------------------------
rem  Build the C++/ImGui modifier with the MinGW-w64 toolchain.
rem  NOTE: MinGW's linker cannot open paths containing non-ASCII
rem        characters, so all objects/exe live under D:\cppbuild.
rem  Usage:  build.bat
rem ---------------------------------------------------------------
setlocal
set "MINGW=D:\mingw64\bin"
if not exist "%MINGW%\x86_64-w64-mingw32-g++.exe" (
  echo [ERROR] MinGW not found at %MINGW%
  exit /b 1
)
set "PATH=%MINGW%;%PATH%"
set "ROOT=%~dp0"
set "OUT=D:\cppbuild\pvzhe-imgui"
if not exist "%OUT%\obj" mkdir "%OUT%\obj"

set "CXX=x86_64-w64-mingw32-g++"
set "FLAGS=-std=c++17 -O2 -municode -DUNICODE -D_UNICODE -DWIN32_LEAN_AND_MEAN -DNOMINMAX -I%ROOT%third_party\imgui -I%ROOT%third_party\imgui\backends -I%ROOT%src"

echo [1/3] compiling imgui...
if not exist "%OUT%\obj\imgui.o"            %CXX% %FLAGS% -c "%ROOT%third_party\imgui\imgui.cpp"        -o "%OUT%\obj\imgui.o"        || goto :err
if not exist "%OUT%\obj\imgui_draw.o"       %CXX% %FLAGS% -c "%ROOT%third_party\imgui\imgui_draw.cpp"   -o "%OUT%\obj\imgui_draw.o"   || goto :err
if not exist "%OUT%\obj\imgui_tables.o"     %CXX% %FLAGS% -c "%ROOT%third_party\imgui\imgui_tables.cpp" -o "%OUT%\obj\imgui_tables.o" || goto :err
if not exist "%OUT%\obj\imgui_widgets.o"    %CXX% %FLAGS% -c "%ROOT%third_party\imgui\imgui_widgets.cpp" -o "%OUT%\obj\imgui_widgets.o" || goto :err
if not exist "%OUT%\obj\imgui_impl_win32.o" %CXX% %FLAGS% -c "%ROOT%third_party\imgui\backends\imgui_impl_win32.cpp" -o "%OUT%\obj\imgui_impl_win32.o" || goto :err
if not exist "%OUT%\obj\imgui_impl_dx11.o"  %CXX% %FLAGS% -c "%ROOT%third_party\imgui\backends\imgui_impl_dx11.cpp"  -o "%OUT%\obj\imgui_impl_dx11.o"  || goto :err

echo [2/3] compiling app...
%CXX% %FLAGS% -c "%ROOT%src\main.cpp" -o "%OUT%\obj\main.o" || goto :err

rem icon (optional) — 本机 windres 只有 windres.exe，没有带前缀的别名
set "RES="
if exist "%ROOT%icon.ico" (
  copy /y "%ROOT%icon.ico" "%OUT%\icon.ico" >nul
  if exist "%ROOT%app.rc" (
    copy /y "%ROOT%app.rc" "%OUT%\app.rc" >nul
    windres -O coff -i "%OUT%\app.rc" -o "%OUT%\obj\app_rc.o" && set "RES=%OUT%\obj\app_rc.o"
  )
)

echo [3/3] linking...
%CXX% -municode -mwindows -o "%OUT%\pvzhe-imgui.exe" ^
  "%OUT%\obj\main.o" "%OUT%\obj\imgui.o" "%OUT%\obj\imgui_draw.o" ^
  "%OUT%\obj\imgui_tables.o" "%OUT%\obj\imgui_widgets.o" ^
  "%OUT%\obj\imgui_impl_win32.o" "%OUT%\obj\imgui_impl_dx11.o" %RES% ^
  -static -static-libgcc -static-libstdc++ ^
  -ld3d11 -ldxgi -ld3dcompiler -ldwmapi -lcomdlg32 -lole32 -luuid ^
  -lws2_32 -lgdi32 -limm32 -lshell32 -luser32 -ladvapi32 -lshlwapi || goto :err

echo [OK] %OUT%\pvzhe-imgui.exe
exit /b 0

:err
echo [FAILED] build error
exit /b 1

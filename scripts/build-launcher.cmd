@echo off
setlocal
cd /d "%~dp0.." || exit /b 1
set "output=%~1"
set "version=%~2"
set "obj=%output%\..\launcher-obj"
if not exist "%obj%" mkdir "%obj%" || exit /b 1
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%vswhere%" exit /b 1
set "vs="
for /f "usebackq delims=" %%i in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
if not defined vs exit /b 1
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
> "%obj%\version.h" echo #define SNIP_VERSION_NUM %version:.=,%,0
>>"%obj%\version.h" echo #define SNIP_VERSION_STR "%version%\0"
rc.exe /nologo /i "%obj%" /fo "%obj%\launcher.res" src\SnipLite.Launcher\launcher.rc || exit /b 1
cl.exe /nologo /utf-8 /W4 /WX /std:c++17 /MT /O2 /guard:cf /EHsc /Fo:"%obj%\launcher.obj" ^
  src\SnipLite.Launcher\launcher.cpp "%obj%\launcher.res" user32.lib /link /OUT:"%output%\SnipLite.exe" ^
  /SUBSYSTEM:WINDOWS /CETCOMPAT /guard:cf /DYNAMICBASE /NXCOMPAT /MANIFEST:EMBED /MANIFESTINPUT:src\SnipLite\app.manifest
exit /b %errorlevel%

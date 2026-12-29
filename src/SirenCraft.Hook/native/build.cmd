@echo off
rem 编译小模块和测试用的假游戏，需要装了 C++ 的 Visual Studio。用法：build.cmd 输出目录
setlocal
rem 只用系统目录：别的软件往 PATH 里写了引号之类的东西时，下面的脚本会出错
set PATH=%SystemRoot%\System32;%SystemRoot%;%SystemRoot%\System32\Wbem;%SystemRoot%\System32\WindowsPowerShell\v1.0
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -prerelease -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VS=%%i
if not defined VS echo 没找到带 C++ 的 Visual Studio & exit /b 1
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
if not exist "%~1" mkdir "%~1"
cd /d "%~1" || exit /b 1
rc /nologo /fo hook.res "%~dp0hook.rc" || exit /b 1
cl /nologo /utf-8 /W4 /WX /O2 /MT /GS /guard:cf /LD "%~dp0hook.c" hook.res /Fe:SirenCraft.Hook.Native.dll /link /guard:cf /Brepro user32.lib || exit /b 1
cl /nologo /utf-8 /W4 /WX /O2 /MT "%~dp0fakegame.c" /Fe:fakegame.exe /link /Brepro user32.lib || exit /b 1
del *.obj *.res *.exp *.lib

@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
set "OPTS=/nologo /codepage:65001 /optimize+ /win32manifest:game.manifest"
set "SRC=Desktop.cs Board.cs Art.cs ProgressStore.cs Game.cs Launcher.cs"
"%CSC%" /nologo /codepage:65001 /out:Icon.exe Icon.cs || exit /b 1
Icon.exe || exit /b 1
"%CSC%" %OPTS% /target:winexe /win32icon:desk.ico /out:DeskPairs.exe %SRC% Main.cs || exit /b 1
if /I "%1"=="test" (
  "%CSC%" %OPTS% /define:TEST /out:Verify.exe %SRC% Verify.cs || exit /b 1
  Verify.exe || exit /b 1
)
echo Built DeskPairs.exe
exit /b 0

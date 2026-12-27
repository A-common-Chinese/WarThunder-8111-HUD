@echo off
setlocal
rem WtHud installed-edition TerrainKit launcher.
rem TerrainKit lives in {app}\terrain-kit; user data is %LocalAppData%\WtHud.
set "KIT=%~dp0terrain-kit"
if not defined WTHUD_DATA_DIR set "WTHUD_DATA_DIR=%LOCALAPPDATA%\WtHud"
if not defined WTHUD_EXE set "WTHUD_EXE=%~dp0WtHud.exe"
call "%KIT%\first-run.cmd" %*
exit /b %ERRORLEVEL%

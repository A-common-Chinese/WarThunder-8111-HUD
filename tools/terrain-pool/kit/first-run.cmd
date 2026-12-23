@echo off
setlocal
set "KIT=%~dp0"
if not defined WTHUD_DATA_DIR set "WTHUD_DATA_DIR=%~dp0..\data"
if not defined WTHUD_EXE if exist "%~dp0..\WtHud.exe" set "WTHUD_EXE=%~dp0..\WtHud.exe"
set "PY=python"
if exist "%~dp0python\python.exe" set "PY=%~dp0python\python.exe"
set "PYTHONUTF8=1"
set "PYTHONIOENCODING=utf-8"
pushd "%KIT%"
"%PY%" "%KIT%terrain_pool.py" first-run --data "%WTHUD_DATA_DIR%" --config "%KIT%terrain-pool.json" %*
set "RC=%ERRORLEVEL%"
popd
exit /b %RC%

@echo off
setlocal
rem Installed-edition TerrainKit auto MFD merge (runs once at the end of installation).
rem It only merges the incremental "地形地图 / 选择地图" MFD page + terrain-impact overlay into
rem %LocalAppData%\WtHud; it never converts terrain maps (first-run.cmd does that).
set "KIT=%~dp0terrain-kit"
if not exist "%KIT%\terrain_pool.py" exit /b 0
if not defined WTHUD_DATA_DIR set "WTHUD_DATA_DIR=%LOCALAPPDATA%\WtHud"
if not defined WTHUD_EXE set "WTHUD_EXE=%~dp0WtHud.exe"
set "PYTHONUTF8=1"
set "PYTHONIOENCODING=utf-8"
set "PY=%KIT%\python\python.exe"
if not exist "%PY%" set "PY=python"
"%PY%" "%KIT%\terrain_pool.py" mfd --data "%WTHUD_DATA_DIR%" --pool "%WTHUD_DATA_DIR%\terrain" --config "%KIT%\terrain-pool.json" --install
exit /b %ERRORLEVEL%

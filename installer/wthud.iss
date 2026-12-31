; WtHud per-user installer (Inno Setup 6)
; Unified installer: app + optional FlightLog tools + optional TerrainKit (offline map pack).
; Build everything with: scripts\build-release.ps1 -Version 1.0.3-rc.1
; Expects dist\installer\app\, dist\release-tools-<ver>\... and dist\terrain-kit-<ver>\...

#ifndef MyVersion
  #define MyVersion "1.0.3-rc.1"
#endif

[Setup]
AppId={{8F1B7C3E-6B2A-4A8E-9C1D-7E5A9B0C2D31}
AppName=WtHud
AppVersion={#MyVersion}
AppPublisher=WtHud
DefaultDirName={localappdata}\Programs\WtHud
; 固定安装到默认目录，不提供“选择安装位置”，也不沿用旧安装路径
DisableDirPage=yes
UsePreviousAppDir=no
DefaultGroupName=WtHud
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=WtHud-{#MyVersion}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\WtHud.exe
SetupIconFile=..\src\WarThunderHud\Resources\wthud.ico

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
; Bundled official .NET 8 Desktop Runtime x64 installer (only extracted when the runtime is missing;
; downloaded/cached by scripts\build-release.ps1 under installer\prereq and pinned by SHA-256).
Source: "..\installer\prereq\windowsdesktop-runtime-8.0.34-win-x64.exe"; Flags: dontcopy
Source: "..\dist\installer\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion isreadme
Source: "..\mfd-pages.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\mfd-catalog.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\configs\*"; DestDir: "{app}\configs"; Flags: ignoreversion recursesubdirs createallsubdirs
; --- optional attachments (selected on the "Select Additional Tasks" page) ---
; TerrainKit lives in {app}\terrain-kit (same shape as the zip's top folder).  The small wrapper
; {app}\first-run.cmd points WTHUD_DATA_DIR at %LocalAppData%\WtHud, where HUD / OfflineMap /
; FlightLog look for terrain\maps.  (A flat install would make first-run.cmd pick ..\data.)
Source: "..\dist\terrain-kit-{#MyVersion}\WtHud-{#MyVersion}-terrain-kit-win-x64\*"; DestDir: "{app}\terrain-kit"; Tasks: terrainkit; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\installer\first-run-installed.cmd"; DestDir: "{app}"; DestName: "first-run.cmd"; Tasks: terrainkit; Flags: ignoreversion
; Runs once at the end of installation (when TerrainKit is selected): merges the incremental
; "地形地图 / 选择地图" MFD page + terrain-impact overlay into %LocalAppData%\WtHud. It does NOT
; convert terrain maps (first-run.cmd / the Start Menu shortcut still does the conversion).
Source: "..\installer\mfd-install-installed.cmd"; DestDir: "{app}"; DestName: "apply-terrain-mfd.cmd"; Tasks: terrainkit; Flags: ignoreversion
; FlightLog is standalone; keeps its own reports\ folder. It can still find {app}\terrain for RALT.
Source: "..\dist\release-tools-{#MyVersion}\WtHud-{#MyVersion}-tools-win-x64\*"; DestDir: "{app}\FlightLog"; Tasks: flightlog; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\WtHud"; Filename: "{app}\WtHud.exe"
Name: "{group}\WtHud 自定义编辑器"; Filename: "{app}\WtHud.Editor.exe"
Name: "{group}\WtHud 离线地图包（首次转换）"; Filename: "{app}\first-run.cmd"; WorkingDir: "{app}"; Tasks: terrainkit; Comment: "首次使用离线地图包时运行，转换本机 War Thunder 地图"
Name: "{group}\WtHud FlightLog"; Filename: "{app}\FlightLog\FlightLog.exe"; WorkingDir: "{app}\FlightLog"; Tasks: flightlog; Comment: "独立飞行日志 / 回放分析器"
Name: "{autodesktop}\WtHud"; Filename: "{app}\WtHud.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{autodesktop}\WtHud 自定义编辑器"; Filename: "{app}\WtHud.Editor.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Comment: "WtHud 自定义 HUD 编辑器"
Name: "{autodesktop}\WtHud FlightLog"; Filename: "{app}\FlightLog\FlightLog.exe"; WorkingDir: "{app}\FlightLog"; Tasks: desktopicon and flightlog; Comment: "独立飞行日志 / 回放分析器"

[InstallDelete]
; 1.0.2: 旧版开始菜单的在线手册入口不再需要；升级安装时清掉遗留快捷方式（新装不会再创建）
Type: files; Name: "{group}\WtHud 使用手册（GitHub Release）.lnk"
Type: files; Name: "{autodesktop}\WtHud 飞行工具 FlightLog.lnk"
Type: files; Name: "{group}\WtHud 飞行工具 FlightLog.lnk"

[Tasks]
Name: "terrainkit"; Description: "离线地图包 TerrainKit（约 250 MB；安装时自动加入 MFD 地形地图页，底图需运行首次转换）"; GroupDescription: "可选附件（统一安装器已内置；不需要可取消勾选）:"
Name: "flightlog"; Description: "飞行工具 FlightLog（约 80 MB；独立飞行日志 / 回放分析器，不是 HUD 运行必需）"; GroupDescription: "可选附件（统一安装器已内置；不需要可取消勾选）:"
Name: "desktopicon"; Description: "创建桌面快捷方式（WtHud、WtHud 自定义编辑器；已选 FlightLog 时含 WtHud FlightLog）"; GroupDescription: "附加任务:"

[Run]
Filename: "{app}\WtHud.exe"; Description: "启动 WtHud"; Flags: nowait postinstall skipifsilent
Filename: "{app}\apply-terrain-mfd.cmd"; Tasks: terrainkit; Flags: runhidden waituntilterminated
Filename: "{app}\first-run.cmd"; Description: "打开离线地图首次转换（需要已安装 War Thunder；约数分钟）"; Tasks: terrainkit; Flags: postinstall nowait skipifsilent unchecked
Filename: "{app}\FlightLog\FlightLog.exe"; Description: "启动 FlightLog 飞行工具"; Tasks: flightlog; Flags: postinstall nowait skipifsilent unchecked

[Code]
const
  RuntimeFileName = 'windowsdesktop-runtime-8.0.34-win-x64.exe';
  RuntimeDownloadPage = 'https://dotnet.microsoft.com/download/dotnet/8.0';

function DesktopRuntime8Installed(): Boolean;
var
  FindRec: TFindRec;
  Root: String;
begin
  Result := False;
  Root := ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App');
  if not DirExists(Root) then Exit;
  if FindFirst(Root + '\8.*', FindRec) then
  begin
    Result := True;
    FindClose(FindRec);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ErrorCode: Integer;
  RuntimePath: String;
begin
  Result := '';
  if DesktopRuntime8Installed() then Exit;
  RuntimePath := ExpandConstant('{tmp}\' + RuntimeFileName);
  WizardForm.StatusLabel.Caption := '正在安装 .NET 8 Desktop Runtime（需要管理员授权）...';
  try
    ExtractTemporaryFile(RuntimeFileName);
  except
    Result := '安装 WtHud 需要 .NET 8 Desktop Runtime (x64)，但解压内置运行时安装包失败。' + #13#10 +
              '请手动安装后重试：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  try
    WizardForm.Refresh;
  except
  end;
  // Per-user WtHud install remains non-elevated.  Only when the runtime is missing do we
  // elevate the official runtime installer (UAC); the silent updater never needs this
  // because the runtime is already present after the first install.
  if not ShellExec('runas', RuntimePath, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, ErrorCode) then
  begin
    Result := '安装 WtHud 需要 Microsoft .NET 8 Desktop Runtime (x64)。' + #13#10 +
              '自动安装未启动，可能取消了管理员授权（错误码 ' + IntToStr(ErrorCode) + '）。' + #13#10#13#10 +
              '请重新运行安装程序并在 UAC 提示中选择“是”；或手动安装后重试：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  if not DesktopRuntime8Installed() then
  begin
    Result := '自动安装 .NET 8 Desktop Runtime 未完成或未检测到 8.x 运行时。' + #13#10 +
              '请手动安装后重新运行 WtHud 安装程序：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  WizardForm.StatusLabel.Caption := '正在安装 WtHud...';
end;

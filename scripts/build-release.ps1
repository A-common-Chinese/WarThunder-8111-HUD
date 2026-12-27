param(
    [string]$Version = "1.0.0",
    [string]$Configuration = "Release",
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root "dist"
$portable = Join-Path $dist "WtHud-$Version-portable-win-x64"
$installerApp = Join-Path $dist "installer\app"

Write-Host "== WtHud $Version release =="
dotnet build (Join-Path $root "WtHud.sln") -c $Configuration --nologo -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw "build failed" }

foreach ($dir in @($portable, $installerApp)) {
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
    New-Item -ItemType Directory -Force $dir | Out-Null
}

# 免安装版：自包含目录，两个 app 共享同一套运行时
dotnet publish (Join-Path $root "src\WarThunderHud\WarThunderHud.csproj") `
    -c $Configuration -p:Version=$Version -r win-x64 --self-contained true -o $portable --nologo
if ($LASTEXITCODE -ne 0) { throw "publish HUD failed" }
dotnet publish (Join-Path $root "src\WtHud.Editor\WtHud.Editor.csproj") `
    -c $Configuration -p:Version=$Version -r win-x64 --self-contained true -o $portable --nologo
if ($LASTEXITCODE -ne 0) { throw "publish editor failed" }
dotnet publish (Join-Path $root "src\WtHud.Updater\WtHud.Updater.csproj") `
    -c $Configuration -p:Version=$Version -r win-x64 --self-contained true -o $portable --nologo
if ($LASTEXITCODE -ne 0) { throw "publish updater failed" }
# MCP stdio server is self-contained in its own subfolder (it references the same
# 1.0 engine/builders; keep it out of the root so it cannot shadow WtHud.exe).
$mcpDir = Join-Path $portable "mcp"
New-Item -ItemType Directory -Force $mcpDir | Out-Null
dotnet publish (Join-Path $root "src\WtHud.Mcp\WtHud.Mcp.csproj") `
    -c $Configuration -p:Version=$Version -r win-x64 --self-contained true -o $mcpDir --nologo
if ($LASTEXITCODE -ne 0) { throw "publish MCP failed" }

# Optional offline-map companion: self-contained single-file exe so both the portable
# package (no system .NET required) and the installer package can run it directly.
$offlineOut = Join-Path $dist "installer\offline-map"
if (Test-Path $offlineOut) { Remove-Item $offlineOut -Recurse -Force }
dotnet publish (Join-Path $root "tools\offline-map\WtHud.OfflineMap.csproj") `
    -c $Configuration -p:Version=$Version -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o $offlineOut --nologo
if ($LASTEXITCODE -ne 0) { throw "publish OfflineMap failed" }
Copy-Item (Join-Path $offlineOut "WtHud.OfflineMap.exe") $portable -Force

foreach ($f in @("使用说明.txt", "使用手册.pdf", "LICENSE", "NOTICE", "mfd-pages.json", "mfd-catalog.json")) {
    $src = Join-Path $root $f
    if (Test-Path $src) { Copy-Item $src $portable -Force }
}
$configSource = Join-Path $root "configs"
if (Test-Path $configSource) { Copy-Item $configSource $portable -Recurse -Force }

$presetSource = Join-Path $root "presets"
if (Test-Path $presetSource) {
    New-Item -ItemType Directory -Force (Join-Path $portable "presets") | Out-Null
    Copy-Item (Join-Path $presetSource "*.wthud-preset.json") (Join-Path $portable "presets") -Force
}
$themePack = Join-Path $root "三套默认配色-hud-theme.json"
if (Test-Path $themePack) { Copy-Item $themePack $portable -Force }

$docs = Join-Path $root "docs"
if (Test-Path $docs) {
    New-Item -ItemType Directory -Force (Join-Path $portable "docs") | Out-Null
    Copy-Item (Join-Path $docs "customization-0.6.md") (Join-Path $portable "docs") -Force
    Copy-Item (Join-Path $docs "expression-reference.md") (Join-Path $portable "docs") -Force
    Copy-Item (Join-Path $docs "expression-catalog.json") (Join-Path $portable "docs") -Force
    Copy-Item (Join-Path $docs "mcp.md") (Join-Path $portable "docs") -Force
    Copy-Item (Join-Path $docs "telemetry-fields.md") (Join-Path $portable "docs") -Force
}

New-Item -ItemType File -Path (Join-Path $portable "portable.flag") -Force | Out-Null

$portableZip = "$portable.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($portable, $portableZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$hash = (Get-FileHash $portableZip -Algorithm SHA256).Hash
Write-Host "portable -> $portable"
Write-Host "WtHud.exe sha256 = $hash"

# 安装器版：框架依赖，Inno Setup 负责运行时检测
if (-not $SkipInstaller) {
    dotnet publish (Join-Path $root "src\WarThunderHud\WarThunderHud.csproj") `
        -c $Configuration -p:Version=$Version -r win-x64 --self-contained false -o $installerApp --nologo
    if ($LASTEXITCODE -ne 0) { throw "publish installer HUD failed" }
    dotnet publish (Join-Path $root "src\WtHud.Editor\WtHud.Editor.csproj") `
        -c $Configuration -p:Version=$Version -r win-x64 --self-contained false -o $installerApp --nologo
    if ($LASTEXITCODE -ne 0) { throw "publish installer editor failed" }
    dotnet publish (Join-Path $root "src\WtHud.Updater\WtHud.Updater.csproj") `
        -c $Configuration -p:Version=$Version -r win-x64 --self-contained false -o $installerApp --nologo
    if ($LASTEXITCODE -ne 0) { throw "publish installer updater failed" }
    Copy-Item (Join-Path $offlineOut "WtHud.OfflineMap.exe") $installerApp -Force
    # MCP stdio server: framework-dependent here (the installer already guarantees the
    # .NET 8 Desktop Runtime).  Installed to {app}\mcp so the documented
    # "%WTHUD_HOME%\mcp\WtHud.Mcp.exe" path exists for the installed edition too.
    $installerMcp = Join-Path $installerApp "mcp"
    New-Item -ItemType Directory -Force $installerMcp | Out-Null
    dotnet publish (Join-Path $root "src\WtHud.Mcp\WtHud.Mcp.csproj") `
        -c $Configuration -p:Version=$Version -r win-x64 --self-contained false -o $installerMcp --nologo
    if ($LASTEXITCODE -ne 0) { throw "publish installer MCP failed" }

    $iscc = $null
    foreach ($candidate in @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "C:\Program Files (x86)\Inno Setup 6\ISCC.exe", "C:\Program Files\Inno Setup 6\ISCC.exe")) {
        if (Test-Path $candidate) { $iscc = $candidate; break }
    }

    if ($iscc) {
        # Installer bundles the official .NET 8 Desktop Runtime x64 installer so clean
        # machines do not need to install .NET 8 manually.  Cached under installer\prereq
        # (gitignored); pinned version + SHA-256; downloaded only when missing/changed.
        $runtimeVersion = "8.0.34"
        $runtimeFile = "windowsdesktop-runtime-$runtimeVersion-win-x64.exe"
        $runtimeSha = "37AA8A02ACC1973DDD7E3DE993A02007CCEF26B48FA35B09D087FA8AB4602795"
        $runtimeUrl = "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/$runtimeVersion/$runtimeFile"
        $runtimeDir = Join-Path $root "installer\prereq"
        $runtimePath = Join-Path $runtimeDir $runtimeFile
        New-Item -ItemType Directory -Force $runtimeDir | Out-Null
        $haveRuntime = (Test-Path $runtimePath) -and ((Get-FileHash $runtimePath -Algorithm SHA256).Hash -eq $runtimeSha)
        if (-not $haveRuntime) {
            Write-Host "downloading .NET $runtimeVersion Desktop Runtime x64 prereq ..."
            if (Test-Path $runtimePath) { Remove-Item $runtimePath -Force }
            Invoke-WebRequest -Uri $runtimeUrl -OutFile $runtimePath -UseBasicParsing
            $gotSha = (Get-FileHash $runtimePath -Algorithm SHA256).Hash
            if ($gotSha -ne $runtimeSha) {
                Remove-Item $runtimePath -Force -ErrorAction SilentlyContinue
                throw ".NET runtime installer SHA-256 mismatch: got $gotSha, expected $runtimeSha"
            }
        }
        $runtimeSig = Get-AuthenticodeSignature $runtimePath
        if ($runtimeSig.Status -ne "Valid") {
            throw ".NET runtime installer signature is not valid: $($runtimeSig.Status)"
        }
        Write-Host ".NET runtime prereq: $runtimeFile ($([math]::Round((Get-Item $runtimePath).Length / 1MB, 1)) MB, signer $($runtimeSig.SignerCertificate.Subject))"

        # Optional attachments bundled into the unified installer:
        #   - tools: FlightLog + wrpl-acmi + compliance (installed to {app}\FlightLog)
        #   - terrain kit: offline map parser/wizard (installed into {app}, run first-run.cmd)
        Write-Host "== building optional attachments for unified installer =="
        & (Join-Path $PSScriptRoot "build-tools.ps1") -Version $Version
        if ($LASTEXITCODE -ne 0) { throw "tools build failed" }
        & (Join-Path $PSScriptRoot "build-terrain-kit.ps1") -Version $Version
        if ($LASTEXITCODE -ne 0) { throw "terrain-kit build failed" }

        & $iscc "/DMyVersion=$Version" (Join-Path $root "installer\wthud.iss")
        if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }
    } else {
        Write-Warning "未找到 Inno Setup 6，已生成 installer\app，但未生成 setup.exe"
    }
}

Write-Host "done"

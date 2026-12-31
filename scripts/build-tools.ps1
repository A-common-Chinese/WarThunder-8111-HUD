param(
    [string]$Version = "1.0.3-rc.1",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $root "tools"
$flightlog = Join-Path $tools "flightlog"
$dist = Join-Path $flightlog "dist"
$stage = Join-Path $root "dist\release-tools-$Version"
$package = Join-Path $stage "WtHud-$Version-tools-win-x64"

if (-not $SkipBuild) {
    Push-Location $tools
    try {
        $flIcon = Join-Path $flightlog "assets\flightlog.ico"
        $flAssets = Join-Path $flightlog "assets"
        python -m PyInstaller --noconfirm --onefile --noconsole --clean `
            --name FlightLog `
            --icon $flIcon `
            --add-data "$flAssets;flightlog\assets" `
            --distpath "flightlog\dist" `
            --workpath "flightlog\build_tmp" `
            --specpath "flightlog\build_tmp" `
            --paths . `
            --collect-submodules flightlog `
            "flightlog\launch.py"
        if ($LASTEXITCODE -ne 0) { throw "FlightLog build failed" }
    }
    finally {
        Pop-Location
    }
}

Copy-Item (Join-Path $flightlog "wrpl-acmi.exe") $dist -Force
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $package | Out-Null
Copy-Item (Join-Path $dist "FlightLog.exe") $package
Copy-Item (Join-Path $dist "wrpl-acmi.exe") $package
Copy-Item (Join-Path $flightlog "README.md") (Join-Path $package "README-FlightLog.md")
Copy-Item (Join-Path $root "LICENSE") $package -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root "NOTICE") $package -ErrorAction SilentlyContinue
Copy-Item (Join-Path $flightlog "compliance") (Join-Path $package "compliance") -Recurse -Force

$commit = "unknown"
try { $commit = (git -C $root rev-parse --short HEAD) } catch { }
@"
FlightLog tools
version: $Version
commit: $commit
built: $(Get-Date -Format "yyyy-MM-dd")
selftest: python selftest.py (run manually)
"@ | Set-Content (Join-Path $package "BUILD.txt") -Encoding UTF8

$zip = Join-Path $stage "WtHud-$Version-tools-win-x64.zip"
Compress-Archive -Path (Join-Path $package "*") -DestinationPath $zip -CompressionLevel Optimal -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  WtHud-$Version-tools-win-x64.zip" | Set-Content (Join-Path $stage "SHA256-tools.txt") -Encoding UTF8
Write-Host "tools zip: $zip"
Write-Host "sha256:    $hash"

param(
    [string]$Version = "1.0.0-rc.4",
    [string]$KitSource = "",
    [switch]$SkipZip
)

# Assemble the optional WtHud TerrainKit release asset (parser runtime + first-run wizard +
# incremental MFD menu).  The kit never contains game terrain (.data / levels/*.bin).
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($KitSource)) { $KitSource = Join-Path (Split-Path -Parent $root) "wt-hud-test\terrain-kit" }
if (-not (Test-Path (Join-Path $KitSource "terrain_pool.py"))) { throw "TerrainKit source not found: $KitSource" }
$dist = Join-Path $root "dist"
$stage = Join-Path $dist "terrain-kit-$Version"
$package = Join-Path $stage "WtHud-$Version-terrain-kit-win-x64"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $package | Out-Null

Copy-Item (Join-Path $KitSource "*") $package -Recurse -Force
Get-ChildItem $package -Recurse -Directory -Filter "__pycache__" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
Get-ChildItem $package -Recurse -File -Include "*.pyc" -ErrorAction SilentlyContinue | Remove-Item -Force

# Do NOT redistribute game-derived level configs (.blkx).  TerrainKit ships only the
# converter + catalog metadata; first-run extracts each map's config from the user's own
# War Thunder install (aces.vromfs.bin) into catalog\local-config\levels.
$localCfg = Join-Path $package "catalog\local-config"
if (Test-Path (Join-Path $localCfg "levels")) { Remove-Item (Join-Path $localCfg "levels") -Recurse -Force }
if (Test-Path (Join-Path $localCfg "provenance.json")) { Remove-Item (Join-Path $localCfg "provenance.json") -Force }
New-Item -ItemType Directory -Force $localCfg | Out-Null

# License / notices for the bundled converter runtime and Python.
foreach ($f in @("LICENSE", "NOTICE")) {
    $src = Join-Path $root $f
    if (Test-Path $src) { Copy-Item $src (Join-Path $package $f) -Force }
}
$convNotice = Join-Path $package "converter\THIRD-PARTY-NOTICES.md"
if (Test-Path $convNotice) { Copy-Item $convNotice (Join-Path $package "THIRD-PARTY-NOTICES.md") -Force }

# Kit config: leave game empty so first-run auto-detects the local War Thunder install.
$cfgPath = Join-Path $package "terrain-pool.json"
if (Test-Path $cfgPath) {
    $cfg = Get-Content $cfgPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $cfg.game = ""
    $cfg | ConvertTo-Json -Depth 5 | Set-Content $cfgPath -Encoding UTF8
}

$readme = Join-Path $package "terrain-kit-README.txt"
if (Test-Path $readme) {
    Add-Content $readme "`r`n版本：WtHud $Version（TerrainKit 可选外挂包）。本包不含 .data 地形，请先运行 first-run.cmd。`r`n" -Encoding UTF8
}

$zip = Join-Path $dist "WtHud-$Version-terrain-kit-win-x64.zip"
if (-not $SkipZip) {
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash
    Write-Host "terrain-kit zip: $zip"
    Write-Host "sha256:          $hash"
    "$hash  WtHud-$Version-terrain-kit-win-x64.zip" | Set-Content (Join-Path $stage "SHA256.txt") -Encoding UTF8
}
Write-Host "terrain-kit stage: $package"

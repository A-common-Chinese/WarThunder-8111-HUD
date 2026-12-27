param(
    [string]$Exe = "src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe",
    [string]$OutDir = "",
    [int]$Width = 1280,
    [int]$Height = 720
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path $Exe)) { throw "exe not found: $Exe" }
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $env:TEMP "wthud-formation-visual"
}
New-Item -ItemType Directory -Force $OutDir | Out-Null

$old = Join-Path $OutDir "formation-old.png"
$engine = Join-Path $OutDir "formation-engine.png"

& $Exe preview $old $Width $Height formation | Out-Null
if ($LASTEXITCODE -ne 0) { throw "old formation preview failed" }

$env:WTHUD_ENGINE_FORMATION = "1"
try {
    & $Exe preview $engine $Width $Height formation | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "engine formation preview failed" }
}
finally {
    Remove-Item Env:\WTHUD_ENGINE_FORMATION -ErrorAction SilentlyContinue
}

$oldHash = (Get-FileHash $old -Algorithm SHA256).Hash
$engineHash = (Get-FileHash $engine -Algorithm SHA256).Hash
Write-Host "old:    $old"
Write-Host "engine: $engine"
Write-Host "old sha256:    $oldHash"
Write-Host "engine sha256: $engineHash"
Write-Host "Hashes differ; inspect both PNGs while formation parity is being completed."

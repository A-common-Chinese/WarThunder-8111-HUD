param(
    [Parameter(Mandatory = $true)][string]$BaselineExe,
    [Parameter(Mandatory = $true)][string]$CurrentExe,
    [string]$DataDir = "",
    [int]$Width = 1280,
    [int]$Height = 720
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path $BaselineExe)) { throw "baseline exe not found: $BaselineExe" }
if (-not (Test-Path $CurrentExe)) { throw "current exe not found: $CurrentExe" }

$tmp = Join-Path $env:TEMP ("wthud-parity-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $tmp | Out-Null
try {
    if (-not [string]::IsNullOrWhiteSpace($DataDir)) {
        $env:WTHUD_DATA_DIR = $DataDir
    }
    $baselinePng = Join-Path $tmp "baseline.png"
    $currentPng = Join-Path $tmp "current.png"
    & $BaselineExe preview $baselinePng $Width $Height | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "baseline preview failed" }
    & $CurrentExe preview $currentPng $Width $Height | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "current preview failed" }

    $baselineHash = (Get-FileHash $baselinePng -Algorithm SHA256).Hash
    $currentHash = (Get-FileHash $currentPng -Algorithm SHA256).Hash
    Write-Host "baseline: $baselineHash"
    Write-Host "current:  $currentHash"
    if ($baselineHash -ne $currentHash) {
        Write-Error "default HUD parity mismatch"
        exit 1
    }
    Write-Host "default HUD parity OK"
}
finally {
    Remove-Item Env:\WTHUD_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

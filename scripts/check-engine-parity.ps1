param(
    [string]$Exe = "src\WarThunderHud\bin\Release\net8.0-windows\WtHud.exe",
    [string]$DataDir = "",
    [int]$Width = 1280,
    [int]$Height = 720,
    [string[]]$Variants = @("", "formation", "edge", "gear", "cfg", "speed", "stall",
        "pullup", "pullupall", "sink", "bingo", "aoa", "ra10", "all", "turnassist", "splash"),
    [switch]$Strict
)

# Compare the old HUD renderer with the full engine legacy path (WTHUD_ENGINE_HUD=1).
# Known anti-alias residuals are allowed unless -Strict is given.
$ErrorActionPreference = "Stop"
if (-not (Test-Path $Exe)) { throw "exe not found: $Exe" }
$allowed = @{
    "formation" = 8
    "turnassist" = 47
    "stall" = 71
    "splash" = 212
}
$tmp = Join-Path $env:TEMP ("wthud-engine-parity-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $tmp | Out-Null
$failed = 0
try {
    if (-not [string]::IsNullOrWhiteSpace($DataDir)) { $env:WTHUD_DATA_DIR = $DataDir }
    foreach ($v in $Variants) {
        $name = if ([string]::IsNullOrWhiteSpace($v)) { "default" } else { $v }
        $old = Join-Path $tmp "$name-old.png"
        $eng = Join-Path $tmp "$name-engine.png"
        & $Exe preview $old $Width $Height $v | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "old preview failed: $name" }
        $env:WTHUD_ENGINE_HUD = "1"
        try {
            & $Exe preview $eng $Width $Height $v | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "engine preview failed: $name" }
        }
        finally {
            Remove-Item Env:\WTHUD_ENGINE_HUD -ErrorAction SilentlyContinue
        }
        $diff = & python -X utf8 -c @"
from PIL import Image, ImageChops
import numpy as np, sys
a=Image.open(sys.argv[1]).convert('RGB')
b=Image.open(sys.argv[2]).convert('RGB')
d=np.array(ImageChops.difference(a,b))
print(int((d.sum(2)>0).sum()))
"@ $old $eng
        $diff = [int]($diff | Select-Object -Last 1)
        $limit = if ($Strict) { 0 } elseif ($allowed.ContainsKey($name)) { $allowed[$name] } else { 0 }
        $ok = $diff -le $limit
        if (-not $ok) { $failed++ }
        Write-Host ("{0,-12} diff={1,5}  allowed={2,4}  {3}" -f $name, $diff, $limit, $(if ($ok) { "OK" } else { "FAIL" }))
    }
}
finally {
    Remove-Item Env:\WTHUD_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) {
    Write-Error "$failed variant(s) exceed the allowed diff"
    exit 1
}
Write-Host "engine legacy parity OK"

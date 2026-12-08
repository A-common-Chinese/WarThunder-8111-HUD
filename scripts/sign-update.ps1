param(
    [Parameter(Mandatory = $true)][string]$Manifest,
    [string]$PrivatePath = "",
    [string]$SignaturePath = "",
    [switch]$Verify
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $root
if ([string]::IsNullOrWhiteSpace($PrivatePath)) {
    $PrivatePath = Join-Path $workspace "wt-hud-secrets\update-signing-private.pem"
}
if ([string]::IsNullOrWhiteSpace($SignaturePath)) {
    $SignaturePath = "$Manifest.sig"
}
if (-not (Test-Path $Manifest)) { throw "manifest not found: $Manifest" }
if (-not (Test-Path $PrivatePath)) { throw "private key not found: $PrivatePath" }

$tool = Join-Path $root "tools\UpdateSigner\UpdateSigner.csproj"
dotnet run --project $tool -- sign $Manifest $PrivatePath $SignaturePath
if ($LASTEXITCODE -ne 0) { throw "signing failed" }
Write-Host "signature: $SignaturePath"

if ($Verify) {
    $publicPath = Join-Path $root "assets\update\update-public.pem"
    dotnet run --project $tool -- verify $Manifest $SignaturePath $publicPath
    if ($LASTEXITCODE -ne 0) { throw "signature verification failed" }
}

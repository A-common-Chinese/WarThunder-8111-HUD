param(
    [string]$PrivatePath = "",
    [string]$PublicPath = "",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $root
if ([string]::IsNullOrWhiteSpace($PrivatePath)) {
    $PrivatePath = Join-Path $workspace "wt-hud-secrets\update-signing-private.pem"
}
if ([string]::IsNullOrWhiteSpace($PublicPath)) {
    $PublicPath = Join-Path $root "assets\update\update-public.pem"
}
if ((Test-Path $PrivatePath) -and -not $Force) { throw "private key already exists: $PrivatePath (use -Force to overwrite)" }
if ((Test-Path $PublicPath) -and -not $Force) { throw "public key already exists: $PublicPath (use -Force to overwrite)" }

New-Item -ItemType Directory -Force (Split-Path -Parent $PrivatePath) | Out-Null
New-Item -ItemType Directory -Force (Split-Path -Parent $PublicPath) | Out-Null
dotnet run --project (Join-Path $root "tools\UpdateSigner\UpdateSigner.csproj") -- generate $PrivatePath $PublicPath
if ($LASTEXITCODE -ne 0) { throw "key generation failed" }
Write-Host "private: $PrivatePath"
Write-Host "public:  $PublicPath"
Write-Host "Keep the private key offline and out of the repository."

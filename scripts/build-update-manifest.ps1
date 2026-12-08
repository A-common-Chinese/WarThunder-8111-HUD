param(
    [Parameter(Mandatory = $true)][string]$Setup,
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$OutputDirectory = "",
    [string]$MinVersion = "0.7.0",
    [string]$Tag = "",
    [string]$NotesUrl = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $root "dist\update"
}
if (-not (Test-Path $Setup)) { throw "setup not found: $Setup" }
if ([string]::IsNullOrWhiteSpace($Tag)) { $Tag = "v$Version" }
if ([string]::IsNullOrWhiteSpace($NotesUrl)) {
    $NotesUrl = "https://github.com/A-common-Chinese/WarThunder-8111-HUD/releases/tag/$Tag"
}
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null

$item = Get-Item $Setup
$hash = (Get-FileHash $Setup -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{
    schemaVersion = 1
    channel = "stable"
    version = $Version
    minVersion = $MinVersion
    publishedUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    notesUrl = $NotesUrl
    assets = [ordered]@{
        installer = [ordered]@{
            url = "https://github.com/A-common-Chinese/WarThunder-8111-HUD/releases/download/$Tag/WtHud-$Version-setup.exe"
            mirrors = @()
            sha256 = $hash
            size = $item.Length
        }
    }
}
$manifestPath = Join-Path $OutputDirectory "update-manifest.json"
$json = $manifest | ConvertTo-Json -Depth 8
[System.IO.File]::WriteAllText($manifestPath, $json, [System.Text.UTF8Encoding]::new($false))
Write-Host "manifest: $manifestPath"
Write-Host "sha256:   $hash"

& (Join-Path $root "scripts\sign-update.ps1") -Manifest $manifestPath -Verify
if ($LASTEXITCODE -ne 0) { throw "signing failed" }

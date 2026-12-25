# Installer prerequisites (.NET 8 Desktop Runtime)

The Windows installer (`WtHud-<version>-setup.exe`) bundles the official **.NET 8 Desktop Runtime x64** installer so clean machines do not need to install .NET 8 manually.

- File: `windowsdesktop-runtime-8.0.34-win-x64.exe`
- Version: 8.0.34 (FileVersion 8.0.34.36622)
- Source: <https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/8.0.34/windowsdesktop-runtime-8.0.34-win-x64.exe>
- Size: 58,431,296 bytes
- SHA-256: `37AA8A02ACC1973DDD7E3DE993A02007CCEF26B48FA35B09D087FA8AB4602795`
- Authenticode: Valid, signer `CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US`

`scripts/build-release.ps1` downloads this file on demand into `installer/prereq/` (gitignored), verifies the pinned SHA-256 and the Authenticode signature, and embeds it in the setup via `installer/wthud.iss`.

At install time:
- If `Microsoft.WindowsDesktop.App\8.*` is already present under `{commonpf}\dotnet\shared`, setup skips the bundled runtime completely and installs WtHud per-user without elevation.
- If missing, `ExtractTemporaryFile` extracts the bundled installer and `ShellExec('runas', ..., '/install /quiet /norestart', ...)` triggers a UAC prompt and installs it system-wide; setup then continues. The runtime remains installed if WtHud is uninstalled (shared Microsoft runtime).

The runtime is distributed by Microsoft under the MIT License; see <https://github.com/dotnet/runtime/blob/main/LICENSE.TXT>.

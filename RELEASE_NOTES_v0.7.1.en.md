# WtHud 0.7.1 Pre-release

2026-12-08 · Pre-release

> This is a pre-release build of 0.7.1 for issue reporting.  
> The same build will be promoted to the stable release if no blocking bugs are found.

## Highlights

- Custom blocks and regions with add/rename/delete
- Custom block and screen-space anchors
- Module drag-and-drop ordering across regions
- Custom module templates, including a ring dial gauge
- Module, part and slot animations
- Animation presets, keyframes, easing and conditions
- Animation preview in the editor
- Built-in module animation support
- Dark editor inputs and improved text contrast
- In-app help page
- Standard LocalAppData data directory
- ECDSA-signed update manifest and standalone `WtHud.Updater.exe`
- Tray menu for show/hide, exit, updates and release page

## Downloads

- `WtHud-0.7.1-setup.exe` — installer, requires .NET 8 Desktop Runtime x64
- `WtHud-0.7.1-portable-win-x64.zip` — portable, includes the runtime
- `WtHud-0.7.1-tools-win-x64.zip` — optional FlightLog analyzer + wrpl-acmi converter

## Known limitations

- No code-signing certificate; SmartScreen may warn about an unknown publisher
- This is a pre-release and will not become GitHub `latest`
- The real public update flow is still being verified
- Configuration format may still change during pre-release; back up important configs
- Old configurations are migrated automatically, but keep the original files as a backup

## Feedback

Please include the version, installer/portable choice, reproduction steps, and `wthud-overlay.log` or a screenshot.

https://github.com/A-common-Chinese/WarThunder-8111-HUD/issues

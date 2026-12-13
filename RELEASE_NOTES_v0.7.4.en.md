# WtHud 0.7.4

Stable release containing fixes since 0.7.1 plus the optional Russian-style layout.

## Fixes

### Display and diagnostics

- Turning off "Debug: show all HUD elements" no longer leaves `DEBUG NOTICE` on screen.
- Display flags forced on by debug mode are restored after each build.
- Debug mode no longer leaves gear/flap/airbrake transition boxes permanently visible.
- Closing the customization editor now restores the HUD overlay automatically.
- Console output is filtered to startup, config, data link, hotkeys, saves, updates, and real WARN/ERROR lines.
- Full per-frame diagnostics remain in `wthud-overlay.log`; use `--verbose` for full console output.

### Pitch sign

- Pitch sign is written through the airframe scope instead of defaulting to the global config.
- Added a "Re-detect pitch sign" action.
- Automatic pitch detection ignores the `dummy_plane` placeholder, so match entry no longer poisons the sample vote.
- Pitch sign now also applies to `Estimated` attitude.
- Fixed default pitch-ladder/horizon sources reading raw telemetry and bypassing the corrected attitude.
- Roll display keeps its previous compatibility behavior and no longer flips as a side effect.

### Hotkeys

- Removed the stall-AOA calibration hotkey and its settings row.
- Existing per-airframe stall-AOA values are preserved.

## Russian-style layout

Optional config files:

```text
configs/layouts/俄式风格.wthud-layout.json
configs/colors/俄式荧光绿.wthud-color.json
configs/俄式风格.wthud-config.json
```

Includes:

- phosphor-green monochrome theme
- G / AoA / acceleration ring gauges
- gear / flaps / airbrake status at the bottom
- peripheral gauges hidden in aim mode
- no target lock, target range, or weapon-station data that 8111 cannot provide

## Customization

- New expression variable `accel` (longitudinal acceleration, derived from TAS history).
- New "acceleration gauge" ring template.
- Russian-style layout sample included in the release package.

## Downloads

- Installer: `WtHud-0.7.4-setup.exe`
- Portable: `WtHud-0.7.4-portable-win-x64.zip`
- Tools: `WtHud-0.7.4-tools-win-x64.zip`
- Checksums: `SHA256.txt`

## Notes

- No code-signing certificate yet; Windows may show an unknown-publisher warning.
- Target lock and enemy-position rendering remain closed to the customization layer.
- Automatic pitch detection only has samples on native-attitude aircraft; `Estimated` aircraft need a manual sign choice.

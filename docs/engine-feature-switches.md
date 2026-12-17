# HUD Engine Feature Switches

`hud-features.json` lives in the active data directory:

```text
portable: <exe>\data\hud-features.json
installed: %LocalAppData%\WtHud\hud-features.json
```

Default (1.0): **all 12 switches are `true`, including `legacyEngine`**. The engine path is the
default; an explicit `false` in `hud-features.json` opts a switch out. A missing or partial file
takes the new default for every missing key.

```json
{
  "schemaVersion": 1,
  "features": {
    "formation": true,
    "tapes": true,
    "dataBlock": true,
    "alerts": true,
    "status": true,
    "navigation": true,
    "heading": true,
    "fpm": true,
    "bankScale": true,
    "attitude": true,
    "custom": true,
    "legacyEngine": true
  }
}
```

`legacyEngine` enables every migrated legacy module at once. The classic style (`布局1`) ships
an explicit all-true `hud-features.json`; a 1.0 project (`布局2`/`target-hud-approx`) uses the
project renderer and ignores these switches.

## Switches

| Feature | Old path | Engine path |
|---|---|---|
| `formation` | `AddFormationAssist` / guidance | `LegacyFormationFeature` / `LegacyFormationGuidanceFeature` |
| `tapes` | `AddSpeedTape` / `AddAltTape` | `EngineLegacyTapeFeature` |
| `dataBlock` | `AddDataBlock` | `EngineDataBlockFeature` |
| `alerts` | `speedAlerts` | `EngineAlertFeature` |
| `status` | `bottomAlerts` | `EngineStatusFeature` |
| `navigation` | `navFriendly` / `navUnits` / `edgeReturn` | `EngineNavigationFeature` |
| `heading` | `AddHeadingTape` | `EngineHeadingFeature` |
| `fpm` | `AddFpm` | `EngineFpmFeature` |
| `bankScale` | `AddBankScale` | `EngineBankScaleFeature` |
| `attitude` | `AddPitchLadder` / `AddHorizon` | `EngineAttitudeFeature` |
| `custom` | none | `StaticHudUnitFeature` (`hud-units.json`) |
| `legacyEngine` | all of the above | enables every migrated module at once |

`EngineTapeFeature` and `FormationUnitFeature` remain the generic `HudDraw.Tape` / marker
units used by examples and custom HUDs; the legacy-parity path uses the dedicated legacy
features above.

## Environment override

For development the environment variables still win:

```text
WTHUD_ENGINE_FORMATION=1|0
WTHUD_ENGINE_TAPES=1|0
WTHUD_ENGINE_DATA=1|0
WTHUD_ENGINE_ALERTS=1|0
WTHUD_ENGINE_STATUS=1|0
WTHUD_ENGINE_NAV=1|0
WTHUD_ENGINE_HEADING=1|0
WTHUD_ENGINE_FPM=1|0
WTHUD_ENGINE_BANK=1|0
WTHUD_ENGINE_ATTITUDE=1|0
WTHUD_ENGINE_CUSTOM=1|0
WTHUD_ENGINE_HUD=1|0        # legacyEngine: all migrated modules
```

`1` forces on, `0` forces off, unset uses `hud-features.json`.

## Editor

`引擎 → 引擎功能…` exposes every switch, including the `旧 HUD 全量引擎路径
（legacyEngine）` checkbox.

## Rule

The old renderer stays the default; `legacyEngine` is the compatibility profile for running
the full old HUD through the engine. `scripts/check-default-parity.ps1` verifies the default
path, and `scripts/check-engine-parity.ps1` compares the old HUD against `legacyEngine` across
preview variants.

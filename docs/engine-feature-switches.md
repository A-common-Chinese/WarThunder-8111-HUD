# HUD Engine Feature Switches

`hud-features.json` lives in the active data directory:

```text
portable: <exe>\data\hud-features.json
installed: %LocalAppData%\WtHud\hud-features.json
```

Default:

```json
{
  "schemaVersion": 1,
  "features": {
    "formation": false,
    "tapes": false,
    "dataBlock": false,
    "alerts": false,
    "status": false,
    "navigation": false,
    "heading": false,
    "fpm": false,
    "bankScale": false,
    "attitude": false,
    "custom": false,
    "legacyEngine": false
  }
}
```

All switches default to false: the 0.7.4 renderer remains the default path, so the stock HUD
keeps its full current behavior. The engine path is opt-in per feature, or all at once with
`legacyEngine`.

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

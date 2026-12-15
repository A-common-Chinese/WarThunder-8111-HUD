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
    "dataBlock": false
  }
}
```

All switches default to false so the 0.7.4 renderer stays the default until each migrated
feature reaches visual parity.

## Switches

| Feature | Old path | Engine path |
|---|---|---|
| `formation` | `AddFormationAssist` / guidance | `FormationUnitFeature` |
| `tapes` | `AddSpeedTape` / `AddAltTape` | `EngineTapeFeature` |
| `dataBlock` | `AddDataBlock` | `EngineDataBlockFeature` |
| `custom` | none | `StaticHudUnitFeature` (`hud-units.json`) |
| `alerts` | `speedAlerts` / `bottomAlerts` | `EngineAlertFeature` |
| `navigation` | `navFriendly` / `navUnits` / `edgeReturn` | `EngineNavigationFeature` |
| `heading` | `AddHeadingTape` | `EngineHeadingFeature` (wrap 360) |
| `fpm` | `AddFpm` | `EngineFpmFeature` |
| `bankScale` | `AddBankScale` | `EngineBankScaleFeature` |
| `attitude` | `AddPitchLadder` / `AddHorizon` | `EngineAttitudeFeature` |
| `status` | `AddGearFlaps` / `AddConfigDebug` / `AddTerrainAlerts` / `AddNotice` | `EngineStatusFeature` |

## Environment override

For development the environment variables still win:

```text
WTHUD_ENGINE_FORMATION=1|0
WTHUD_ENGINE_TAPES=1|0
WTHUD_ENGINE_DATA=1|0
```

`1` forces on, `0` forces off, unset uses `hud-features.json`.

## Rule

Do not enable an engine feature by default in a release until:

- its golden geometry is locked
- its aim behavior matches the old path
- default HUD parity still passes


## Install a user unit package

```powershell
WtHud.exe engineinstall hud-units.json
```

Copies the document to the active data directory as `hud-units.json` and enables the
`custom` feature. The overlay must be restarted to pick up the feature file.


## Validate a package

```powershell
WtHud.exe enginevalidate hud-units.json
```

Checks schema version, duplicate IDs, nesting depth, unit count, and expression syntax.
`engineinstall` refuses invalid documents.

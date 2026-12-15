# Custom Feature Packages

`hud-features.json` can load more than one user HudUnit document:

```json
{
  "schemaVersion": 1,
  "features": { "custom": true },
  "customUnitFile": "hud-units.json",
  "customFeatures": [
    { "id": "gauge-pack", "name": "Gauge Pack", "file": "features/gauge.json", "enabled": true },
    { "id": "readout-pack", "name": "Readout Pack", "file": "features/readout.json", "enabled": true }
  ]
}
```

- Legacy `customUnitFile` is loaded when `custom` is enabled.
- Enabled `customFeatures` are loaded even if the legacy `custom` flag is off, unless
  `WTHUD_ENGINE_CUSTOM=0` explicitly disables custom loading.
- Every path is resolved under the active data directory; paths escaping it are rejected.
- Every document is validated (unit ids, expressions, variables, colors) before loading;
  invalid documents are skipped with an error message.
- All loaded units are presented as one `StaticHudUnitFeature`; their own `Source` ids remain
  on the prims for debugging.

Editor: `引擎 → 引擎功能…` has a package table:

```text
Id / Name / File / Enabled
```

Path traversal, invalid documents, and enemy fields remain rejected by the loader /
expression layer. See `docs/engine-boundary.md`.

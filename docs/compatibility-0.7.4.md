# 0.7.4 Compatibility Verification

Checked against the 0.7.4 portable executable and a copy of the existing data directory.

## Results

| Check | Result |
|---|---|
| `selftest` | 727 PASS / 0 FAIL |
| Default HUD PNG vs 0.7.4 | identical SHA256 |
| 0.7.4 binary with new `hud-features.json` / `hud-units.json` present | identical preview |
| Existing layout/text/theme/color config | `customdump`: 41 expressions, 0 errors |
| Russian-style layout preview | 2-pixel difference at 1280x720; no structural difference |
| Editor startup on existing data | starts normally |
| All engine features enabled together | `overlay 1 demo` exit 0 |
| Custom package validate/install | valid=OK, invalid=exit 3 |
| Editor build | 0 error / 0 warning |

## Compatibility rules

- `hud-features.json` is optional; absent means all engine features off.
- Unknown files are ignored by 0.7.4.
- Old layout/text/theme/color/bundle formats are unchanged.
- Engine paths were opt-in in 0.7.4; since 1.0 all engine switches (including
  `legacyEngine`) default to true. Set `WTHUD_ENGINE_HUD=0` / explicit `false` for the
  old renderer.
- New `HudUnitDocument` fields are optional and old documents load.

## Remaining known gap

FormationOnly engine output is not yet pixel-identical to the old formation renderer.
The comparison script is:

```powershell
scripts/compare-formation-visual.ps1
```

It produces `formation-old.png` and `formation-engine.png` for inspection.


## MFD panel

The MFD panel keeps every legacy page and its index. The new `HUD 引擎` page is appended
after `Diag`, so existing page indices and preview shortcuts do not shift.

The engine page writes `hud-features.json` immediately and displays `RESTART` because the
engine switches are read when the overlay starts. Legacy MFD pages continue to save
`hud-config.json` exactly as before.


## MFD compatibility check

Compared against the 0.7.4 portable binary with no `mfd-pages.json` present:

| View | Result |
|---|---|
| MFD pages 0-10 (`显示` through `诊断`) | pixel-identical SHA256 |
| Main menu page 1 | pixel-identical |
| `help` / `shape` / `dl` / `diag` / `panelset` | pixel-identical |
| Main menu page 2 | differs only because the new `HUD 引擎` page is appended after `诊断` |

The 11 legacy pages keep their original indices. The new engine page is the 12th page and is
the only intentional menu change. Removing `mfd-pages.json` makes the current binary use the
code-built pages and match 0.7.4 output.

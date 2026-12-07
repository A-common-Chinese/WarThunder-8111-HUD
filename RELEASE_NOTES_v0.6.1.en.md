# WtHud v0.6.1 Release Notes

2026-12-06 · Stable

> 0.6 customization release: standalone WPF editor, blueprint UI, three color presets, presets and hot reload.
> Two distributions: portable and installer.

---

## Downloads

| File | Contents | Size |
|---|---|---|
| `WtHud-0.6.1-portable-win-x64.zip` | Portable, self-contained runtime | 70.7 MB |
| `WtHud-0.6.1-setup.exe` | Per-user installer, requires .NET 8 Desktop Runtime x64 | 6.25 MB |

**SHA-256**

```text
WtHud-0.6.1-portable-win-x64.zip
4383A6B6702D8D5DE7B029A1EDEF9295DE0C832F84DE558DDCB8C928663DEB99

WtHud-0.6.1-setup.exe
00615640A8381651BA5D61CB687551BD22586349ED0F8A1DDB282CF02B4E70C3
```

The parser / log tools were not changed, so no new tools package is provided.
Keep using `WtHud-0.5.12-tools.zip`.

---

## Standalone editor

The editor is now a separate process:

```text
WtHud.exe           HUD / MFD
WtHud.Editor.exe    customization editor
WtHud.Core.dll      shared configuration and expressions
```

- `WtHud.exe customedit` launches the standalone editor
- MFD → Display → Layout Tuning → Advanced Customization does the same
- Configuration can be edited without running the HUD
- Supports `--dir` to select the configuration directory
- Saving notifies a running HUD via a named event and hot-reloads it

## WPF blueprint UI

- Pure blueprint-blue background with a low-contrast grid
- Square panels and cyan structural lines
- Numbered sections: Content / Position / Visibility / Appearance / Advanced
- Left tree loads the real layout
- Right side edits offset, scale, visibility, label, formula, color
- Inline tabs for all text and global theme
- Load/apply preset and save configuration file

## Colors and text

- All built-in color tokens are present:
  `hud / ink / accent / muted / warn / danger / info / success / white / green / red / orange / yellow / cyan`
- Three bundled presets:
  - `默认 绿色` (Default Green)
  - `默认 紫色` (Default Purple)
  - `默认 黄色` (Default Yellow)
- Or use `三套默认配色-hud-theme.json`
- Data-block/alert state colors and module-wide colors remain available

## No HUD overlap while editing

- F1 MFD is hidden while the editor is open
- HUD overlay is hidden during editing
- The debug force-show-all switch is suppressed too
- MFD / HUD restore after the editor closes

## Verification

```text
WtHud.exe selftest
```

**667 PASS / 0 FAIL**

- Portable and installer builds both started successfully
- Installer was tested with a silent per-user install

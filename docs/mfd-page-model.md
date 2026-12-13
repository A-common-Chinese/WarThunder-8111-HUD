# MFD Page Model

## Goal

The in-game MFD panel and the desktop editor must edit the same page definition.
The page is not a separate WinForms-only object; it is a document with stable ids.

## Current foundation

`WtHud.Core.Engine.HudPageDocument` defines:

```text
HudPageDocument
  schemaVersion
  pages[]
    id, titleKey, menuKey, menuHintKey, parentTitleKey, noCache
    items[]
      id, labelKey, labelText, kind
      unit, step, min, max, choices
      bindingKey
      actionId
      subPageId
```

The runtime cannot serialize delegates such as `Func<HudConfig, bool>`, so behavior is
referenced by:

```text
bindingKey   → a registered getter/setter in the config binding registry
actionId     → a registered command
subPageId    → another page document
```

### Export

```powershell
WtHud.exe mfdpageexport mfd-pages.json
```

This exports the built-in pages (`12` pages, `143` rows currently) and validates the
document. It is a lossless structural export, not yet a replacement renderer.

## Target architecture

```text
HudPageDocument
  ├─ MFD runtime renderer
  └─ desktop editor
        ↓
  MfdBindingRegistry
    "row.formationShape" → get/set HudConfig.FormationShape
  MfdActionRegistry
    "row.customEditor"   → OpenCustomizationEditor
```

The renderer reads page documents and resolves rows through the two registries. The editor
edits page documents and never needs WinForms delegates.

## Compatibility

- Legacy MFD pages are still built by code and keep their order.
- `mfd-pages.json` is optional.
- If a page document is absent or invalid, the code-built pages are used.
- Legacy `hud-config.json` remains the runtime config format.
- The editor writes page documents, not `hud-config.json`.
- Enemy/target display remains outside the page document and outside user editing.

## Migration stages

1. **Schema + export** — done.
2. **Binding/action registry** — map stable row ids to existing `MfdItem` delegates.
3. **Runtime renderer from documents** — code pages become fallback and seed data.
4. **Editor page tree** — edit label/order/kind/visibility; validate before save.
5. **Live reload** — panel and editor consume the same saved page document.

Only after stage 3 should `mfd-pages.json` be considered authoritative for the panel.

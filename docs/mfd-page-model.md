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
2. **Binding/action registry** — done (`MfdPageRegistry`).
3. **Runtime overlay** — done for label/order/hide and document-only pages; code pages remain fallback and seed.
4. **Editor page tree** — done: page/item selection, field editing, page/item move, duplicate/remove, add/remove page, add-row-from-catalog, validate/save, reload.

   Document-only pages use `titleText` / `menuText` literals so they can appear in the menu
   without new localization keys; rows resolve through binding/action ids from the built pages.

   "新增行…" picks any row with a binding/action/subpage and appends a copy that keeps the
   source `bindingKey`/`actionId` under a new row id. Runtime resolves the binding id first,
   so the new row works without new code.
5. **Live reload** — panel loads the document when the panel is opened; no live signal while the panel is open yet.

Editor entry: `设置 → MFD 页面…`. It edits `mfd-pages.json` and does not touch
`hud-config.json`.

`mfd-pages.json` is now an overlay, not yet a complete behavior document: bindings and
actions resolve to the built-in code items by `bindingKey` / `actionId`, falling back to the
row id. Duplicated rows keep the source binding/action ids, so they render without new code.


## Global binding catalog

```powershell
WtHud.exe mfdcatalog mfd-catalog.json
```

`mfd-catalog.json` lists every reusable row with its stable `key`, `kind`, `bindingKey`,
`actionId`, `subPageId`, and parameter metadata. The editor reads
`<data>\mfd-catalog.json` for "新增行…"; if the file is absent it falls back to the rows
already in the current page document.

Adding a row from the catalog creates a new row id and copies the catalog binding/action
ids. Invalid kinds (for example a `Toggle` without `bindingKey`) are rejected before the row
is appended.

## Validation

`HudPageDocument.Validate()` now checks:

```text
known kind
Toggle/KeyBinding/Text/Preset -> bindingKey
Number -> bindingKey, finite step > 0, finite min/max, min <= max
Enum -> bindingKey, non-empty choices
Action -> actionId
Submenu -> subPageId
```

`Validate(catalog.KnownKeys)` additionally checks that every `bindingKey`, `actionId` and
`subPageId` exists in the catalog. The editor uses this form when `mfd-catalog.json` is
present.

## Live refresh

`MfdFrameForm` polls the `mfd-pages.json` file stamp every 500 ms. If the file changed, it
rebuilds `_pages` through `MfdPageRenderer.BuildEffective` and invalidates the panel. This
lets the editor save and the open MFD panel update without restarting.

## Shared editor navigation

The editor has a top-level `引擎` menu:

```text
HUD 单元…
MFD 页面…
引擎功能…
```

The HUD unit window and MFD page window also have direct switch buttons. Both entries edit
the same underlying engine documents; `hud-config.json` remains untouched.


## User bindings and actions

`HudPageDocument` now also carries `bindings[]` and `actions[]` that map stable keys to
`hud-variables.json`. The editor exposes them through `MFD 页面… → 绑定/动作…`, and the
runtime resolves rows whose binding/action ids are not in the built-in registry through
`MfdUserBindingFactory`.

See `docs/engine-user-variables.md` for the full flow: variable → MFD row → custom HudUnit.

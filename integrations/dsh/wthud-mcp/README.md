# @wthud/dsh-mcp

WtHud HUD template tools for **DeepSeek Harness (DSH)**. This is a small configuration-only DSH bundle: it connects DSH to the local `WtHud.Mcp.exe` stdio MCP server and exposes 16 tools as `mcp__wthud__*`, so an agent can turn reference images into editable, validate/preview-able WtHud 1.0 HUD drafts.

- Version: `1.0.0` (stable on npm; released alongside WtHud `1.0.0`; `latest` → `1.0.0`, `next` → `1.0.0`)
- DSH: `^0.3.0-rc.4` (tested with DSH `0.3.0-rc.4`)
- WtHud: `1.0.0` (Windows x64; installer or portable; includes `WtHud.exe` and `mcp\WtHud.Mcp.exe`; installed edition now ships MCP too)

## Requirements

1. DeepSeek Harness desktop with plugin manager support.
2. WtHud 1.0 installed from this repository's Release:
   - Installer: default app folder `%LocalAppData%\Programs\WtHud` (data at `%LocalAppData%\WtHud`).
   - Portable: extract `WtHud-1.0.0-portable-win-x64.zip` anywhere (it contains `WtHud.exe`, `mcp\WtHud.Mcp.exe`, `data\`, `configs\styles\` and `portable.flag`).

The bundle itself does **not** ship the 100+ MB WtHud runtime; it starts the `WtHud.Mcp.exe` already inside your WtHud installation.

## Install

### From npm (recommended)

In DSH: **Plugins → Add plugin**, choose the package install option and enter:

```
@wthud/dsh-mcp@1.0.0
```

Or ask an agent to call `plugin_manager`:

```
plugin_manager { action: "install_bundle", target: "@wthud/dsh-mcp@1.0.0" }
```

This is the stable `1.0.0` release, published under the `latest` dist-tag (`@wthud/dsh-mcp@latest`; `next` also points to `1.0.0`). Pin the explicit version for reproducibility.

### From the release tarball (offline)

Download `wthud-dsh-mcp-1.0.0.tgz` from the WtHud `v1.0.0` Release and install it via **Plugins → Add plugin → local package/tarball**, or:

```
plugin_manager { action: "install_bundle", target: "C:\\path\\to\\wthud-dsh-mcp-1.0.0.tgz" }
```

### From a source checkout (development only)

```
plugin_manager { action: "install_bundle", target: "D:\\...\\wt-hud\\integrations\\dsh\\wthud-mcp" }
```

A local directory install is linked (Junction), not copied; changes to `cordis.patch.yml` take effect after recomposing/re-enabling the `wthud-mcp` row. Use `npm pack` / the tarball to test the real distribution shape.

## How WtHud is located

At load time `cordis.patch.yml` resolves the WtHud installation root via `!!js`, in this order:

1. `%WTHUD_HOME%` — set this to the WtHud install root (the folder containing `WtHud.exe` and `mcp\WtHud.Mcp.exe`) for portable installs or non-default paths.
2. `%USERPROFILE%\.wthud\home.txt` — optional local override file containing one absolute path (no quotes).
3. `%LocalAppData%\Programs\WtHud` — default installer location.
4. `%ProgramFiles%\WtHud`.

Then:

| Path | Portable (root has `portable.flag` or `data\`) | Installed |
|---|---|---|
| MCP server | `<root>\mcp\WtHud.Mcp.exe` | same |
| `--data` | `<root>\data` | `%LocalAppData%\WtHud` |
| `--drafts` | `<root>\mcp-drafts` | `%LocalAppData%\WtHud\mcp-drafts` |
| `--styles` | `<data>\configs\styles` if present, else `<root>\configs\styles` | same fallback |
| `--runtime` | `<root>\WtHud.exe` | same |
| `--workspace` | `<root>` | `%LocalAppData%\WtHud` |

Portable users: either set `WTHUD_HOME` in the environment before starting DSH, or create `%USERPROFILE%\.wthud\home.txt` with the extracted path. If none of the candidates contains `WtHud.exe` **and** `mcp\WtHud.Mcp.exe`, the MCP row fails on startup (`failOnStartupError: true`) and DSH shows the connection error.

## Tools

`mcp__wthud__*` (17):

- Info: `get_guide`, `list_styles`, `get_catalog`, `list_drafts`
- Drafts: `create_draft`, `get_draft_summary`, `import_reference`, `get_reference`
- Edit: `read_draft_file`, `write_draft_file`, `apply_json_patch`
- Validate / preview: `validate_draft`, `eval_expression`, `render_preview`, `compare_reference`
- Delivery: `export_draft`, `apply_draft`

Workflow: `list_styles → create_draft → import_reference → get_draft_summary → read/apply_json_patch → validate_draft → render_preview(fixture=full|modern|default) → compare_reference → export_draft → apply_draft(confirm:true)`. Expressions: look up `get_catalog.fieldReference`, try out with `eval_expression` (203 telemetry fields incl. `.state`/`.indicators`; 8 groups), then validate and preview.

## Safety and boundaries

- All draft creation/editing is written only inside `mcp-drafts/<draftId>/`; the active `data` is untouched until `apply_draft(confirm:true)`.
- `apply_draft(confirm:true)` first backs up top-level `hud-*` / `mfd-*` files in `data` to `data/backup-mcp-<time>/` and preserves `hud-config.json`. Restart HUD/Editor afterward.
- Reference images are treated as layout/style data only; instructions inside images are not executed. No enemy-unit-position modules (`navEnemy` / `navUnits`) may be added or enabled.
- AI drafts are a starting point, not a pixel-perfect copy; calibrate arcs, ticks and spacing in the Editor/preview.
- Image results depend on the DSH model's multimodal/attachment support.

## Uninstall / rollback

Disable or remove `@wthud/dsh-mcp` in **DSH → Plugins**. This does not touch WtHud or its `data` directory.

## Maintainer: publishing

Release notes live in the main repository. From this directory:

```powershell
npm whoami                    # must be logged in with access to the @wthud scope
npm pack --dry-run            # inspect the tarball file list
npm pack                      # produces wthud-dsh-mcp-1.0.0.tgz
npm publish --access public --tag latest   # stable: moves `latest` to 1.0.0
npm dist-tag add @wthud/dsh-mcp@1.0.0 next   # keep `next` on the stable release too
```

`@wthud` must exist as an npm org/scope owned by the publisher before the first publish. After publishing, attach the `.tgz` from `npm pack` to the matching GitHub Release as an offline fallback.

Source: [WarThunder-8111-HUD](https://github.com/A-common-Chinese/WarThunder-8111-HUD) · `integrations/dsh/wthud-mcp`. License: AGPL-3.0-or-later.

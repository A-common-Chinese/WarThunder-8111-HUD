#!/usr/bin/env python3
"""Local terrain-pool manager for WtHud.OfflineMap (optional module helper).

The converted rasters are derived from the user's own War Thunder installation and are NOT
shipped with WtHud.  This script orchestrates wrpl-acmi's terrain converter on the local
machine; it contains no game data and no converter code.

Commands:
  status [--pool DIR]               list cached maps, size, elevation range, total
  detect                            print the live battle map id (temp replay header)
  convert --ids all|id1,id2 ...     convert selected maps into the pool (incremental, resumable)

The same 'convert' command is what WtHud.OfflineMap runs on demand (autoConvert) when it
auto-detects a map that is not cached yet.  Configure paths in <data>\\terrain-pool.json,
in --config FILE, or via flags.  See README.md for the on-demand wiring.
"""
from __future__ import annotations

import argparse
import datetime as _dt
import json
import os
import re
import subprocess
import sys
import time
from pathlib import Path


def _default_data() -> Path:
    env = os.environ.get("WTHUD_DATA_DIR")
    if env:
        return Path(env).expanduser().resolve()
    home = Path.home() / ".wthud" / "home.txt"
    if home.exists():
        try:
            root = home.read_text(encoding="utf-8").strip().strip('"')
            if root:
                return (Path(root) / "data").resolve()
        except OSError:
            pass
    return (Path(os.environ.get("LOCALAPPDATA", str(Path.home()))) / "WtHud").resolve()


def _load_json(path: Path, default):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except Exception:
        return default


def _detect_game() -> str | None:
    """Best-effort War Thunder install discovery for a freshly unpacked TerrainKit (no manual path)."""
    cands: list[Path] = []
    for env in ("WT_GAME", "WAR_THUNDER_PATH", "WTHUD_WT_GAME"):
        if os.environ.get(env):
            cands.append(Path(os.environ[env]))
    try:
        import winreg
        for root, sub in (
            (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 236390"),
            (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 236390"),
            (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 236390"),
        ):
            try:
                with winreg.OpenKey(root, sub) as k:
                    loc, _ = winreg.QueryValueEx(k, "InstallLocation")
                    if loc:
                        cands.append(Path(loc))
            except OSError:
                pass
    except Exception:
        pass
    steam_roots = []
    if os.environ.get("ProgramFiles(x86)"):
        steam_roots.append(Path(os.environ["ProgramFiles(x86)"]) / "Steam")
    if os.environ.get("ProgramFiles"):
        steam_roots.append(Path(os.environ["ProgramFiles"]) / "Steam")
    steam_roots += [Path(r"D:\Steam"), Path(r"D:\SteamLibrary"), Path(r"E:\SteamLibrary")]
    for steam in steam_roots:
        cands.append(steam / "steamapps" / "common" / "War Thunder")
        vdf = steam / "steamapps" / "libraryfolders.vdf"
        try:
            text = vdf.read_text(encoding="utf-8", errors="ignore")
            for m in re.finditer(r'"path"\s+"([^"]+)"', text):
                lib = Path(m.group(1).replace("\\\\", "\\"))
                cands.append(lib / "steamapps" / "common" / "War Thunder")
        except OSError:
            pass
    for c in cands:
        try:
            if (c / "aces.vromfs.bin").exists():
                return str(c)
        except OSError:
            pass
    return None


def _config(args) -> dict:
    data = Path(args.data).resolve() if args.data else _default_data()
    cfg = {}
    cfg_dir: Path | None = None
    candidates = []
    if getattr(args, "config", None):
        candidates.append(Path(args.config))
    candidates += [data / "terrain-pool.json", Path(__file__).with_name("terrain-pool.json")]
    for c in candidates:
        if c.exists():
            got = _load_json(c, {})
            if isinstance(got, dict):
                cfg.update(got)
                cfg_dir = c.resolve().parent
                break
    # Relative paths in the kit's terrain-pool.json are relative to the kit (the config file).
    for key in ("python", "converter_dir", "catalog", "local_config", "pyooz", "wthud_exe"):
        value = cfg.get(key)
        if value and cfg_dir is not None and not Path(value).expanduser().is_absolute():
            cfg[key] = str((cfg_dir / value).resolve())
    for key in ("game", "python", "converter_dir", "catalog", "local_config", "pyooz"):
        v = getattr(args, key, None)
        if v:
            cfg[key] = v
    if not cfg.get("game") or not Path(cfg["game"]).exists():
        auto_game = _detect_game()
        if auto_game:
            cfg["game"] = auto_game
    if getattr(args, "resolution", None):
        cfg["resolution"] = args.resolution
    cfg["data"] = str(data)
    cfg["pool"] = str(Path(args.pool).resolve() if args.pool else Path(cfg.get("pool") or (data / "terrain")).resolve())
    cfg.setdefault("resolution", 4096)
    return cfg


def _read_meta(mapdir: Path) -> dict:
    meta = _load_json(mapdir / "metadata.json", {})
    out = meta.get("output", {}) if isinstance(meta.get("output"), dict) else {}
    cat = meta.get("catalog", {}) if isinstance(meta.get("catalog"), dict) else {}
    data_file = out.get("data_file") or (mapdir.name + ".data")
    data_path = mapdir / data_file
    try:
        bytes_on_disk = data_path.stat().st_size if data_path.exists() else 0
    except OSError:
        bytes_on_disk = 0
    return {
        "id": mapdir.name,
        "width": out.get("width"),
        "height": out.get("height"),
        "bytes": out.get("data_bytes") or bytes_on_disk,
        "minimum_m": out.get("minimum_m"),
        "maximum_m": out.get("maximum_m"),
        "sample_bounds_m": out.get("sample_bounds_m"),
        "bounds": [cat.get("map_coord0"), cat.get("map_coord1")],
        "sha256": out.get("data_sha256"),
        "status": meta.get("status", "ok"),
        "water_level": cat.get("water_level"),
        "format": meta.get("format_decoder_info", {}).get("heightmap_mode") if isinstance(meta.get("format_decoder_info"), dict) else None,
    }


def _pool_maps(pool: Path) -> list[Path]:
    maps = pool / "maps"
    if not maps.is_dir():
        return []
    return sorted([p for p in maps.iterdir() if p.is_dir() and (p / "metadata.json").exists()], key=lambda p: p.name.lower())


def _write_index(pool: Path) -> list[dict]:
    entries = [_read_meta(p) for p in _pool_maps(pool)]
    index = {
        "schema": 1,
        "kind": "wthud-terrain-pool",
        "generatedUtc": _dt.datetime.now(_dt.timezone.utc).isoformat(),
        "note": "Rasters derived from the local War Thunder installation; not for redistribution.",
        "maps": entries,
    }
    pool.mkdir(parents=True, exist_ok=True)
    (pool / "pool.json").write_text(json.dumps(index, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return entries


def _detect_map() -> str | None:
    """Same signal as WtHud.OfflineMap: %TEMP%\\__temp<aces pid>.wrpl header (levels/<id>.bin)."""
    try:
        import glob
        temp = Path(os.environ.get("TEMP") or os.environ.get("TMP") or ".")
        files = []
        try:
            out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq aces.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True, timeout=5)
            for line in out.stdout.splitlines():
                m = re.match(r'^\s*"aces\.exe"\s*,\s*"(\d+)"', line, re.I)
                if m:
                    files.append(temp / f"__temp{m.group(1)}.wrpl")
        except Exception:
            pass
        files += [Path(p) for p in glob.glob(str(temp / "__temp*.wrpl"))]
        for p in files:
            try:
                if not p.exists():
                    continue
                b = p.open("rb").read(8192)
                m = re.search(rb"levels/([A-Za-z0-9_\-]+)\.bin", b)
                if m:
                    return m.group(1).decode("ascii")
            except OSError:
                continue
    except Exception:
        pass
    return None


def cmd_status(args) -> int:
    cfg = _config(args)
    pool = Path(cfg["pool"])
    entries = _write_index(pool) if getattr(args, "write_index", False) else [_read_meta(p) for p in _pool_maps(pool)]
    print(f"pool: {pool}")
    print(f"maps: {len(entries)}")
    total = 0
    for e in entries:
        b = e.get("bytes") or 0
        total += b
        mn, mx = e.get("minimum_m"), e.get("maximum_m")
        elev = f"{mn:.0f}..{mx:.0f} m" if isinstance(mn, (int, float)) and isinstance(mx, (int, float)) else "?"
        print(f"  {e['id']:<28} {e.get('width')}x{e.get('height')}  {b / 1048576.0:5.1f} MiB  {elev}  {e.get('status')}")
    print(f"total: {total / 1048576.0:.1f} MiB ({total / 1073741824.0:.2f} GiB)")
    det = _detect_map()
    print(f"live detected map: {det or '(none)'}  (pool has it: {bool(det and det in [e['id'] for e in entries])})")
    print("manual override: data\\offline-map.json {\"map\":\"<id>|auto\"} or Ctrl+Alt+M in game")
    return 0


def cmd_detect(args) -> int:
    print(_detect_map() or "")
    return 0


def _run(cmd: list[str], cwd: Path, env: dict) -> int:
    print("+", " ".join(f'"{c}"' if " " in c else c for c in cmd), flush=True)
    proc = subprocess.Popen(cmd, cwd=str(cwd), env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    tail = []
    assert proc.stdout is not None
    for line in proc.stdout:
        line = line.rstrip("\r\n")
        tail.append(line)
        if len(tail) > 40:
            tail.pop(0)
        print("  " + line, flush=True)
    return proc.wait()


def cmd_convert(args) -> int:
    cfg = _config(args)
    pool = Path(cfg["pool"])
    game = Path(cfg["game"]).expanduser() if cfg.get("game") else None
    converter_dir = Path(cfg.get("converter_dir") or "").expanduser() if cfg.get("converter_dir") else None
    catalog_path = Path(cfg.get("catalog") or "").expanduser() if cfg.get("catalog") else None
    local_config = Path(cfg.get("local_config") or "").expanduser() if cfg.get("local_config") else None
    pyooz = Path(cfg.get("pyooz") or "").expanduser() if cfg.get("pyooz") else None
    python = cfg.get("python") or sys.executable
    resolution = int(cfg.get("resolution") or 4096)

    missing = [n for n, v in (("game", game), ("converter_dir", converter_dir), ("catalog", catalog_path), ("local_config", local_config)) if not v]
    if missing:
        print("terrain-pool config missing: " + ", ".join(missing) + "\n"
              "Set them in <data>\\terrain-pool.json (see terrain-pool.example.json), --config, or flags.", file=sys.stderr)
        return 2
    assert game and converter_dir and catalog_path and local_config
    for label, p in (("game", game), ("converter_dir", converter_dir), ("catalog", catalog_path)):
        if not p.exists():
            print(f"terrain-pool: {label} not found: {p}", file=sys.stderr)
            return 2
    batch = converter_dir / "batch.py"
    if not batch.exists():
        print(f"terrain-pool: converter batch.py not found under {converter_dir}", file=sys.stderr)
        return 2

    catalog = _load_json(catalog_path, None)
    if not isinstance(catalog, list):
        print(f"terrain-pool: catalog is not a list: {catalog_path}", file=sys.stderr)
        return 2
    by_id = {e.get("id"): e for e in catalog if isinstance(e, dict) and e.get("id")}
    raw = args.ids.strip()
    if raw.lower() in ("all", "*"):
        # 1.0.2: all maps (air + ground/naval + arcade + helicopter), not just is_air.
        ids = sorted(k for k, e in by_id.items() if e.get("exists"))
    elif raw.lower() == "air":
        ids = sorted(k for k, e in by_id.items() if e.get("is_air") and e.get("exists"))
    else:
        ids = [x.strip() for x in re.split(r"[,\s]+", raw) if x.strip()]
    unknown = [i for i in ids if i not in by_id]
    if unknown:
        print("terrain-pool: unknown map ids: " + ", ".join(unknown), file=sys.stderr)
        return 2
    if not ids:
        print("terrain-pool: no map ids selected", file=sys.stderr)
        return 2

    # 1) Extract level configs from the local aces.vromfs.bin (existing configs are kept).
    local_config.mkdir(parents=True, exist_ok=True)
    (local_config / "levels").mkdir(parents=True, exist_ok=True)
    existing = [p.stem for p in (local_config / "levels").glob("*.blkx")]
    want_configs = sorted(set(existing) | set(ids))
    sys.path.insert(0, str(converter_dir))
    if pyooz and pyooz.exists():
        sys.path.insert(0, str(pyooz))
    try:
        from game_configs import extract_level_configs
        # 1.0.2: all 167 maps exceed game_configs' 128-id per-call limit, and the
        # extractor rejects a levels/ dir containing ids outside the current call. Extract
        # each chunk into an empty temp dir, then copy the .blkx files into our cache.
        if len(want_configs) <= 128:
            extract_level_configs(game, want_configs, local_config)
        else:
            import tempfile, shutil
            for start in range(0, len(want_configs), 128):
                chunk = want_configs[start:start + 128]
                with tempfile.TemporaryDirectory(prefix="wthud-levelcfg-") as td:
                    out = Path(td)
                    extract_level_configs(game, chunk, out)
                    for src in (out / "levels").glob("*.blkx"):
                        shutil.copyfile(src, local_config / "levels" / src.name)
        print(f"level configs ready: {len(want_configs)} (requested {len(ids)})", flush=True)
    except Exception as exc:
        print(f"terrain-pool: level-config extraction failed: {exc}", file=sys.stderr)
        return 3

    # 2) Work catalog: make source_path/config_path point at this machine's current paths.
    work = []
    for e in catalog:
        if not isinstance(e, dict) or not e.get("id"):
            continue
        c = dict(e)
        if c.get("exists"):
            c["source_path"] = str(game / "levels" / f"{c['id']}.bin")
            c["config_path"] = str(local_config / "levels" / f"{c['id']}.blkx")
        work.append(c)
    pool.mkdir(parents=True, exist_ok=True)
    workcat = pool / ".terrain-pool-catalog.json"
    workcat.write_text(json.dumps(work, ensure_ascii=False), encoding="utf-8")

    # 3) Run wrpl-acmi's converter for the selected maps, into the pool.
    env = dict(os.environ)
    if pyooz and pyooz.exists():
        env["PYTHONPATH"] = str(pyooz) + (os.pathsep + env["PYTHONPATH"] if env.get("PYTHONPATH") else "")
    env.setdefault("PYTHONUTF8", "1")
    cmd = [python, str(batch), "--output", str(pool), "--catalog", str(workcat),
           "--ids", ",".join(ids), "--resolution", str(resolution)]
    if not args.no_resume:
        cmd.append("--resume")
    rc = _run(cmd, converter_dir, env)
    if rc != 0:
        print(f"terrain-pool: converter exit={rc}", file=sys.stderr)
        return rc

    entries = _write_index(pool)
    have = {e["id"] for e in entries}
    missing_out = [i for i in ids if i not in have]
    print(f"pool: {pool}  maps={len(entries)}  requested={len(ids)}  missing={missing_out or 'none'}")
    for e in entries:
        if e["id"] in ids:
            print(f"  {e['id']:<28} {e.get('width')}x{e.get('height')}  {(e.get('bytes') or 0) / 1048576.0:.1f} MiB")
    return 0 if not missing_out else 4


# ---------------------------------------------------------------- incremental MFD selection menu
MFD_ROOT_ID = "000000000000.00000000"


def _find_wthud(cfg: dict) -> Path | None:
    cand = cfg.get("wthud_exe") or os.environ.get("WTHUD_EXE")
    if cand and Path(cand).exists():
        return Path(cand)
    p = Path(cfg["data"]).parent / "WtHud.exe"
    return p if p.exists() else None


def _ensure_terrain_map_var(data: Path) -> None:
    """Seed terrain MFD variables when the menu is installed (never overwrite a user choice).

    terrain_map=auto + terrain-impact warning defaults + offline map hotkey:
      terrain_impact_enabled=true, terrain_impact_lead_s=5, terrain_impact_clearance_m=50,
      offline_map_hotkey=<offline-map.json hotkey, default Ctrl+Alt+M>
    The incremental HUD overlay (Cross unit) and the HUD/companion read these same variables.
    """
    path = data / "hud-variables.json"
    root = _load_json(path, None) if path.exists() else None
    if not isinstance(root, dict):
        root = {}
    if not isinstance(root.get("variables"), dict):
        root["variables"] = {}
    changed = False
    # Seed the offline-map hotkey from the current offline-map.json value (default Ctrl+Alt+M);
    # the MFD key row edits offline_map_hotkey, which becomes authoritative when present.
    om = _load_json(data / "offline-map.json", None)
    hotkey_default = "Ctrl+Alt+M"
    if isinstance(om, dict) and "hotkey" in om:
        raw_hotkey = om.get("hotkey")
        hotkey_default = raw_hotkey.strip() if isinstance(raw_hotkey, str) else ""
    defaults = [
        ("terrain_map", {"type": "text", "value": "auto"}),
        ("terrain_impact_enabled", {"type": "bool", "value": "true"}),
        ("terrain_impact_lead_s", {"type": "number", "value": "5"}),
        ("terrain_impact_clearance_m", {"type": "number", "value": "50"}),
        ("offline_map_hotkey", {"type": "text", "value": hotkey_default}),
    ]
    for name, record in defaults:
        if not any(k.lower() == name.lower() for k in root["variables"]):
            root["variables"][name] = record
            changed = True
    if changed:
        root.setdefault("schemaVersion", 1)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(root, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def _merge_fingerprint_pack(pool: Path) -> int:
    """Merge an optional shipped fingerprint-pack.json (small learned map signatures; no terrain
    assets) into <pool>/map-signatures.json, adding only missing keys.  Never overwrites local
    learning.  Returns the number of entries added."""
    src = Path(__file__).resolve().with_name("fingerprint-pack.json")
    if not src.exists():
        return 0
    pack = _load_json(src, {})
    dst_path = pool / "map-signatures.json"
    dst = _load_json(dst_path, {}) if dst_path.exists() else {}
    if not isinstance(dst, dict):
        dst = {}
    added = 0
    for section in ("signatures", "airfields"):
        inc = pack.get(section) if isinstance(pack.get(section), dict) else {}
        cur = dst.get(section) if isinstance(dst.get(section), dict) else {}
        for k, v in inc.items():
            if isinstance(v, str) and v and k not in cur:
                cur[k] = v
                added += 1
        dst[section] = cur
    dst.setdefault("version", 1)
    dst["note"] = "Learned/seeded map_info+map_obj fingerprints -> map id. Local only; no game assets."
    dst["updatedUtc"] = _dt.datetime.now(_dt.timezone.utc).isoformat()
    pool.mkdir(parents=True, exist_ok=True)
    dst_path.write_text(json.dumps(dst, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return added


def build_mfd_document(map_ids: list[str]) -> dict:
    """Standard HudPageDocument fragment: official root id + incremental pages/bindings/actions only."""
    ids = sorted(set(map_ids), key=str.lower)
    actions = [{"key": "terrain.set.auto", "variable": "terrain_map", "kind": "Set", "value": "auto"}]
    select_items = [{
        "id": "terrain.select.auto", "labelKey": "row.terrain.auto",
        "labelText": "自动识别（按已学指纹）", "kind": "Action", "actionId": "terrain.set.auto",
    }]
    for mid in ids:
        key = "terrain.set." + mid
        actions.append({"key": key, "variable": "terrain_map", "kind": "Set", "value": mid})
        select_items.append({
            "id": "terrain.select." + mid, "labelKey": "row.terrain.map." + mid,
            "labelText": mid, "kind": "Action", "actionId": key,
        })
    return {
        "schemaVersion": 1,
        "id": MFD_ROOT_ID,
        "controls": [],
        "remarks": {
            "terrain_map": "地形地图选择（auto=按已学指纹自动识别；显式地图 id=手动覆盖并记住）",
            "terrain_impact_enabled": "地形撞击告警开关（独立于 PULL UP；大 Cross 快速闪烁，不给规避方向）",
            "terrain_impact_lead_s": "地形撞击基础提前量 n（秒，2–20，默认 5）；实际阈值按 TAS 动态加大：超过 600 km/h 每 100 km/h +0.35 s（n=5 时 900→6.05 s，1200→7.1 s）",
            "terrain_impact_clearance_m": "地形撞击安全余量 Δ（米，默认 50；高于 Δ 时提前预警，已低于 Δ 时按实际撞地 AGL<=0 判断）",
            "offline_map_hotkey": "离线地图手动切换热键（默认 Ctrl+Alt+M；清空 = 关闭热键；OfflineMap 实时读取）",
        },
        "pages": [
            {
                "id": "terrain.menu",
                "titleKey": "page.terrain", "titleText": "地形地图",
                "menuKey": "page.terrain", "menuText": "地形地图",
                "menuHintKey": "menu.hint.custompage",
                "items": [
                    {"id": "terrain.menu.select", "labelKey": "row.terrain.select", "labelText": "选择地图",
                     "kind": "Submenu", "subPageId": "terrain.select"},
                    {"id": "terrain.menu.current", "labelKey": "row.terrain.current", "labelText": "当前选择",
                     "kind": "ReadOnly", "bindingKey": "terrain.current"},
                    {"id": "terrain.menu.reset", "labelKey": "row.terrain.auto", "labelText": "恢复自动识别",
                     "kind": "Action", "actionId": "terrain.set.auto"},
                    {"id": "terrain.impact.enabled", "labelKey": "row.terrain.impact.enabled",
                     "labelText": "地形撞击告警", "kind": "Toggle", "bindingKey": "terrain.impact.enabled"},
                    {"id": "terrain.impact.lead", "labelKey": "row.terrain.impact.lead",
                     "labelText": "预测提前量 n", "kind": "Number", "bindingKey": "terrain.impact.lead",
                     "unit": " s", "step": 1, "min": 2, "max": 20},
                    {"id": "terrain.impact.clearance", "labelKey": "row.terrain.impact.clearance",
                     "labelText": "安全余量 Δ", "kind": "Number", "bindingKey": "terrain.impact.clearance",
                     "unit": " m", "step": 5, "min": 0, "max": 300},
                    {"id": "terrain.menu.hotkey", "labelKey": "row.terrain.hotkey",
                     "labelText": "离线地图快捷键", "kind": "KeyBinding", "bindingKey": "terrain.hotkey"},
                ],
            },
            {
                "id": "terrain.select",
                "titleKey": "page.terrain.select", "titleText": "选择地图",
                "menuKey": "page.terrain.select", "menuText": "选择地图",
                "menuHintKey": "menu.hint.custompage", "parentTitleKey": "地形地图",
                "items": select_items,
            },
        ],
        "bindings": [
            {"key": "terrain.current", "variable": "terrain_map", "kind": "ReadOnly", "expression": "terrain_map"},
            {"key": "terrain.impact.enabled", "variable": "terrain_impact_enabled", "kind": "Toggle"},
            {"key": "terrain.impact.lead", "variable": "terrain_impact_lead_s", "kind": "Number",
             "min": 2, "max": 20, "step": 1},
            {"key": "terrain.impact.clearance", "variable": "terrain_impact_clearance_m", "kind": "Number",
             "min": 0, "max": 300, "step": 5},
            {"key": "terrain.hotkey", "variable": "offline_map_hotkey", "kind": "KeyBinding",
             "value": "Ctrl+Alt+M"},
        ],
        "actions": actions,
    }


def _overlay_dir() -> Path | None:
    """Locate the bundled official extras-only incremental HUD overlay (terrain-impact Cross).

    Kit layout: <kit>/incremental/terrain-impact/.  Repo run:
    wt-hud/tools/terrain-pool/terrain_pool.py -> wt-hud/configs/incremental/terrain-impact/.
    """
    here = Path(__file__).resolve().parent
    for cand in (
        here / "incremental" / "terrain-impact",
        here.parent.parent / "configs" / "incremental" / "terrain-impact",
        here / "configs" / "incremental" / "terrain-impact",
    ):
        if (cand / "hud-units.json").exists():
            return cand
    return None


def cmd_mfd(args) -> int:
    cfg = _config(args); data = Path(cfg["data"]); pool = Path(cfg["pool"])
    ids = [p.name for p in _pool_maps(pool)]
    doc = build_mfd_document(ids)
    out = Path(args.out).resolve() if getattr(args, "out", None) else (data / "mfd-terrain.json")
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"wrote {out}  maps={len(ids)}  page=terrain.menu -> subpage=terrain.select + 地形撞击告警开关/数值")
    if getattr(args, "install", False):
        _ensure_terrain_map_var(data)
        exe = _find_wthud(cfg)
        if not exe:
            print("WtHud.exe not found beside data dir; import manually: WtHud.exe mfdimport <mfd-terrain.json> <data>")
            return 3
        rc = subprocess.call([str(exe), "mfdimport", str(out), str(data)])
        if rc == 0:
            print("MFD menu installed (merged incrementally; backup-mfd-* archived by WtHud); terrain_map + terrain_impact_* variables seeded if absent.")
        else:
            print(f"mfdimport failed rc={rc}", file=sys.stderr)
            return rc
        # Official incremental HUD layout (extras-only overlay): Cross alert unit + its variables.
        # Installed together with the terrain MFD menu by default; --no-overlay skips it.
        if getattr(args, "no_overlay", False):
            print("official incremental HUD overlay skipped (--no-overlay).")
            return 0
        overlay = _overlay_dir()
        if overlay is None:
            print("official incremental HUD overlay not found (skipped; install manually: WtHud.exe overlayimport <dir> <data>)", file=sys.stderr)
            return 0
        print(f"同时合并官方增量 HUD 布局：{overlay.name}（extras-only；地形撞击 Cross；按 ID 合并；--no-overlay 可跳过）…")
        rc2 = subprocess.call([str(exe), "overlayimport", str(overlay), str(data)])
        if rc2 != 0:
            print(f"overlayimport failed rc={rc2} (MFD menu itself is installed; re-run WtHud.exe overlayimport \"{overlay}\" \"{data}\")", file=sys.stderr)
        return rc2
    print("not installed (生成文件；加 --install 合并到 mfd-pages.json + 官方增量 HUD overlay；或编辑器「导入 MFD…」)")
    return 0


def cmd_first_run(args) -> int:
    cfg = _config(args); data = Path(cfg["data"]); pool = Path(cfg["pool"])
    catalog = _load_json(Path(cfg["catalog"]), []) if cfg.get("catalog") else []
    # 1.0.2: default is every map with terrain (ground/naval maps also host aircraft).
    all_ids = sorted(e["id"] for e in catalog if isinstance(e, dict) and e.get("exists"))
    air_ids = sorted(e["id"] for e in catalog if isinstance(e, dict) and e.get("is_air") and e.get("exists"))
    raw_ids = (getattr(args, "ids", None) or "all").strip()
    if raw_ids.lower() in ("all", "*"):
        selected_ids = all_ids
    elif raw_ids.lower() == "air":
        selected_ids = air_ids
    else:
        selected_ids = [x.strip() for x in re.split(r"[,\s]+", raw_ids) if x.strip()]
    have = {p.name for p in _pool_maps(pool)}
    missing = [i for i in selected_ids if i not in have]
    state_path = pool / "first-run.json"
    pool.mkdir(parents=True, exist_ok=True)
    state = {
        "updatedUtc": _dt.datetime.now(_dt.timezone.utc).isoformat(),
        "total": len(selected_ids), "converted": len([i for i in selected_ids if i in have]), "missing": len(missing),
        "pool": str(pool),
    }
    print("=" * 64)
    print("WtHud TerrainKit · 首次运行：先在游戏外转换地图")
    print("=" * 64)
    print(f"War Thunder : {cfg.get('game') or '(未配置 terrain-pool.json game)'}")
    print(f"地形缓存    : {pool}")
    print(f"已转换      : {len([i for i in selected_ids if i in have])} / {len(selected_ids)}   缺 {len(missing)} 张")
    print(f"首次使用请先在这里把全部地形转换好（{len(all_ids)} 张：空战/陆战/海战/街机/直升机，约 4–5 GB，4096；会读本机游戏文件，不上传/不随包分发）。")
    print("对局中 OfflineMap 不会自动开始转换；菜单里选了未转换的图只会提示缺图。陆战/海战对局里的飞机也会用到地形底图。")
    if args.skip:
        state["status"] = "skipped"
        state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        print("已跳过转换（下次启动仍会提醒）。")
        return 0
    if not missing:
        state["status"] = "done"
        state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        _merge_fingerprint_pack(pool)
        print("地图已全部转换；生成/安装 MFD 选择菜单…")
        ns = argparse.Namespace(data=str(data), pool=str(pool), config=getattr(args, "config", None),
                                out=None, install=True, no_overlay=getattr(args, "no_overlay", False))
        return cmd_mfd(ns)
    if not args.yes:
        if not sys.stdin.isatty():
            state["status"] = "prompted"
            state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
            print("非交互终端：加 --yes 开始转换，或加 --skip 跳过（仍会提醒）。")
            return 2
        try:
            ans = input("现在开始把缺失地图全部转换？[Enter=开始 / n=跳过] ").strip().lower()
        except EOFError:
            ans = "n"
        if ans in ("n", "no", "skip"):
            state["status"] = "skipped"
            state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
            print("已跳过；下次启动会再次提醒。")
            return 0
    state["status"] = "running"
    state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    cmd = [sys.executable, str(Path(__file__).resolve()), "convert", "--ids", raw_ids or "all",
           "--data", str(data), "--pool", str(pool)]
    if getattr(args, "config", None):
        cmd += ["--config", args.config]
    if getattr(args, "resolution", None):
        cmd += ["--resolution", str(args.resolution)]
    rc = subprocess.call(cmd)
    have2 = {p.name for p in _pool_maps(pool)}
    missing2 = [i for i in selected_ids if i not in have2]
    state["status"] = "done" if (rc == 0 and not missing2) else ("partial" if len(have2 - have) > 0 or len([i for i in selected_ids if i in have2]) > 0 else "failed")
    state["exitCode"] = rc
    state["converted"] = len([i for i in selected_ids if i in have2])
    state["missing"] = len(missing2)
    if missing2:
        state["failedIds"] = missing2
    state["updatedUtc"] = _dt.datetime.now(_dt.timezone.utc).isoformat()
    state_path.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    converted_now = len([i for i in selected_ids if i in have2])
    if rc != 0 and converted_now == 0:
        print(f"转换未完成 (rc={rc}); 可重跑 first-run --yes 续跑。", file=sys.stderr)
        return rc
    if missing2:
        # One or two maps can be unsupported by the converter (e.g. arcade_phiphi_crater render_mesh
        # format error).  Do not abort the whole first-run setup: install the menu for everything
        # that did convert and list the failed ids for a later retry.
        print(f"注意：{len(missing2)} 张地图转换失败，其余 {converted_now} 张继续完成首次设置：")
        for mid in missing2:
            print(f"  FAILED {mid}")
        print("可稍后重跑 first-run --yes 重试；这些图在菜单里不会出现，缺图只会报 not cached。")
    added = _merge_fingerprint_pack(pool)
    if added:
        print(f"fingerprint-pack merged: +{added} signature entries (local learning is never overwritten)")
    print("地图转换完成；生成/安装 MFD 选择菜单…")
    ns = argparse.Namespace(data=str(data), pool=str(pool), config=getattr(args, "config", None),
                            out=None, install=True, no_overlay=getattr(args, "no_overlay", False))
    return cmd_mfd(ns)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="WtHud local terrain-pool manager")
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("status", "detect", "convert", "mfd", "first-run"):
        p = sub.add_parser(name)
        p.add_argument("--data", help="WtHud data dir (default: WTHUD_DATA_DIR / home.txt / %%LocalAppData%%\\WtHud)")
        p.add_argument("--pool", help="terrain pool root (default: <data>/terrain)")
        p.add_argument("--config", help="terrain-pool.json path")
    p = sub.choices["status"]
    p.add_argument("--write-index", action="store_true", help="also rewrite pool.json")
    p = sub.choices["convert"]
    p.add_argument("--ids", required=True, help="'all', 'air', or comma/space separated map ids")
    p.add_argument("--resolution", type=int, help="raster resolution (default: config or 4096)")
    p.add_argument("--no-resume", action="store_true", help="do not pass --resume to the converter")
    for key in ("game", "python", "converter_dir", "catalog", "local_config", "pyooz"):
        p.add_argument("--" + key.replace("_", "-"), dest=key)
    p = sub.choices["mfd"]
    p.add_argument("--install", action="store_true", help="merge into data\\mfd-pages.json via WtHud.exe mfdimport (+ official incremental HUD overlay)")
    p.add_argument("--no-overlay", action="store_true", help="with --install: skip the official incremental HUD overlay (terrain-impact Cross)")
    p.add_argument("--out", help="output MFD JSON (default: <data>/mfd-terrain.json)")
    p = sub.choices["first-run"]
    p.add_argument("--yes", action="store_true", help="non-interactive: start converting all missing maps")
    p.add_argument("--skip", action="store_true", help="skip conversion for now (reminded again next launch)")
    p.add_argument("--resolution", type=int, help="raster resolution (default: config or 4096)")
    p.add_argument("--ids", help="optional subset for testing (default: all maps: air+ground+naval+arcade+heli)")
    p.add_argument("--no-overlay", action="store_true", help="skip the official incremental HUD overlay when installing the MFD menu")
    args = ap.parse_args(argv)
    if args.cmd == "status":
        return cmd_status(args)
    if args.cmd == "detect":
        return cmd_detect(args)
    if args.cmd == "mfd":
        return cmd_mfd(args)
    if args.cmd == "first-run":
        return cmd_first_run(args)
    return cmd_convert(args)


if __name__ == "__main__":
    sys.exit(main())

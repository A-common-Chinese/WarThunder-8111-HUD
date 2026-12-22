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


def _config(args) -> dict:
    data = Path(args.data).resolve() if args.data else _default_data()
    cfg = {}
    candidates = []
    if getattr(args, "config", None):
        candidates.append(Path(args.config))
    candidates += [data / "terrain-pool.json", Path(__file__).with_name("terrain-pool.json")]
    for c in candidates:
        if c.exists():
            got = _load_json(c, {})
            if isinstance(got, dict):
                cfg.update(got)
                break
    for key in ("game", "python", "converter_dir", "catalog", "local_config", "pyooz"):
        v = getattr(args, key, None)
        if v:
            cfg[key] = v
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
    if raw.lower() in ("all", "air", "*"):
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
        extract_level_configs(game, want_configs, local_config)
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
        if c.get("is_air") and c.get("exists"):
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


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="WtHud local terrain-pool manager")
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("status", "detect", "convert"):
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
    args = ap.parse_args(argv)
    if args.cmd == "status":
        return cmd_status(args)
    if args.cmd == "detect":
        return cmd_detect(args)
    return cmd_convert(args)


if __name__ == "__main__":
    sys.exit(main())

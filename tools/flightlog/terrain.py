# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 A-common-Chinese
"""Offline-terrain RALT enrichment for FlightLog (policy B: native radio first).

When WtHud's flight log carries a map fingerprint (``map_info`` + ``map_af``, recorded from the
OfflineMap companion feed) and own-ship map coordinates (``map_x``/``map_y``), FlightLog can
identify the map against the user's installed ``<data>\\terrain\\map-signatures.json`` and sample
the installed terrain raster at the aircraft's position.  That terrain-derived AGL is written to
``ralt_m`` **only for samples whose native radio altitude is missing**; a native radio reading is
always kept as-is (it is more accurate).  Old logs without fingerprint fields are untouched.

The raster format and lookup rules intentionally mirror OfflineMap's ``TerrainStore`` /
``MapSignatureStore``: int16 little-endian heightmap in metres, bilinear at
``col = x*W-0.5, row = y*H-0.5``; fingerprint resolution = exact airfield -> runway -> info-only
when unambiguous.  Unknown/ambiguous fingerprints never guess.
"""

from __future__ import annotations

import json
import math
import os
import sys
from array import array
from typing import Any, Dict, List, Optional, Sequence, Tuple


# ---------------------------------------------------------------------------
# small helpers
# ---------------------------------------------------------------------------

def _finite(value: Any) -> Optional[float]:
    if isinstance(value, bool) or value is None:
        return None
    try:
        out = float(value)
    except (TypeError, ValueError):
        return None
    return out if math.isfinite(out) else None


def _text(value: Any) -> Optional[str]:
    if isinstance(value, str):
        value = value.strip()
        return value or None
    return None


def runway_signature(af_sig: Optional[str]) -> Optional[str]:
    """Runway-only prefix of an airfield signature (stable across mission modes)."""
    if not af_sig:
        return None
    head = af_sig.split(";bp:", 1)[0]
    if head.startswith("af:") and len(head) > 3:
        return head
    return None


# ---------------------------------------------------------------------------
# learned fingerprints (terrain/map-signatures.json)
# ---------------------------------------------------------------------------

class MapSignatures:
    """Read-only view of OfflineMap's learned map fingerprints (v2 entries + v1 fallback)."""

    def __init__(self, entries: Optional[List[Dict[str, Any]]] = None,
                 ambiguous: Optional[Sequence[str]] = None, note: str = "") -> None:
        self.entries: List[Dict[str, Any]] = entries or []
        self.ambiguous = set(ambiguous or [])
        self.note = note

    @classmethod
    def load(cls, path: str) -> "MapSignatures":
        if not os.path.isfile(path):
            return cls(note="map-signatures.json 不存在")
        try:
            with open(path, "r", encoding="utf-8-sig") as fh:
                root = json.load(fh)
        except (OSError, ValueError) as exc:
            return cls(note="map-signatures.json 无法读取: %s" % exc)
        if not isinstance(root, dict):
            return cls(note="map-signatures.json 格式不对")
        ambiguous = [a for a in (root.get("ambiguous") or []) if isinstance(a, str) and a.strip()]
        entries: List[Dict[str, Any]] = []
        raw_entries = root.get("entries")
        if isinstance(raw_entries, list):
            for item in raw_entries:
                if not isinstance(item, dict):
                    continue
                map_id = _text(item.get("mapId"))
                if not map_id:
                    continue
                info = _text(item.get("info"))
                af = _text(item.get("airfield"))
                rw = _text(item.get("runway")) or runway_signature(af)
                entries.append({"mapId": map_id, "info": info, "airfield": af, "runway": rw})
        else:
            # v1 flat tables: airfields{layout->map}, signatures{info->map}
            if isinstance(root.get("airfields"), dict):
                for af, map_id in root["airfields"].items():
                    if isinstance(af, str) and isinstance(map_id, str) and map_id.strip():
                        entries.append({"mapId": map_id.strip(), "info": None, "airfield": af,
                                        "runway": runway_signature(af)})
            if isinstance(root.get("signatures"), dict):
                for info, map_id in root["signatures"].items():
                    if isinstance(info, str) and isinstance(map_id, str) and map_id.strip():
                        entries.append({"mapId": map_id.strip(), "info": info, "airfield": None,
                                        "runway": None})
        return cls(entries=entries, ambiguous=ambiguous, note="")

    def lookup(self, info: Optional[str], af: Optional[str]) -> Tuple[Optional[str], str]:
        """Return (map_id or None, reason).  Mirrors MapSignatureStore.Lookup."""
        info = _text(info)
        af = _text(af)
        if af is not None:
            hits = [e for e in self.entries if e.get("airfield") == af]
            how = "airfield"
            if not hits:
                rw = runway_signature(af)
                if rw is not None:
                    hits = [e for e in self.entries if e.get("runway") == rw]
                    how = "runway"
            if hits:
                picked = self._pick(hits, info)
                return (picked, how if picked else "ambiguous")
            # A layout was present but matches nothing learned: never guess from info alone.
            return None, "layout-unknown"
        if info is None or info in self.ambiguous:
            return None, "ambiguous" if info in self.ambiguous else "no-fingerprint"
        hits = [e for e in self.entries if e.get("info") == info]
        if not hits:
            return None, "info-unknown"
        maps = {e["mapId"] for e in hits}
        return (next(iter(maps)), "info") if len(maps) == 1 else (None, "ambiguous")

    @staticmethod
    def _pick(hits: Sequence[Dict[str, Any]], info: Optional[str]) -> Optional[str]:
        maps = {e["mapId"] for e in hits}
        if len(maps) == 1:
            return next(iter(maps))
        if info is not None:
            filtered = [e for e in hits if e.get("info") == info]
            if filtered:
                fmaps = {e["mapId"] for e in filtered}
                if len(fmaps) == 1:
                    return next(iter(fmaps))
        return None


# ---------------------------------------------------------------------------
# terrain raster (same format as OfflineMap TerrainStore)
# ---------------------------------------------------------------------------

class TerrainRaster:
    def __init__(self, map_id: str, width: int, height: int, data: array,
                 min_m: Optional[float] = None, max_m: Optional[float] = None) -> None:
        self.map_id = map_id
        self.width = width
        self.height = height
        self._data = data
        self.min_m = min_m
        self.max_m = max_m

    @classmethod
    def load(cls, terrain_root: str, map_id: str) -> "TerrainRaster":
        folder = os.path.join(terrain_root, "maps", map_id)
        meta_path = os.path.join(folder, "metadata.json")
        if not os.path.isfile(meta_path):
            raise FileNotFoundError("terrain metadata not found: " + meta_path)
        with open(meta_path, "r", encoding="utf-8-sig") as fh:
            meta = json.load(fh)
        output = meta.get("output") if isinstance(meta, dict) else None
        if not isinstance(output, dict):
            raise ValueError("metadata missing output: " + map_id)
        width = int(output.get("width") or 0)
        height = int(output.get("height") or 0)
        data_file = output.get("data_file") or (map_id + ".data")
        data_path = os.path.join(folder, str(data_file))
        if width <= 0 or height <= 0:
            raise ValueError("bad raster size: %dx%d" % (width, height))
        if not os.path.isfile(data_path):
            raise FileNotFoundError("terrain data not found: " + data_path)
        actual = os.path.getsize(data_path)
        expect = width * height * 2
        if actual != expect:
            raise ValueError("terrain raster size mismatch: %d bytes, expected %d (%dx%d int16)"
                             % (actual, expect, width, height))
        with open(data_path, "rb") as fh:
            raw = fh.read()
        values = array("h")
        values.frombytes(raw)
        if sys.byteorder != "little":
            values.byteswap()
        min_m = _finite(output.get("minimum_m"))
        max_m = _finite(output.get("maximum_m"))
        return cls(map_id, width, height, values, min_m, max_m)

    def sample(self, x: float, y: float) -> float:
        """Bilinear sample; col = x*W-0.5, row = y*H-0.5 (no flip), same as OfflineMap."""
        w, h = self.width, self.height
        c = min(max(x * w - 0.5, 0.0), w - 1.0)
        r = min(max(y * h - 0.5, 0.0), h - 1.0)
        c0 = int(math.floor(c))
        r0 = int(math.floor(r))
        c1 = min(w - 1, c0 + 1)
        r1 = min(h - 1, r0 + 1)
        fc = c - c0
        fr = r - r0
        a = self._data[r0 * w + c0]
        b = self._data[r0 * w + c1]
        d = self._data[r1 * w + c0]
        e = self._data[r1 * w + c1]
        return a * (1 - fc) * (1 - fr) + b * fc * (1 - fr) + d * (1 - fc) * fr + e * fc * fr


# ---------------------------------------------------------------------------
# locating the installed offline terrain
# ---------------------------------------------------------------------------

def terrain_root_candidates(terrain_dir: Optional[str] = None,
                            hud_dir: Optional[str] = None) -> List[str]:
    out: List[str] = []

    def add(path: Optional[str]) -> None:
        if not path:
            return
        try:
            full = os.path.abspath(os.path.expanduser(str(path)))
        except (OSError, ValueError):
            return
        if full not in out:
            out.append(full)

    if terrain_dir:
        add(terrain_dir)
        add(os.path.join(terrain_dir, "terrain"))
    if hud_dir:
        add(os.path.join(hud_dir, "terrain"))
        add(os.path.join(hud_dir, "data", "terrain"))
        add(hud_dir)
    env = os.environ.get("WTHUD_TERRAIN_DIR")
    if env:
        add(env)
    env = os.environ.get("WTHUD_DATA_DIR")
    if env:
        add(os.path.join(env, "terrain"))
    local = os.environ.get("LOCALAPPDATA")
    if local:
        # Installed WtHud keeps its data (and optional TerrainKit output) under %LocalAppData%\WtHud.
        add(os.path.join(local, "WtHud", "terrain"))
        add(os.path.join(local, "WtHud", "data", "terrain"))
    if getattr(sys, "frozen", False):
        exe_dir = os.path.dirname(os.path.abspath(sys.executable))
        add(os.path.join(exe_dir, "data", "terrain"))
        add(os.path.join(exe_dir, "terrain"))
        add(os.path.join(os.path.dirname(exe_dir), "data", "terrain"))
        add(os.path.join(os.path.dirname(exe_dir), "terrain"))
        # tools zip extracted one or two levels below the WtHud folder (common: <WtHud>\tools\...)
        add(os.path.join(os.path.dirname(os.path.dirname(exe_dir)), "data", "terrain"))
        add(os.path.join(os.path.dirname(os.path.dirname(exe_dir)), "terrain"))
    here = os.path.dirname(os.path.abspath(__file__))
    add(os.path.join(here, "data", "terrain"))
    add(os.path.join(os.path.dirname(here), "data", "terrain"))
    add(os.path.join(os.path.dirname(os.path.dirname(here)), "data", "terrain"))
    try:
        cwd = os.getcwd()
    except OSError:
        cwd = ""
    if cwd:
        add(os.path.join(cwd, "data", "terrain"))
        add(os.path.join(cwd, "terrain"))
    return out


def _has_map(root: str) -> bool:
    maps = os.path.join(root, "maps")
    if not os.path.isdir(maps):
        return False
    try:
        for name in os.listdir(maps):
            if os.path.isfile(os.path.join(maps, name, "metadata.json")):
                return True
    except OSError:
        return False
    return False


class TerrainContext:
    """Installed offline terrain + learned fingerprints, with lazy raster cache."""

    def __init__(self, root: Optional[str] = None) -> None:
        self.root = root or ""
        self.available = False
        self.signatures = MapSignatures()
        self.notes: List[str] = []
        self._rasters: Dict[str, Optional[TerrainRaster]] = {}
        self._raster_errors: Dict[str, str] = {}

    @classmethod
    def discover(cls, terrain_dir: Optional[str] = None,
                 hud_dir: Optional[str] = None) -> "TerrainContext":
        ctx = cls()
        for root in terrain_root_candidates(terrain_dir, hud_dir):
            if _has_map(root):
                ctx.root = root
                ctx.available = True
                break
        if not ctx.available:
            return ctx
        sig_path = os.path.join(ctx.root, "map-signatures.json")
        ctx.signatures = MapSignatures.load(sig_path)
        if ctx.signatures.note:
            ctx.notes.append(ctx.signatures.note)
        return ctx

    def lookup(self, info: Optional[str], af: Optional[str]) -> Tuple[Optional[str], str]:
        if not self.available:
            return None, "terrain-not-installed"
        return self.signatures.lookup(info, af)

    def raster(self, map_id: str) -> Optional[TerrainRaster]:
        if map_id in self._rasters:
            return self._rasters[map_id]
        try:
            raster: Optional[TerrainRaster] = TerrainRaster.load(self.root, map_id)
        except (OSError, ValueError, KeyError) as exc:
            raster = None
            self._raster_errors[map_id] = str(exc)
        self._rasters[map_id] = raster
        return raster


# ---------------------------------------------------------------------------
# enrichment (policy B: native radio first; terrain fills only missing ralt)
# ---------------------------------------------------------------------------

def _enrich_one(samples: Sequence[Dict[str, Any]], ctx: TerrainContext,
                seed_info: Optional[str] = None, seed_af: Optional[str] = None) -> Dict[str, Any]:
    """Enrich one flight's samples in place.  Fingerprint is flight-level: if it arrives later
    (OfflineMap feed became valid a few samples after spawn), earlier missing-radio samples in the
    same flight are still filled (map is constant within a flight)."""
    report: Dict[str, Any] = {
        "available": bool(ctx.available), "terrain_root": ctx.root,
        "signature_entries": len(ctx.signatures.entries), "fingerprint_present": False,
        "recognized": False, "map_id": "", "matched_by": "", "filled": 0,
        "native_radio": 0, "missing": 0, "rejected": 0, "maps": [], "reason": "",
    }
    # First pass: find the flight's fingerprint (last non-null pair recorded by HUD).
    initial_info: Optional[str] = seed_info
    initial_af: Optional[str] = seed_af
    for sample in samples:
        info = _text(sample.get("map_info"))
        af = _text(sample.get("map_af"))
        if info is not None:
            initial_info = info
        if af is not None:
            initial_af = af
        if info is not None or af is not None:
            report["fingerprint_present"] = True
    cur_info, cur_af = initial_info, initial_af
    last_key: Optional[Tuple[Optional[str], Optional[str]]] = None
    last_lookup: Tuple[Optional[str], str] = (None, "no-fingerprint")
    maps_used = set()

    for sample in samples:
        info = _text(sample.get("map_info"))
        af = _text(sample.get("map_af"))
        # A sample may carry a new fingerprint (new map within the file); use it and carry forward.
        if info is not None:
            cur_info = info
        if af is not None:
            cur_af = af
        sample["fp_info"] = cur_info
        sample["fp_af"] = cur_af

        native = _finite(sample.get("ralt"))
        if native is not None:
            sample["ralt_source"] = "radio"
            report["native_radio"] += 1
            continue

        # No native radio reading for this sample.  Native always wins; terrain fills only here.
        sample["ralt_source"] = None
        sample["ralt"] = None
        if not ctx.available:
            report["missing"] += 1
            report["reason"] = "terrain-not-installed"
            continue
        if cur_info is None and cur_af is None:
            report["missing"] += 1
            report["reason"] = "no-fingerprint-in-log"
            continue
        x = _finite(sample.get("map_x"))
        y = _finite(sample.get("map_y"))
        alt = _finite(sample.get("alt"))
        if x is None or y is None or alt is None or not (-0.02 <= x <= 1.02 and -0.02 <= y <= 1.02):
            report["missing"] += 1
            report["reason"] = "no-map-position"
            continue
        key = (cur_info, cur_af)
        if key != last_key:
            last_key = key
            last_lookup = ctx.lookup(cur_info, cur_af)
        map_id, how = last_lookup
        if map_id is None:
            report["missing"] += 1
            report["reason"] = how
            continue
        report["recognized"] = True
        report["map_id"] = map_id
        report["matched_by"] = how
        raster = ctx.raster(map_id)
        if raster is None:
            report["missing"] += 1
            report["reason"] = "terrain-missing:" + map_id
            continue
        elevation = raster.sample(x, y)
        agl = alt - elevation
        if not math.isfinite(agl) or agl < -30.0 or agl > 50000.0:
            report["missing"] += 1
            report["rejected"] += 1
            report["reason"] = "terrain-agl-out-of-range"
            continue
        value = round(max(0.0, agl), 1)
        sample["ralt"] = value
        sample["ralt_source"] = "terrain"
        sample["terrain_elevation"] = round(elevation, 1)
        report["filled"] += 1
        maps_used.add(map_id)

    report["maps"] = sorted(maps_used)
    if report["filled"] > 0:
        report["reason"] = "ok"
    elif report["native_radio"] > 0 and not report["fingerprint_present"]:
        report["reason"] = "radio-only"
    elif not report["reason"]:
        report["reason"] = "radio-only" if report["native_radio"] > 0 else "no-usable-samples"
    return report


def enrich_samples(samples: Sequence[Dict[str, Any]], ctx: Optional[TerrainContext]) -> Dict[str, Any]:
    """Single-flight convenience wrapper; see _enrich_one (mutates samples in place)."""
    ctx = ctx or TerrainContext()
    report = _enrich_one(samples, ctx)
    report["notes"] = list(ctx.notes)
    return report


def enrich_flights(flights: Sequence[Any], ctx: Optional[TerrainContext]) -> Dict[str, Any]:
    """Enrich every flight independently (fingerprint does not leak across matches)."""
    ctx = ctx or TerrainContext()
    agg: Dict[str, Any] = {
        "available": bool(ctx.available), "terrain_root": ctx.root,
        "signature_entries": len(ctx.signatures.entries), "fingerprint_present": False,
        "recognized": False, "map_id": "", "matched_by": "", "filled": 0,
        "native_radio": 0, "missing": 0, "rejected": 0, "maps": [], "reason": "",
        "notes": list(ctx.notes),
    }
    maps = set()
    carry_info: Optional[str] = None
    carry_af: Optional[str] = None
    for flight in flights:
        rep = _enrich_one(flight.samples, ctx, carry_info, carry_af)
        # One recorder file is one match: HUD writes the fingerprint only when it changes, so
        # later flights (respawns) in the same file inherit the last seen map context.
        for sample in flight.samples:
            info = _text(sample.get("map_info"))
            af = _text(sample.get("map_af"))
            if info is not None:
                carry_info = info
            if af is not None:
                carry_af = af
        for key in ("filled", "native_radio", "missing", "rejected"):
            agg[key] += rep[key]
        agg["fingerprint_present"] = agg["fingerprint_present"] or rep["fingerprint_present"]
        agg["recognized"] = agg["recognized"] or rep["recognized"]
        if rep["map_id"]:
            agg["map_id"] = rep["map_id"]
            agg["matched_by"] = rep["matched_by"]
        maps.update(rep["maps"])
        if rep["reason"] != "ok":
            agg["reason"] = rep["reason"]
    agg["maps"] = sorted(maps)
    if agg["filled"] > 0:
        agg["reason"] = "ok"
    elif agg["native_radio"] > 0 and not agg["fingerprint_present"]:
        agg["reason"] = "radio-only"
    elif not agg["reason"]:
        agg["reason"] = "radio-only" if agg["native_radio"] > 0 else "no-usable-samples"
    return agg

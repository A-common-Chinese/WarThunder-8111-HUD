# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 A-common-Chinese
"""Build the per-aircraft VNE/MNE default table (aircraft-limits.json).

Source values are the structural limits extracted from War Thunder's flight models
(``Aerodynamics.WingPlane.Strength.VNE`` / ``.MNE``; VNE falls back to ``VneControl``).
The snapshot consumed here is the public WTSpeeder FM dataset, which is generated from
``gszabi99/War-Thunder-Datamine``; this script only joins its FM rows and vehicle name
map into our own compact JSON format and records the provenance.

Run:
    python scripts/build-aircraft-limits.py --fm-data <fm_data_db.csv> \
        --fm-names <fm_names_db.csv> --source-commit <sha> --snapshot-id <id>

Without --fm-data/--fm-names it downloads the current WTSpeeder main CSVs from jsDelivr.
"""
from __future__ import annotations

import argparse
import csv
import json
import sys
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "src" / "WtHud.Mfd" / "Resources" / "aircraft-limits.json"
CDN = "https://cdn.jsdelivr.net/gh/KaerMorh/WTSpeeder@main/FM"
DEFAULT_COMMIT = "c135d6f76ceb3439433a040c92b723aa2003fd52"
DEFAULT_SNAPSHOT = "fm-20261223-225601-c135d6f7-automatic"

# WtHud's seeded alias that is not a Datamine unit name.
ALIASES = {
    "a_10a": "a_10a_early",
    "a-10a": "a_10a_early",
}


def load_csv(text: str):
    return list(csv.reader(text.splitlines(), delimiter=";"))


def download(url: str) -> str:
    with urllib.request.urlopen(url, timeout=60) as r:
        return r.read().decode("utf-8-sig")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fm-data")
    ap.add_argument("--fm-names")
    ap.add_argument("--snapshot-id", default=DEFAULT_SNAPSHOT)
    ap.add_argument("--source-commit", default=DEFAULT_COMMIT)
    ap.add_argument("--out", default=str(OUT))
    args = ap.parse_args()

    fm_text = Path(args.fm_data).read_text(encoding="utf-8-sig") if args.fm_data else download(CDN + "/fm_data_db.csv")
    names_text = Path(args.fm_names).read_text(encoding="utf-8-sig") if args.fm_names else download(CDN + "/fm_names_db.csv")
    rows = load_csv(fm_text)
    hdr = rows[0]
    col = {n: i for i, n in enumerate(hdr)}
    fm = {}
    for r in rows[1:]:
        if not r or not r[0].strip():
            continue
        def f(name):
            v = r[col[name]].strip()
            return float(v) if v else None
        fm[r[0]] = {"vneIasKmh": f("CritAirSpd"), "vneMach": f("CritAirSpdMach")}

    def limits_of(fm_name: str):
        row = fm.get(fm_name)
        if not row:
            return None
        out = {}
        if row["vneIasKmh"]:
            out["vneIasKmh"] = row["vneIasKmh"]
        if row["vneMach"]:
            out["vneMach"] = row["vneMach"]
        return out or None

    limits = {}
    # FM names are valid keys too (8111 type is usually the unit/vehicle name, but
    # some aircraft report the FM name directly).
    for fm_name in fm:
        l = limits_of(fm_name)
        if l:
            limits[fm_name] = l

    names = load_csv(names_text)
    mapped = 0
    missing_fm = 0
    for r in names[1:]:
        if len(r) < 2 or not r[0].strip():
            continue
        l = limits_of(r[1].strip())
        if l:
            limits[r[0].strip()] = l
            mapped += 1
        else:
            missing_fm += 1

    # Known WtHud airframe alias (a_10a -> a_10a_early); only apply when absent.
    applied_aliases = {}
    for src, dst in ALIASES.items():
        if src.lower() not in {k.lower() for k in limits}:
            l = limits.get(dst) or limits_of(dst)
            if l:
                limits[src] = l
                applied_aliases[src] = dst

    payload = {
        "schemaVersion": 1,
        "generatedAt": datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
        "source": (
            "WTSpeeder FM snapshot %s (FM/fm_data_db.csv + fm_names_db.csv); "
            "upstream gszabi99/War-Thunder-Datamine @ %s, fields "
            "Aerodynamics.WingPlane.Strength.VNE (fallback VneControl) and .MNE"
        ) % (args.snapshot_id, args.source_commit),
        "upstreamCommit": args.source_commit,
        "snapshotId": args.snapshot_id,
        "aliases": applied_aliases,
        "limits": dict(sorted(limits.items(), key=lambda kv: kv[0].lower())),
    }
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(payload, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    vne = sum(1 for v in limits.values() if v.get("vneIasKmh"))
    mne = sum(1 for v in limits.values() if v.get("vneMach"))
    print(f"wrote {out} ({out.stat().st_size} bytes): {len(limits)} keys, {mapped} name mappings, "
          f"{missing_fm} names without FM, VNE={vne}, MNE={mne}, aliases={applied_aliases}")
    return 0


if __name__ == "__main__":
    sys.exit(main())

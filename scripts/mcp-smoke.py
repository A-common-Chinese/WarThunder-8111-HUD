#!/usr/bin/env python3
"""End-to-end smoke test for WtHud.Mcp's stdio MCP server.

Uses a temporary copy of the test data directory, so apply_draft never touches
the user's active data. Run from anywhere:

    python scripts/mcp-smoke.py

Requirements: Python 3.9+, built WtHud.Mcp + WtHud.exe + wt-hud-test data.
"""

from __future__ import annotations

import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import time


ROOT = pathlib.Path(__file__).resolve().parents[1]
TEST = pathlib.Path(os.environ.get("WTHUD_TEST_DIR", str(ROOT.parent / "wt-hud-test")))
MCP = pathlib.Path(os.environ.get("WTHUD_MCP_EXE", str(TEST / "mcp" / "WtHud.Mcp.exe")))
RUNTIME = pathlib.Path(os.environ.get("WTHUD_RUNTIME_EXE", str(TEST / "WtHud.exe")))
STYLES = TEST / "configs" / "styles"
REFERENCE = STYLES / "布局2" / "preview.png"

failures: list[str] = []


def check(name: str, cond: bool, detail: str = "") -> None:
    if cond:
        print(f"  PASS  {name}")
    else:
        failures.append(name + (": " + detail if detail else ""))
        print(f"  FAIL  {name} {detail}")


class Client:
    def __init__(self, data_dir: pathlib.Path, drafts_dir: pathlib.Path, stderr_path: pathlib.Path):
        stderr_path.parent.mkdir(parents=True, exist_ok=True)
        self._err = open(stderr_path, "w", encoding="utf-8")
        env = os.environ.copy()
        for k in list(env):
            if k.startswith("WTHUD_ENGINE_"):
                env.pop(k, None)
        self.p = subprocess.Popen(
            [
                str(MCP), "--data", str(data_dir), "--drafts", str(drafts_dir),
                "--styles", str(STYLES), "--runtime", str(RUNTIME), "--workspace", str(TEST),
            ],
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=self._err,
            text=True, encoding="utf-8", bufsize=1, env=env,
        )
        self._id = 0

    def send(self, obj: dict) -> None:
        assert self.p.stdin is not None
        self.p.stdin.write(json.dumps(obj, ensure_ascii=False) + "\n")
        self.p.stdin.flush()

    def recv(self) -> dict:
        assert self.p.stdout is not None
        line = self.p.stdout.readline()
        if not line:
            raise RuntimeError("MCP server closed stdout; see stderr file")
        return json.loads(line)

    def request(self, method: str, params: dict | None = None) -> dict:
        self._id += 1
        rid = self._id
        msg = {"jsonrpc": "2.0", "id": rid, "method": method}
        if params is not None:
            msg["params"] = params
        self.send(msg)
        while True:
            r = self.recv()
            if r.get("id") == rid:
                return r

    def call(self, name: str, args: dict | None = None) -> tuple[dict, str, list[dict], dict | None]:
        r = self.request("tools/call", {"name": name, "arguments": args or {}})
        if "error" in r:
            raise AssertionError(f"RPC error from {name}: {r['error']}")
        res = r["result"]
        texts = [c["text"] for c in res.get("content", []) if c.get("type") == "text"]
        images = [c for c in res.get("content", []) if c.get("type") == "image"]
        text = texts[0] if texts else ""
        try:
            obj = json.loads(text)
        except Exception:
            obj = None
        return res, text, images, obj

    def close(self) -> None:
        try:
            if self.p.stdin:
                self.p.stdin.close()
            self.p.wait(timeout=15)
        except Exception:
            try:
                self.p.kill()
            except Exception:
                pass
        self._err.close()


def main() -> int:
    if not MCP.exists():
        print(f"MCP exe not found: {MCP}")
        return 2
    if not RUNTIME.exists() or not REFERENCE.exists():
        print(f"runtime or reference missing: {RUNTIME} / {REFERENCE}")
        return 2
    tmp = pathlib.Path(tempfile.mkdtemp(prefix="mcp-smoke-", dir=str(TEST)))
    data = tmp / "data"
    drafts = tmp / "drafts"
    shutil.copytree(TEST / "data", data)
    before_config = (data / "hud-config.json").read_bytes()
    err_path = tmp / "stderr.txt"
    c = Client(data, drafts, err_path)
    try:
        init = c.request("initialize", {
            "protocolVersion": "2025-06-18", "capabilities": {},
            "clientInfo": {"name": "wthud-mcp-smoke", "version": "0.1.0"},
        })
        result = init["result"]
        check("initialize returns serverInfo", result.get("serverInfo", {}).get("name") == "wthud-mcp")
        c.send({"jsonrpc": "2.0", "method": "notifications/initialized"})

        tl = c.request("tools/list")["result"]["tools"]
        names = {t["name"] for t in tl}
        expected = {
            "get_guide", "list_styles", "get_catalog", "create_draft", "list_drafts",
            "get_draft_summary", "import_reference", "get_reference", "read_draft_file",
            "write_draft_file", "apply_json_patch", "validate_draft", "render_preview",
            "eval_expression", "compare_reference", "export_draft", "apply_draft",
        }
        check("tools/list exposes all 17 tools", expected <= names, f"missing={expected - names}")
        check("every tool has object inputSchema", all(t.get("inputSchema", {}).get("type") == "object" for t in tl))

        res, text, images, obj = c.call("get_guide")
        check("get_guide returns guide", "参考图" in text and len(text) > 2000)
        check("get_guide documents eval_expression, dotted fields, POI and terrain AGL", "eval_expression" in text and "mach.indicators" in text and "fieldReference" in text and "poiX" in text and "terrainAgl" in text)
        res, text, images, obj = c.call("get_catalog")
        check("get_catalog lists primitives/fields", obj and "Gauge" in obj["units"]["primitives"] and "ias" in obj["fields"])
        check("get_catalog exposes 210 field references / 9 groups", obj and len(obj.get("fields", [])) == 210 and len(obj.get("fieldReference", [])) == 210 and len(obj.get("fieldGroups", [])) == 9)
        check("get_catalog fieldReference includes map POI and terrain fields", obj and any(f.get("name") == "poiX" and "point_of_interest" in f.get("raw", "") for f in obj.get("fieldReference", [])) and any(f.get("name") == "terrainAgl" and "离线地图模块" in f.get("raw", "") for f in obj.get("fieldReference", [])))
        res, text, images, obj2 = c.call("eval_expression", {"expression": "fmt(throttle1.state,0)+'%'", "fixture": "full"})
        check("eval_expression evaluates new field on full fixture", obj2 and obj2.get("ok") and obj2.get("text") == "96%" and obj2.get("fixture") == "full")
        res, text, images, obj2 = c.call("eval_expression", {"expression": "gMeterMax.indicators", "fixture": "modern"})
        check("eval_expression reports Missing on modern fixture", obj2 and obj2.get("ok") and obj2.get("missing") is True and obj2.get("type") == "missing")
        res, text, images, obj2 = c.call("eval_expression", {"expression": "mach.nope"})
        check("eval_expression reports compile error for bad suffix", obj2 and obj2.get("ok") is False and obj2.get("stage") == "compile" and "mach.nope" in obj2.get("error", ""))
        res, text, images, obj2 = c.call("eval_expression", {"expression": "poiValid && poiX > 0.5 && poiY > 0.5", "fixture": "full"})
        check("eval_expression reads POI coordinates on full fixture", obj2 and obj2.get("ok") and obj2.get("type") == "bool" and obj2.get("value") is True)
        res, text, images, obj2 = c.call("eval_expression", {"expression": "poiX", "fixture": "modern"})
        check("eval_expression reports Missing POI on modern fixture", obj2 and obj2.get("ok") and obj2.get("missing") is True)
        res, text, images, obj2 = c.call("eval_expression", {"expression": "fmt(terrainAgl,1)+'/'+aglSource", "fixture": "full"})
        check("eval_expression exposes terrain AGL/source on full fixture", obj2 and obj2.get("ok") and obj2.get("text") == "3153.3/radio")
        res, text, images, obj2 = c.call("eval_expression", {"expression": "terrainAgl", "fixture": "modern"})
        check("eval_expression reports Missing terrain AGL on modern fixture", obj2 and obj2.get("ok") and obj2.get("missing") is True)
        res, text, images, obj = c.call("list_styles")
        check("list_styles sees 布局2 as ready", obj and any(s["name"] == "布局2" and s["aiDraftReady"] for s in obj["styles"]))

        # --- layout2 draft
        res, text, images, obj = c.call("create_draft", {"base": "layout2", "name": "smoke"})
        check("create_draft(layout2)", obj and obj.get("ok") and obj.get("draftId"))
        did = obj["draftId"]
        check("create_draft stays in drafts sandbox", pathlib.Path(obj["dir"]).resolve().is_relative_to(drafts.resolve()))
        check("create_draft does not return full placements", "placements" not in obj)
        res, text, images, obj = c.call("import_reference", {"draftId": did, "imagePath": str(REFERENCE)})
        check("import_reference returns image", len(images) == 1 and obj and obj["reference"]["width"] == 1280)
        res, text, images, obj = c.call("get_reference", {"draftId": did})
        check("get_reference returns image", len(images) == 1 and len(images[0]["data"]) > 1000)

        res, text, images, obj = c.call("get_draft_summary", {"draftId": did})
        check("get_draft_summary has 32 placements and 32 modules", obj and obj["layout"]["placementCount"] == 32 and len(obj["modules"]) == 32)
        res, text, images, obj = c.call("validate_draft", {"draftId": did})
        check("validate_draft on untouched layout2", obj and obj.get("ok"))

        res, text, images, obj = c.call("read_draft_file", {"draftId": did, "file": "modules", "id": "target.nav"})
        check("read_draft_file(id) returns target.nav", "target.nav.enemy" in text and len(text) < 5000)

        res, text, images, obj = c.call("apply_json_patch", {"draftId": did, "file": "layout", "ops": [
            {"op": "replace", "path": "/placements/13/offset/x", "value": 2.25},
        ]})
        check("apply_json_patch replaces a numeric field", obj and obj.get("ok") and obj.get("applied") == 1)
        res, text, images, obj = c.call("apply_json_patch", {"draftId": did, "file": "layout", "ops": [
            {"op": "replace", "path": "/placements/13/scale", "value": 0},
        ]})
        check("invalid patch is rejected and rolled back", obj and obj.get("ok") is False and any("scale" in e for e in obj.get("errors", [])))

        # enable the navEnemy placement -> must be blocked by MCP policy
        res, text, images, obj = c.call("get_draft_summary", {"draftId": did})
        idx = next(p["id"] for p in obj["placements"] if p["id"] == "navEnemy")
        pos = [p["id"] for p in obj["placements"]].index("navEnemy")
        res, text, images, obj = c.call("apply_json_patch", {"draftId": did, "file": "layout", "ops": [
            {"op": "replace", "path": f"/placements/{pos}/enabled", "value": True},
        ]})
        check("enabling navEnemy is blocked by policy", obj and obj.get("ok") is False and any("策略限制" in e for e in obj.get("errors", [])))

        res, text, images, obj = c.call("render_preview", {"draftId": did, "scene": "est"})
        check("render_preview returns PNG image (fixture=full default)", obj and obj.get("ok") and obj.get("fixture") == "full" and len(images) == 1 and images[0]["data"].startswith("iVBOR"))
        res, text, images, obj = c.call("render_preview", {"draftId": did, "scene": "aim"})
        check("render_preview(aim) works", obj and obj.get("ok") and len(images) == 1)
        res, text, images, obj = c.call("render_preview", {"draftId": did, "scene": "est", "fixture": "modern"})
        check("render_preview accepts fixture=modern", obj and obj.get("ok") and obj.get("fixture") == "modern" and len(images) == 1)
        res, text, images, obj = c.call("compare_reference", {"draftId": did, "overlay": True})
        check("compare_reference returns side-by-side + overlay", obj and obj.get("ok") and len(images) == 2)

        # --- empty draft + custom ring via patch
        res, text, images, obj = c.call("create_draft", {"base": "empty", "name": "smoke-ring"})
        check("create_draft(empty)", obj and obj.get("ok"))
        did2 = obj["draftId"]
        ring = {
            "id": "my.ring", "name": "自定义圆环", "kind": "units", "feature": "", "parameters": {},
            "units": [{
                "id": "my.ring.outer", "source": "my.ring", "role": "Decoration", "primitive": "Circle",
                "placement": {"anchor": "Center", "offsetXDeg": 0, "offsetYDeg": 0, "scale": 1, "widthDeg": 0, "heightDeg": 0,
                              "visibleInAim": True, "aimOffsetXDeg": 0, "aimOffsetYDeg": 0, "aimScale": 1},
                "text": "", "styleId": "", "animationId": "", "visible": True, "color": "#7CFFB2",
                "data": {"radiusDeg": "8", "lineWidth": "0.3"}, "children": [],
            }],
        }
        placement = {
            "id": "my.ring.pl", "module": "my.ring", "group": "middle.center", "space": "parent", "anchor": "Center",
            "widthDeg": 0, "heightDeg": 0, "offset": {"x": 0, "y": 0}, "scale": 1, "order": 0, "enabled": True,
        }
        r1 = c.call("apply_json_patch", {"draftId": did2, "file": "modules", "ops": [{"op": "add", "path": "/modules/my.ring", "value": ring}]})[3]
        r2 = c.call("apply_json_patch", {"draftId": did2, "file": "layout", "ops": [{"op": "add", "path": "/placements/-", "value": placement}]})[3]
        check("add custom unit module and placement", r1 and r1.get("ok") and r2 and r2.get("ok"))
        res, text, images, obj = c.call("render_preview", {"draftId": did2, "scene": "est"})
        check("empty draft + ring renders", obj and obj.get("ok") and len(images) == 1)

        # --- export
        res, text, images, obj = c.call("export_draft", {"draftId": did2})
        check("export_draft folder", obj and obj.get("ok") and (pathlib.Path(obj["outputDir"]) / "hud-layout.hudlayout").exists())
        pkg = tmp / "smoke.wthudpkg"
        res, text, images, obj = c.call("export_draft", {"draftId": did2, "packagePath": str(pkg), "overwrite": True})
        check("export_draft package", obj and obj.get("ok") and pkg.exists() and pkg.stat().st_size > 100)

        # --- apply to temp data
        res, text, images, obj = c.call("apply_draft", {"draftId": did2, "confirm": False})
        check("apply_draft without confirm is refused", obj and obj.get("ok") is False and obj.get("requiresConfirm"))
        res, text, images, obj = c.call("apply_draft", {"draftId": did2, "confirm": True})
        check("apply_draft(confirm:true) writes temp data", obj and obj.get("ok") and (data / "hud-layout.hudlayout").exists())
        check("apply_draft creates backup", obj and pathlib.Path(obj["backupDir"]).exists() and obj.get("backedUpFiles", 0) > 0)
        check("apply_draft preserves hud-config.json", (data / "hud-config.json").read_bytes() == before_config)
        res, text, images, obj = c.call("validate_draft", {"draftId": did2})
        check("draft still validates after export/apply", obj and obj.get("ok"))

        c.close()
        if failures:
            print(f"\nFAILED {len(failures)} check(s); temp: {tmp}")
            return 1
        print(f"\nMCP smoke passed. temp cleaned: {tmp}")
        shutil.rmtree(tmp, ignore_errors=True)
        return 0
    except Exception as ex:
        print(f"SMOKE ERROR: {ex}")
        try:
            c.close()
        except Exception:
            pass
        print(f"temp kept for inspection: {tmp}")
        print("stderr tail:")
        try:
            print(err_path.read_text(encoding="utf-8", errors="replace")[-3000:])
        except Exception:
            pass
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
